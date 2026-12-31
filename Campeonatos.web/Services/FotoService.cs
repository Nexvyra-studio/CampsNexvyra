using System.Text.RegularExpressions;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace Campeonatos.web.Services;

public enum TipoFoto
{
    Post,
    Perfil,
    Capa
}

// Foto já conferida e convertida, esperando ser usada (fica na pasta "temp" até publicar)
public record FotoPronta(string Temporario, int Largura, int Altura);

// Fotos das arenas. Ficam FORA da pasta do sistema (a atualização apaga a pasta do sistema):
//   {Arquivos:Pasta}\fotos\ab\abcd...jpg   -> publicadas, servidas em /fotos/ab/abcd...jpg
//   {Arquivos:Pasta}\temp\abcd...jpg       -> escolhidas e ainda não publicadas (somem em 12 h)
// Segurança: toda foto é aberta e gravada de novo como JPEG. Assim só vira arquivo o que é
// imagem de verdade, e saem os dados escondidos da foto (localização do GPS, aparelho etc.).
public partial class FotoService
{
    public const long TamanhoMaximoEnvio = 15 * 1024 * 1024;
    private const long PixelsMaximos = 40_000_000;

    // No máximo 2 fotos sendo convertidas ao mesmo tempo no servidor inteiro (memória)
    private static readonly SemaphoreSlim _vez = new(2, 2);
    private static DateTime _ultimaLimpeza = DateTime.MinValue;

    private readonly ILogger<FotoService> _log;

    public FotoService(IConfiguration config, ILogger<FotoService> log)
    {
        _log = log;
        var raiz = Raiz(config);
        PastaFotos = Path.Combine(raiz, "fotos");
        PastaTemp = Path.Combine(raiz, "temp");
        try
        {
            Directory.CreateDirectory(PastaFotos);
            Directory.CreateDirectory(PastaTemp);
        }
        catch (Exception ex)
        {
            Problema = $"Sem permissão na pasta de fotos ({raiz}). Rode Servidor\\PrepararFotos.cmd como administrador.";
            _log.LogError(ex, "Pasta de fotos indisponível: {Pasta}", raiz);
        }
    }

    public static string Raiz(IConfiguration config) =>
        config["Arquivos:Pasta"] is { Length: > 0 } p ? p : @"C:\CampeonatosArquivos";

    public string PastaFotos { get; }
    private string PastaTemp { get; }

    // Preenchido quando a pasta não pôde ser criada/usada
    public string? Problema { get; private set; }

    // Endereço da foto no site
    public static string Url(string arquivo) => $"fotos/{arquivo}";

    [GeneratedRegex("^[0-9a-f]{32}\\.jpg$")]
    private static partial Regex NomeTemporario();

    [GeneratedRegex("^[0-9a-f]{2}/[0-9a-f]{32}\\.jpg$")]
    private static partial Regex NomeFinal();

    // Abre, confere, gira certo, reduz e grava como JPEG na pasta temp.
    // Devolve null quando não é uma imagem que dá para usar.
    public async Task<FotoPronta?> ProcessarAsync(Stream entrada, TipoFoto tipo, CancellationToken ct = default)
    {
        if (Problema is not null)
            return null;

        LimparTemporariosAntigos();

        using var memoria = new MemoryStream();
        await entrada.CopyToAsync(memoria, ct);
        if (memoria.Length is 0 or > TamanhoMaximoEnvio)
            return null;

        await _vez.WaitAsync(ct);
        try
        {
            memoria.Position = 0;
            ImageInfo info;
            try
            {
                info = await Image.IdentifyAsync(memoria, ct);
            }
            catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
            {
                return null;
            }

            if (info.Width < 64 || info.Height < 64 || (long)info.Width * info.Height > PixelsMaximos)
                return null;

            memoria.Position = 0;
            var opcoes = new DecoderOptions { TargetSize = new Size(2400, 2400) };
            using var imagem = await Image.LoadAsync(opcoes, memoria, ct);

            imagem.Mutate(x =>
            {
                x.AutoOrient();
                switch (tipo)
                {
                    case TipoFoto.Perfil:
                        x.Resize(new ResizeOptions { Mode = ResizeMode.Crop, Size = new Size(512, 512) });
                        break;
                    case TipoFoto.Capa:
                        x.Resize(new ResizeOptions { Mode = ResizeMode.Crop, Size = new Size(1500, 560) });
                        break;
                    default:
                        // Só diminui (nunca aumenta) até 1600 no lado maior
                        var atual = x.GetCurrentSize();
                        if (atual.Width > 1600 || atual.Height > 1600)
                            x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(1600, 1600) });
                        break;
                }
                // PNG com fundo transparente vira fundo branco (e não preto) no JPEG
                x.BackgroundColor(Color.White);
            });

            // Tira GPS, aparelho e outros dados escondidos
            imagem.Metadata.ExifProfile = null;
            imagem.Metadata.IptcProfile = null;
            imagem.Metadata.XmpProfile = null;
            imagem.Metadata.IccProfile = null;

            var nome = $"{Guid.NewGuid():N}.jpg";
            await imagem.SaveAsJpegAsync(Path.Combine(PastaTemp, nome), new JpegEncoder { Quality = 82 }, ct);
            return new FotoPronta(nome, imagem.Width, imagem.Height);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException or ImageFormatException)
        {
            return null;
        }
        finally
        {
            _vez.Release();
        }
    }

    // Publica: tira da pasta temp e põe na pasta das fotos. Devolve o caminho guardado no banco.
    public string? Confirmar(string temporario)
    {
        if (Problema is not null || !NomeTemporario().IsMatch(temporario))
            return null;

        var origem = Path.Combine(PastaTemp, temporario);
        if (!File.Exists(origem))
            return null;

        var sub = temporario[..2];
        Directory.CreateDirectory(Path.Combine(PastaFotos, sub));
        File.Move(origem, Path.Combine(PastaFotos, sub, temporario));
        return $"{sub}/{temporario}";
    }

    // Foto escolhida e depois tirada antes de publicar
    public void Descartar(string? temporario)
    {
        if (temporario is null || !NomeTemporario().IsMatch(temporario))
            return;
        TentarApagar(Path.Combine(PastaTemp, temporario));
    }

    // Foto publicada que foi apagada (post apagado, foto de perfil trocada...)
    public void Apagar(string? arquivo)
    {
        if (arquivo is null || !NomeFinal().IsMatch(arquivo))
            return;
        TentarApagar(Path.Combine(PastaFotos, arquivo.Replace('/', Path.DirectorySeparatorChar)));
    }

    private void TentarApagar(string caminho)
    {
        try
        {
            if (File.Exists(caminho))
                File.Delete(caminho);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Não foi possível apagar a foto {Caminho}", caminho);
        }
    }

    // Fotos escolhidas e nunca publicadas: apaga depois de 12 h (confere no máximo 1 vez por hora)
    private void LimparTemporariosAntigos()
    {
        if (DateTime.UtcNow - _ultimaLimpeza < TimeSpan.FromHours(1))
            return;
        _ultimaLimpeza = DateTime.UtcNow;

        try
        {
            foreach (var arquivo in new DirectoryInfo(PastaTemp).EnumerateFiles("*.jpg"))
            {
                if (DateTime.UtcNow - arquivo.LastWriteTimeUtc > TimeSpan.FromHours(12))
                    TentarApagar(arquivo.FullName);
            }
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "Falha ao limpar fotos temporárias");
        }
    }
}
