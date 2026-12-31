using System.Text.RegularExpressions;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Campeonatos.web.Models.Formularios;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// ---------- O que as telas recebem ----------

public record ArenaMini(int Codigo, string Slug, string Nome, string? Foto, bool Verificada);

public record ArenaCartao(int Codigo, string Slug, string Nome, string Cidade, string Uf, string? Foto, string? Capa,
                          bool Verificada, int Seguidores, bool Seguindo, bool EhMinha, DateOnly? ProximoCampeonato, double? DistanciaKm);

public record CampeonatoDaArena(string Nome, string Slug, StatusCampeonato Status, DateOnly? Data, Modalidade Modalidade, int Inscritos)
{
    // Inscrições abertas e ainda dentro do prazo
    public bool Aberto { get; init; }

    // Link público: inscrição quando aberto; senão, a tabela ao vivo
    public string Link => Aberto ? $"campeonato/{Slug}/inscricao" : $"campeonato/{Slug}/ao-vivo/tabela";
}

public class DadosPerfilArena
{
    public required Arena Arena { get; init; }
    public int Seguidores { get; set; }
    public int Posts { get; init; }
    public int Campeonatos { get; init; }
    public bool Seguindo { get; set; }
    public bool EhDono { get; init; }
    public bool EhAdmin { get; init; }
    public bool PodeEditar => EhDono || EhAdmin;
    public CampeonatoDaArena? Proximo { get; init; }
}

// Onde o post foi feito (GPS do celular na hora de postar)
public record LocalPost(double Latitude, double Longitude, string? Nome);

// Resposta do js/arena.js (arenaApp.localizacaoExata)
public record PosicaoGps(bool Ok, double Latitude, double Longitude, int Precisao, string? Erro)
{
    public string MensagemErro => Erro switch
    {
        "negado" => "Localização bloqueada. Libere no cadeado do navegador.",
        "inseguro" => "Localização só funciona no site com https.",
        "tempo" => "GPS demorou. Tente de novo ao ar livre.",
        _ => "Não deu para achar a localização."
    };
}

public record MiniaturaPost(int Codigo, string Arquivo, int Fotos, int Curtidas, int Comentarios);

public record FotoDoPost(string Arquivo, int Largura, int Altura);

public class ComentarioVisto
{
    public int Codigo { get; init; }
    public int UsuarioCodigo { get; init; }
    public string Nome { get; init; } = string.Empty;
    public string? Foto { get; init; }
    public string Texto { get; init; } = string.Empty;
    public DateTime Data { get; init; }
    public bool PodeApagar { get; set; }
    public bool EhDaArena { get; init; }
}

public class PostVisto
{
    public int Codigo { get; init; }
    public required ArenaMini Arena { get; init; }
    public string? Texto { get; init; }
    public DateTime Data { get; init; }
    public string? CampeonatoNome { get; init; }
    public string? CampeonatoSlug { get; init; }
    public QuemComenta QuemComenta { get; init; }

    // Onde foi feito (opcional)
    public string? Local { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public string? LinkMapa => Latitude is null || Longitude is null ? null
        : "https://www.google.com/maps/search/?api=1&query="
          + Latitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + ","
          + Longitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public List<FotoDoPost> Fotos { get; init; } = new();
    public int Curtidas { get; set; }
    public bool Curtiu { get; set; }
    public int TotalComentarios { get; set; }
    public List<ComentarioVisto> Comentarios { get; init; } = new();

    // Pessoa logada
    public bool Logado { get; init; }
    public bool PodeComentar { get; init; }
    public string? MotivoSemComentario { get; init; }
    public bool PodeApagar { get; init; }
    public bool EhDonoDaArena { get; init; }
}

public record DenunciaAdmin(int Codigo, string ArenaNome, string ArenaSlug, int? PostCodigo, int? ComentarioCodigo,
                            string? ComentarioTexto, MotivoDenuncia Motivo, string QuemDenunciou, DateTime Data, int Total);

public record ArenaAdmin(int Codigo, string Slug, string Nome, string Cidade, string Uf, string Dono, string DonoEmail,
                         bool Verificada, bool Suspensa, int Seguidores, int Posts, DateTime DataCriacao);

public record Resultado(bool Ok, string? Erro = null, string? Slug = null, int? Codigo = null)
{
    public static Resultado Falha(string erro) => new(false, erro);
}

// Perfis de arenas: perfil, seguir, posts com fotos, curtidas, comentários, bloqueios e denúncias.
// Toda regra de permissão fica AQUI (nunca só na tela): quem é o dono, quem é o administrador,
// quem pode comentar. Os limites escondidos só existem para barrar robôs e abuso.
public partial class ArenaService
{
    public const int MaximoArenasPorConta = 3;
    public const int MaximoFotosPorPost = 30;
    private const int MaximoFotosPorDia = 300;
    private const int MaximoPostsPorDia = 100;
    private const int MaximoComentariosEm10Min = 20;
    private const int MaximoComentariosPorDia = 300;
    private const int MaximoDenunciasPorDia = 30;
    public const int PostsPorPagina = 12;

    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;
    private readonly UsuarioAtual _usuarioAtual;
    private readonly AdministracaoService _administracao;
    private readonly MunicipioService _municipios;
    private readonly FotoService _fotos;
    private readonly ILogger<ArenaService> _log;

    private int? _usuario;
    private bool _usuarioLido;
    private bool? _admin;

    public ArenaService(IDbContextFactory<CampeonatoContext> dbFactory, UsuarioAtual usuarioAtual, AdministracaoService administracao,
                        MunicipioService municipios, FotoService fotos, ILogger<ArenaService> log)
    {
        _dbFactory = dbFactory;
        _usuarioAtual = usuarioAtual;
        _administracao = administracao;
        _municipios = municipios;
        _fotos = fotos;
        _log = log;
    }

    // ===================================================================
    // Quem está usando
    // ===================================================================

    public async Task<int?> UsuarioAsync()
    {
        if (!_usuarioLido)
        {
            _usuario = await _usuarioAtual.ObterCodigoAsync();
            _usuarioLido = true;
        }
        return _usuario;
    }

    public async Task<bool> EhAdminAsync() => _admin ??= await _administracao.EhAdministradorAsync();

    // Dono da arena ou administrador do sistema
    private async Task<bool> PodeGerenciarAsync(CampeonatoContext db, int arenaCodigo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return false;
        if (await db.Arenas.AnyAsync(a => a.Codigo == arenaCodigo && a.DonoCodigo == usuario)) return true;
        return await EhAdminAsync();
    }

    // ===================================================================
    // Textos digitados
    // ===================================================================

    [GeneratedRegex("[^a-z0-9._]")]
    private static partial Regex ForaDoArroba();

    [GeneratedRegex("^[A-Za-z0-9._]{1,30}$")]
    private static partial Regex InstagramValido();

    [GeneratedRegex("\\n{3,}")]
    private static partial Regex LinhasDemais();

    // "Arena Praia Guaíra" -> "arenapraiaguaira"; "@Beach.Vôlei_SP" -> "beach.volei_sp"
    public static string Arroba(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return string.Empty;
        var normalizado = texto.Trim().TrimStart('@').ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
        var semAcento = new string(normalizado
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray());
        var limpo = ForaDoArroba().Replace(semAcento, "").Trim('.', '_');
        return limpo.Length > 30 ? limpo[..30] : limpo;
    }

    private static string ChaveDoNome(string nome) => SlugGerador.Gerar(nome).Replace("-", "");

    private static string SoNumeros(string? texto) => new((texto ?? "").Where(char.IsDigit).ToArray());

    private static string? Instagram(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = texto.Trim();
        // Aceita colar o link do perfil
        var i = t.IndexOf("instagram.com/", StringComparison.OrdinalIgnoreCase);
        if (i >= 0) t = t[(i + "instagram.com/".Length)..];
        t = t.Split('/', '?', '#')[0].TrimStart('@').Trim();
        return InstagramValido().IsMatch(t) ? t : "";
    }

    private static string? TextoLimpo(string? texto, int maximo)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = LinhasDemais().Replace(texto.Replace("\r\n", "\n").Trim(), "\n\n");
        return t.Length > maximo ? t[..maximo] : t;
    }

    private static string? Curto(string? texto, int maximo)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var t = string.Join(' ', texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return t.Length > maximo ? t[..maximo] : t;
    }

    private static bool Duplicado(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2627 or 2601 };

    // ===================================================================
    // Arena: criar, editar, ver
    // ===================================================================

    public async Task<int> QuantasArenasMinhasAsync()
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return 0;
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.CountAsync(a => a.DonoCodigo == usuario);
    }

    public async Task<List<ArenaMini>> MinhasArenasAsync()
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.AsNoTracking()
            .Where(a => a.DonoCodigo == usuario)
            .OrderBy(a => a.Codigo)
            .Select(a => new ArenaMini(a.Codigo, a.Slug, a.Nome, a.Foto, a.Verificada))
            .ToListAsync();
    }

    // Telefone da conta (sugestão de WhatsApp ao criar a arena)
    public async Task<string?> TelefoneDaContaAsync()
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Usuarios.Where(u => u.Codigo == usuario).Select(u => u.Telefone).FirstOrDefaultAsync();
    }

    public async Task<Resultado> CriarAsync(ArenaFormulario f)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return Resultado.Falha("Sua sessão expirou. Entre de novo.");

        await using var db = await _dbFactory.CreateDbContextAsync();
        if (await db.Arenas.CountAsync(a => a.DonoCodigo == usuario) >= MaximoArenasPorConta)
            return Resultado.Falha($"Cada conta pode ter até {MaximoArenasPorConta} arenas.");

        var arena = new Arena { DonoCodigo = usuario.Value, DataCriacao = DateTime.UtcNow };
        var erro = await AplicarAsync(db, arena, f, novo: true);
        if (erro is not null) return Resultado.Falha(erro);

        db.Arenas.Add(arena);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (Duplicado(ex))
        {
            DescartarFotosNovas(arena, f);
            return Resultado.Falha("Já existe uma arena com esse nome nesta cidade ou com esse @.");
        }
        return new Resultado(true, Slug: arena.Slug, Codigo: arena.Codigo);
    }

    public async Task<(ArenaFormulario Formulario, int Codigo)?> FormularioParaEditarAsync(string slug)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var a = await db.Arenas.AsNoTracking().FirstOrDefaultAsync(x => x.Slug == slug);
        if (a is null || !await PodeGerenciarAsync(db, a.Codigo)) return null;

        return (new ArenaFormulario
        {
            Nome = a.Nome,
            Slug = a.Slug,
            Bio = a.Bio,
            Uf = a.Uf,
            Cidade = a.Cidade,
            Endereco = a.Endereco,
            Latitude = a.LocalExato ? (double?)a.Latitude : null,
            Longitude = a.LocalExato ? (double?)a.Longitude : null,
            Tipo = a.Tipo,
            Quadras = a.Quadras,
            Horario = a.Horario,
            WhatsApp = a.WhatsApp,
            Instagram = a.Instagram,
            FotoAtual = a.Foto,
            CapaAtual = a.Capa
        }, a.Codigo);
    }

    public async Task<Resultado> EditarAsync(string slugAtual, ArenaFormulario f)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var arena = await db.Arenas.FirstOrDefaultAsync(a => a.Slug == slugAtual);
        if (arena is null || !await PodeGerenciarAsync(db, arena.Codigo))
            return Resultado.Falha("Você não pode editar esta arena.");

        var fotoAntiga = arena.Foto;
        var capaAntiga = arena.Capa;
        var erro = await AplicarAsync(db, arena, f, novo: false);
        if (erro is not null) return Resultado.Falha(erro);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (Duplicado(ex))
        {
            if (arena.Foto != fotoAntiga) _fotos.Apagar(arena.Foto);
            if (arena.Capa != capaAntiga) _fotos.Apagar(arena.Capa);
            return Resultado.Falha("Já existe uma arena com esse nome nesta cidade ou com esse @.");
        }

        // Só apaga as fotos antigas depois de salvar
        if (arena.Foto != fotoAntiga) _fotos.Apagar(fotoAntiga);
        if (arena.Capa != capaAntiga) _fotos.Apagar(capaAntiga);
        return new Resultado(true, Slug: arena.Slug, Codigo: arena.Codigo);
    }

    // Confere e copia o formulário para a arena. Devolve o erro, ou null se deu certo.
    private async Task<string?> AplicarAsync(CampeonatoContext db, Arena arena, ArenaFormulario f, bool novo)
    {
        var nome = Curto(f.Nome, 80);
        if (nome is null || nome.Length < 3) return "Informe o nome da arena.";
        var chave = ChaveDoNome(nome);
        if (chave.Length < 2) return "O nome precisa ter letras ou números.";

        var municipio = _municipios.Encontrar(f.Uf, f.Cidade);
        if (municipio is null) return "Escolha o estado e a cidade.";

        var whats = SoNumeros(f.WhatsApp);
        if (whats.StartsWith("55") && whats.Length is 12 or 13) whats = whats[2..];
        if (whats.Length is < 10 or > 11) return "WhatsApp inválido. Use o DDD + número.";

        var insta = Instagram(f.Instagram);
        if (insta == "") return "Instagram inválido. Use só o @ (ex.: arenapraia).";

        if (f.Quadras is < 1 or > 99) return "Quadras: de 1 a 99.";

        // Ponto exato (GPS): tem que ser perto da cidade escolhida
        (double, double)? pontoExato = null;
        if (f.Latitude is double flat && f.Longitude is double flon)
        {
            if (flat is < -90 or > 90 || flon is < -180 or > 180) return "Localização inválida. Tente de novo.";
            if (MunicipioService.DistanciaKm(flat, flon, municipio.Latitude, municipio.Longitude) > 60)
                return $"A localização está longe de {municipio.Nome}. Confira a cidade ou tire a localização.";
            pontoExato = (flat, flon);
        }
        if (!Enum.IsDefined(f.Tipo)) return "Escolha o tipo da arena.";

        // Nome repetido na mesma cidade
        if (await db.Arenas.AnyAsync(a => a.Codigo != arena.Codigo && a.Uf == municipio.Uf && a.Cidade == municipio.Nome && a.NomeChave == chave))
            return $"Já existe uma arena com esse nome em {municipio.Nome}.";

        // @: o que a pessoa digitou ou gerado pelo nome
        var digitado = Arroba(f.Slug);
        string slug;
        if (digitado.Length > 0)
        {
            if (digitado.Length < 3) return "O @ precisa ter pelo menos 3 letras ou números.";
            if (await db.Arenas.AnyAsync(a => a.Codigo != arena.Codigo && a.Slug == digitado))
                return $"O @{digitado} já está em uso. Escolha outro.";
            slug = digitado;
        }
        else
        {
            var baseSlug = Arroba(nome);
            if (baseSlug.Length < 3) baseSlug = $"arena{baseSlug}";
            if (baseSlug.Length > 26) baseSlug = baseSlug[..26];
            slug = baseSlug;
            var n = 2;
            while (await db.Arenas.AnyAsync(a => a.Codigo != arena.Codigo && a.Slug == slug))
                slug = $"{baseSlug}{n++}";
        }

        // Fotos: confirma as novas (tira da pasta temp)
        if (f.FotoNova is not null)
        {
            var arquivo = _fotos.Confirmar(f.FotoNova);
            if (arquivo is null) return "A foto de perfil expirou. Escolha de novo.";
            arena.Foto = arquivo;
            f.FotoNova = null;
        }
        else if (f.RemoverFoto)
        {
            arena.Foto = null;
        }

        if (f.CapaNova is not null)
        {
            var arquivo = _fotos.Confirmar(f.CapaNova);
            if (arquivo is null) return "A foto de capa expirou. Escolha de novo.";
            arena.Capa = arquivo;
            f.CapaNova = null;
        }
        else if (f.RemoverCapa)
        {
            arena.Capa = null;
        }

        arena.Nome = nome;
        arena.NomeChave = chave;
        arena.Slug = slug;
        arena.Bio = TextoLimpo(f.Bio, 300);
        arena.Uf = municipio.Uf;
        arena.Cidade = municipio.Nome;
        if (pontoExato.HasValue)
        {
            var (lat, lon) = pontoExato.Value;
            arena.Latitude = Math.Round((decimal)lat, 6);
            arena.Longitude = Math.Round((decimal)lon, 6);
            arena.LocalExato = true;
        }
        else
        {
            arena.Latitude = (decimal)municipio.Latitude;
            arena.Longitude = (decimal)municipio.Longitude;
            arena.LocalExato = false;
        }
        arena.Endereco = Curto(f.Endereco, 150);
        arena.Tipo = f.Tipo;
        arena.Quadras = f.Quadras is null ? null : (byte)f.Quadras.Value;
        arena.Horario = Curto(f.Horario, 30);
        arena.WhatsApp = whats;
        arena.Instagram = insta;
        return null;
    }

    private void DescartarFotosNovas(Arena arena, ArenaFormulario f)
    {
        // Já confirmadas: apaga da pasta final (o formulário não as tem mais como "novas")
        if (arena.Foto is not null && arena.Foto != f.FotoAtual) _fotos.Apagar(arena.Foto);
        if (arena.Capa is not null && arena.Capa != f.CapaAtual) _fotos.Apagar(arena.Capa);
    }

    public async Task<DadosPerfilArena?> PerfilAsync(string slug)
    {
        var usuario = await UsuarioAsync();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var arena = await db.Arenas.AsNoTracking().FirstOrDefaultAsync(a => a.Slug == slug);
        if (arena is null) return null;

        var ehDono = usuario == arena.DonoCodigo;
        var ehAdmin = await EhAdminAsync();
        if (arena.Suspensa && !ehDono && !ehAdmin) return null;

        var hoje = Relogio.Hoje;
        var proximo = await db.Campeonatos.AsNoTracking()
            .Where(c => c.ArenaCodigo == arena.Codigo && c.Status == StatusCampeonato.Inscricoes
                        && (c.DataLimiteInscricao == null || c.DataLimiteInscricao >= hoje))
            .OrderBy(c => c.DataCampeonato == null).ThenBy(c => c.DataCampeonato)
            .Select(c => new CampeonatoDaArena(c.Nome, c.Slug, c.Status, c.DataCampeonato, c.Modalidade, c.Jogadores.Count()) { Aberto = true })
            .FirstOrDefaultAsync();

        return new DadosPerfilArena
        {
            Arena = arena,
            Seguidores = await db.ArenaSeguidores.CountAsync(s => s.ArenaCodigo == arena.Codigo),
            Posts = await db.ArenaPosts.CountAsync(p => p.ArenaCodigo == arena.Codigo),
            Campeonatos = await db.Campeonatos.CountAsync(c => c.ArenaCodigo == arena.Codigo && c.Status != StatusCampeonato.Rascunho),
            Seguindo = usuario is not null && await db.ArenaSeguidores.AnyAsync(s => s.ArenaCodigo == arena.Codigo && s.UsuarioCodigo == usuario),
            EhDono = ehDono,
            EhAdmin = ehAdmin,
            Proximo = proximo
        };
    }

    // Seguir / deixar de seguir. Devolve (seguindo, total de seguidores); null se precisar entrar.
    public async Task<(bool Seguindo, int Total)?> AlternarSeguirAsync(int arenaCodigo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return null;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var existe = await db.ArenaSeguidores.FirstOrDefaultAsync(s => s.ArenaCodigo == arenaCodigo && s.UsuarioCodigo == usuario);
        if (existe is not null)
        {
            db.ArenaSeguidores.Remove(existe);
            await db.SaveChangesAsync();
        }
        else if (await db.Arenas.AnyAsync(a => a.Codigo == arenaCodigo && !a.Suspensa))
        {
            db.ArenaSeguidores.Add(new ArenaSeguidor { ArenaCodigo = arenaCodigo, UsuarioCodigo = usuario.Value });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (Duplicado(ex)) { /* dois toques rápidos: já está seguindo */ }
        }

        var seguindo = await db.ArenaSeguidores.AnyAsync(s => s.ArenaCodigo == arenaCodigo && s.UsuarioCodigo == usuario);
        var total = await db.ArenaSeguidores.CountAsync(s => s.ArenaCodigo == arenaCodigo);
        return (seguindo, total);
    }

    // ===================================================================
    // Descobrir arenas
    // ===================================================================

    public async Task<List<ArenaCartao>> DescobrirAsync(string? busca, double? latitude, double? longitude)
    {
        var usuario = await UsuarioAsync() ?? -1;
        var hoje = Relogio.Hoje;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var consulta = db.Arenas.AsNoTracking().Where(a => !a.Suspensa);

        var termo = Curto(busca, 60);
        if (termo is not null)
        {
            var chave = ChaveDoNome(termo);
            var arroba = Arroba(termo);
            consulta = consulta.Where(a => (chave.Length > 0 && a.NomeChave.Contains(chave))
                                           || (arroba.Length > 0 && a.Slug.Contains(arroba))
                                           || a.Cidade.Contains(termo));
        }

        var lista = await consulta
            .Select(a => new
            {
                a.Codigo, a.Slug, a.Nome, a.Cidade, a.Uf, a.Foto, a.Capa, a.Verificada, a.Latitude, a.Longitude, a.DataCriacao,
                EhMinha = a.DonoCodigo == usuario,
                Seguidores = a.Seguidores.Count(),
                Seguindo = a.Seguidores.Any(s => s.UsuarioCodigo == usuario),
                Proximo = db.Campeonatos
                    .Where(c => c.ArenaCodigo == a.Codigo && c.Status == StatusCampeonato.Inscricoes
                                && c.DataCampeonato != null && c.DataCampeonato >= hoje)
                    .Min(c => c.DataCampeonato)
            })
            .OrderByDescending(a => a.Seguidores).ThenByDescending(a => a.DataCriacao)
            .Take(200)
            .ToListAsync();

        var porPerto = latitude is not null && longitude is not null;
        var cartoes = lista.Select(a => new ArenaCartao(a.Codigo, a.Slug, a.Nome, a.Cidade, a.Uf, a.Foto, a.Capa, a.Verificada,
                a.Seguidores, a.Seguindo, a.EhMinha, a.Proximo,
                porPerto && a.Latitude is not null && a.Longitude is not null
                    ? MunicipioService.DistanciaKm(latitude!.Value, longitude!.Value, (double)a.Latitude, (double)a.Longitude)
                    : null));

        cartoes = porPerto
            ? cartoes.OrderBy(c => c.DistanciaKm ?? double.MaxValue).ThenByDescending(c => c.Seguidores)
            : cartoes.OrderByDescending(c => c.ProximoCampeonato is not null).ThenByDescending(c => c.Seguidores);

        return cartoes.Take(60).ToList();
    }

    // Arenas que a pessoa segue (bolinhas no topo), as que postaram por último primeiro
    public async Task<List<ArenaMini>> SeguindoAsync()
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.ArenaSeguidores.AsNoTracking()
            .Where(s => s.UsuarioCodigo == usuario && !s.Arena.Suspensa)
            .OrderByDescending(s => s.Arena.Posts.Max(p => (DateTime?)p.Data) ?? s.Data)
            .Select(s => new ArenaMini(s.Arena.Codigo, s.Arena.Slug, s.Arena.Nome, s.Arena.Foto, s.Arena.Verificada))
            .Take(30)
            .ToListAsync();
    }

    // Arenas da cidade (para o organizador escolher onde é o campeonato)
    public async Task<List<ArenaMini>> DaCidadeAsync(string? uf, string? cidade)
    {
        if (string.IsNullOrEmpty(uf) || string.IsNullOrEmpty(cidade)) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.AsNoTracking()
            .Where(a => a.Uf == uf && a.Cidade == cidade && !a.Suspensa)
            .OrderByDescending(a => a.Verificada).ThenBy(a => a.Nome)
            .Select(a => new ArenaMini(a.Codigo, a.Slug, a.Nome, a.Foto, a.Verificada))
            .Take(50)
            .ToListAsync();
    }

    // Confere a arena escolhida no campeonato: existe, não está suspensa e é da mesma cidade
    public async Task<bool> ArenaValidaAsync(int arenaCodigo, string? uf, string? cidade)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.AnyAsync(a => a.Codigo == arenaCodigo && !a.Suspensa && a.Uf == uf && a.Cidade == cidade);
    }

    public async Task<ArenaMini?> MiniAsync(int arenaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.AsNoTracking()
            .Where(a => a.Codigo == arenaCodigo && !a.Suspensa)
            .Select(a => new ArenaMini(a.Codigo, a.Slug, a.Nome, a.Foto, a.Verificada))
            .FirstOrDefaultAsync();
    }

    // ===================================================================
    // Campeonatos da arena
    // ===================================================================

    public async Task<List<CampeonatoDaArena>> CampeonatosAsync(int arenaCodigo)
    {
        var hoje = Relogio.Hoje;
        await using var db = await _dbFactory.CreateDbContextAsync();
        var lista = await db.Campeonatos.AsNoTracking()
            .Where(c => c.ArenaCodigo == arenaCodigo && c.Status != StatusCampeonato.Rascunho)
            .Select(c => new
            {
                c.Nome, c.Slug, c.Status, c.DataCampeonato, c.Modalidade, c.DataLimiteInscricao,
                Inscritos = c.Jogadores.Count()
            })
            .ToListAsync();

        return lista
            .Select(c => new CampeonatoDaArena(c.Nome, c.Slug, c.Status, c.DataCampeonato, c.Modalidade, c.Inscritos)
            {
                Aberto = c.Status == StatusCampeonato.Inscricoes && (c.DataLimiteInscricao == null || c.DataLimiteInscricao >= hoje)
            })
            // Abertos e em andamento primeiro; depois os mais recentes
            .OrderBy(c => c.Status == StatusCampeonato.Encerrado)
            .ThenBy(c => c.Status == StatusCampeonato.Encerrado ? 0 : c.Data?.DayNumber ?? int.MaxValue)
            .ThenByDescending(c => c.Data?.DayNumber ?? 0)
            .Take(60)
            .ToList();
    }

    // Campeonatos que podem ser marcados num post: os ligados à arena (menos rascunho)
    public async Task<List<(int Codigo, string Nome)>> CampeonatosParaMarcarAsync(int arenaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var lista = await db.Campeonatos.AsNoTracking()
            .Where(c => c.ArenaCodigo == arenaCodigo && c.Status != StatusCampeonato.Rascunho)
            .OrderByDescending(c => c.DataCampeonato)
            .Take(10)
            .Select(c => new { c.Codigo, c.Nome })
            .ToListAsync();
        return lista.Select(c => (c.Codigo, c.Nome)).ToList();
    }

    // O dono tira um campeonato do perfil (ex.: alguém marcou a arena por engano)
    public async Task<bool> TirarCampeonatoAsync(int arenaCodigo, string campeonatoSlug)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        if (!await PodeGerenciarAsync(db, arenaCodigo)) return false;
        var c = await db.Campeonatos.FirstOrDefaultAsync(x => x.Slug == campeonatoSlug && x.ArenaCodigo == arenaCodigo);
        if (c is null) return false;
        c.ArenaCodigo = null;
        await db.SaveChangesAsync();
        return true;
    }

    // ===================================================================
    // Posts
    // ===================================================================

    public async Task<List<MiniaturaPost>> MiniaturasAsync(int arenaCodigo, int pular)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.ArenaPosts.AsNoTracking()
            .Where(p => p.ArenaCodigo == arenaCodigo && p.Fotos.Any())
            .OrderByDescending(p => p.Data).ThenByDescending(p => p.Codigo)
            .Skip(pular).Take(PostsPorPagina)
            .Select(p => new MiniaturaPost(
                p.Codigo,
                p.Fotos.OrderBy(f => f.Ordem).Select(f => f.Arquivo).First(),
                p.Fotos.Count(),
                p.Curtidas.Count(),
                p.Comentarios.Count()))
            .ToListAsync();
    }

    // Feed: posts das arenas que a pessoa segue (e das dela). Paginado pela data do último post visto.
    public async Task<List<PostVisto>> FeedAsync(DateTime? antesDe, int? antesDoCodigo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = usuario.Value;

        var consulta = db.ArenaPosts.AsNoTracking()
            .Where(p => !p.Arena.Suspensa
                        && (p.Arena.DonoCodigo == u || p.Arena.Seguidores.Any(s => s.UsuarioCodigo == u)));
        if (antesDe is not null && antesDoCodigo is not null)
        {
            var d = antesDe.Value;
            var c = antesDoCodigo.Value;
            consulta = consulta.Where(p => p.Data < d || (p.Data == d && p.Codigo < c));
        }

        return await MontarPostsAsync(db, consulta.OrderByDescending(p => p.Data).ThenByDescending(p => p.Codigo).Take(8), comentarios: 2);
    }

    public async Task<PostVisto?> PostAsync(string arenaSlug, int codigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var consulta = db.ArenaPosts.AsNoTracking().Where(p => p.Codigo == codigo && p.Arena.Slug == arenaSlug);
        var post = (await MontarPostsAsync(db, consulta, comentarios: 200)).FirstOrDefault();
        if (post is null) return null;

        // Arena suspensa: só o dono e o administrador veem
        if (await db.Arenas.AnyAsync(a => a.Codigo == post.Arena.Codigo && a.Suspensa) && !post.EhDonoDaArena && !await EhAdminAsync())
            return null;
        return post;
    }

    private async Task<List<PostVisto>> MontarPostsAsync(CampeonatoContext db, IQueryable<ArenaPost> consulta, int comentarios)
    {
        var usuario = await UsuarioAsync();
        var u = usuario ?? -1;
        var admin = usuario is not null && await EhAdminAsync();

        // Consultas separadas para fotos e comentários (evita multiplicar linhas: 30 fotos x 200 comentários)
        var linhas = await consulta
            .AsSplitQuery()
            .Select(p => new
            {
                p.Codigo, p.Texto, p.Data, p.QuemComenta, p.Local, p.Latitude, p.Longitude,
                ArenaCodigo = p.Arena.Codigo, ArenaSlug = p.Arena.Slug, ArenaNome = p.Arena.Nome, ArenaFoto = p.Arena.Foto,
                ArenaVerificada = p.Arena.Verificada, p.Arena.DonoCodigo, ArenaSuspensa = p.Arena.Suspensa,
                CampeonatoNome = p.Campeonato != null ? p.Campeonato.Nome : null,
                CampeonatoSlug = p.Campeonato != null ? p.Campeonato.Slug : null,
                Fotos = p.Fotos.OrderBy(f => f.Ordem).Select(f => new FotoDoPost(f.Arquivo, f.Largura, f.Altura)).ToList(),
                Curtidas = p.Curtidas.Count(),
                Curtiu = p.Curtidas.Any(c => c.UsuarioCodigo == u),
                TotalComentarios = p.Comentarios.Count(),
                Ultimos = p.Comentarios.OrderByDescending(c => c.Data).ThenByDescending(c => c.Codigo).Take(comentarios)
                    .Select(c => new { c.Codigo, c.UsuarioCodigo, c.Usuario.Nome, c.Usuario.Foto, c.Texto, c.Data }).ToList(),
                Segue = p.Arena.Seguidores.Any(s => s.UsuarioCodigo == u),
                Bloqueado = db.ArenaBloqueios.Any(b => b.ArenaCodigo == p.ArenaCodigo && b.UsuarioCodigo == u)
            })
            .ToListAsync();

        return linhas.Select(p =>
        {
            var ehDono = p.DonoCodigo == u;
            string? motivo = null;
            if (usuario is null) motivo = "entrar";
            else if (p.ArenaSuspensa) motivo = "Arena suspensa";
            else if (p.QuemComenta == QuemComenta.Ninguem) motivo = "Comentários desligados";
            else if (p.Bloqueado && !ehDono) motivo = "Você não pode comentar aqui";
            else if (p.QuemComenta == QuemComenta.Seguidores && !p.Segue && !ehDono) motivo = "Só seguidores comentam";

            return new PostVisto
            {
                Codigo = p.Codigo,
                Arena = new ArenaMini(p.ArenaCodigo, p.ArenaSlug, p.ArenaNome, p.ArenaFoto, p.ArenaVerificada),
                Texto = p.Texto,
                Data = p.Data,
                CampeonatoNome = p.CampeonatoNome,
                CampeonatoSlug = p.CampeonatoSlug,
                QuemComenta = p.QuemComenta,
                Local = p.Local,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                Fotos = p.Fotos,
                Curtidas = p.Curtidas,
                Curtiu = p.Curtiu,
                TotalComentarios = p.TotalComentarios,
                Comentarios = p.Ultimos
                    .OrderBy(c => c.Data).ThenBy(c => c.Codigo)
                    .Select(c => new ComentarioVisto
                    {
                        Codigo = c.Codigo,
                        UsuarioCodigo = c.UsuarioCodigo,
                        Nome = c.UsuarioCodigo == p.DonoCodigo ? p.ArenaNome : NomeCurto.De(c.Nome),
                        Foto = c.Foto,
                        Texto = c.Texto,
                        Data = c.Data,
                        EhDaArena = c.UsuarioCodigo == p.DonoCodigo,
                        PodeApagar = c.UsuarioCodigo == u || ehDono || admin
                    }).ToList(),
                Logado = usuario is not null,
                PodeComentar = motivo is null,
                MotivoSemComentario = motivo,
                PodeApagar = ehDono || admin,
                EhDonoDaArena = ehDono
            };
        }).ToList();
    }

    // Nome da cidade mais perto de um ponto do GPS ("Guaíra - SP")
    public string? NomeDoLugar(double latitude, double longitude) =>
        _municipios.MaisProxima(latitude, longitude) is { } m ? $"{m.Nome} - {m.Uf}" : null;

    public async Task<Resultado> PublicarAsync(int arenaCodigo, string? texto, int? campeonatoCodigo, QuemComenta quem,
                                               IReadOnlyList<FotoPronta> fotos, LocalPost? local = null)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return Resultado.Falha("Sua sessão expirou. Entre de novo.");
        if (fotos.Count == 0) return Resultado.Falha("Escolha pelo menos 1 foto.");
        if (fotos.Count > MaximoFotosPorPost) return Resultado.Falha($"Até {MaximoFotosPorPost} fotos por post.");
        if (!Enum.IsDefined(quem)) quem = QuemComenta.Todos;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var arena = await db.Arenas.AsNoTracking().FirstOrDefaultAsync(a => a.Codigo == arenaCodigo);
        if (arena is null || !await PodeGerenciarAsync(db, arenaCodigo)) return Resultado.Falha("Você não pode postar nesta arena.");
        if (arena.Suspensa) return Resultado.Falha("Arena suspensa.");

        // Limites escondidos (contra robôs)
        var desde = DateTime.UtcNow.AddDays(-1);
        var postsHoje = await db.ArenaPosts.CountAsync(p => p.ArenaCodigo == arenaCodigo && p.Data >= desde);
        var fotosHoje = await db.ArenaFotos.CountAsync(f => f.Post.ArenaCodigo == arenaCodigo && f.Post.Data >= desde);
        if (postsHoje >= MaximoPostsPorDia || fotosHoje + fotos.Count > MaximoFotosPorDia)
            return Resultado.Falha("Muitas publicações seguidas. Tente de novo mais tarde.");

        if (campeonatoCodigo is not null &&
            !await db.Campeonatos.AnyAsync(c => c.Codigo == campeonatoCodigo && c.ArenaCodigo == arenaCodigo))
            campeonatoCodigo = null;

        var post = new ArenaPost
        {
            ArenaCodigo = arenaCodigo,
            Texto = TextoLimpo(texto, 2200),
            CampeonatoCodigo = campeonatoCodigo,
            QuemComenta = quem,
            Data = DateTime.UtcNow
        };

        if (local is not null && local.Latitude is >= -90 and <= 90 && local.Longitude is >= -180 and <= 180)
        {
            post.Latitude = Math.Round((decimal)local.Latitude, 5);
            post.Longitude = Math.Round((decimal)local.Longitude, 5);
            post.Local = Curto(local.Nome, 80) ?? NomeDoLugar(local.Latitude, local.Longitude) ?? "Local";
        }

        var publicadas = new List<string>();
        byte ordem = 0;
        foreach (var foto in fotos)
        {
            var arquivo = _fotos.Confirmar(foto.Temporario);
            if (arquivo is null) continue;   // expirou (12 h): segue sem ela
            publicadas.Add(arquivo);
            post.Fotos.Add(new ArenaFoto
            {
                Arquivo = arquivo,
                Ordem = ordem++,
                Largura = (short)Math.Clamp(foto.Largura, 1, short.MaxValue),
                Altura = (short)Math.Clamp(foto.Altura, 1, short.MaxValue)
            });
        }
        if (post.Fotos.Count == 0) return Resultado.Falha("As fotos expiraram. Escolha de novo.");

        db.ArenaPosts.Add(post);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha ao publicar post da arena {Arena}", arenaCodigo);
            foreach (var arquivo in publicadas) _fotos.Apagar(arquivo);
            return Resultado.Falha("Não foi possível publicar agora. Tente de novo.");
        }
        return new Resultado(true, Slug: arena.Slug, Codigo: post.Codigo);
    }

    public async Task<bool> ApagarPostAsync(int postCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var post = await db.ArenaPosts.Include(p => p.Fotos).FirstOrDefaultAsync(p => p.Codigo == postCodigo);
        if (post is null || !await PodeGerenciarAsync(db, post.ArenaCodigo)) return false;

        var arquivos = post.Fotos.Select(f => f.Arquivo).ToList();
        var comentarios = await db.ArenaComentarios.Where(c => c.PostCodigo == postCodigo).Select(c => c.Codigo).ToListAsync();

        await db.ArenaDenuncias.Where(d => d.PostCodigo == postCodigo
                                           || (d.ComentarioCodigo != null && comentarios.Contains(d.ComentarioCodigo.Value)))
            .ExecuteDeleteAsync();
        db.ArenaPosts.Remove(post);   // fotos, curtidas e comentários vão junto (cascata)
        await db.SaveChangesAsync();

        foreach (var arquivo in arquivos) _fotos.Apagar(arquivo);
        return true;
    }

    // ===================================================================
    // Curtir e comentar
    // ===================================================================

    // Devolve (curtiu, total); null se precisar entrar
    public async Task<(bool Curtiu, int Total)?> AlternarCurtidaAsync(int postCodigo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return null;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var existe = await db.ArenaCurtidas.FirstOrDefaultAsync(c => c.PostCodigo == postCodigo && c.UsuarioCodigo == usuario);
        if (existe is not null)
        {
            db.ArenaCurtidas.Remove(existe);
            await db.SaveChangesAsync();
        }
        else if (await db.ArenaPosts.AnyAsync(p => p.Codigo == postCodigo && !p.Arena.Suspensa))
        {
            db.ArenaCurtidas.Add(new ArenaCurtida { PostCodigo = postCodigo, UsuarioCodigo = usuario.Value });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (Duplicado(ex)) { /* dois toques rápidos */ }
        }

        var curtiu = await db.ArenaCurtidas.AnyAsync(c => c.PostCodigo == postCodigo && c.UsuarioCodigo == usuario);
        var total = await db.ArenaCurtidas.CountAsync(c => c.PostCodigo == postCodigo);
        return (curtiu, total);
    }

    public async Task<(ComentarioVisto? Comentario, string? Erro)> ComentarAsync(int postCodigo, string? texto)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return (null, "Entre para comentar.");

        var limpo = TextoLimpo(texto, 500);
        if (limpo is null) return (null, null);

        await using var db = await _dbFactory.CreateDbContextAsync();
        var u = usuario.Value;
        var post = await db.ArenaPosts.AsNoTracking()
            .Where(p => p.Codigo == postCodigo)
            .Select(p => new
            {
                p.ArenaCodigo, p.QuemComenta, p.Arena.DonoCodigo, p.Arena.Suspensa, p.Arena.Nome,
                Segue = p.Arena.Seguidores.Any(s => s.UsuarioCodigo == u),
                Bloqueado = db.ArenaBloqueios.Any(b => b.ArenaCodigo == p.ArenaCodigo && b.UsuarioCodigo == u)
            })
            .FirstOrDefaultAsync();
        if (post is null) return (null, "Post não encontrado.");

        var ehDono = post.DonoCodigo == u;
        if (post.Suspensa || post.QuemComenta == QuemComenta.Ninguem || (post.Bloqueado && !ehDono)
            || (post.QuemComenta == QuemComenta.Seguidores && !post.Segue && !ehDono))
            return (null, "Você não pode comentar neste post.");

        // Limites escondidos (contra robôs)
        var agora = DateTime.UtcNow;
        var dezMin = agora.AddMinutes(-10);
        var umDia = agora.AddDays(-1);
        if (await db.ArenaComentarios.CountAsync(c => c.UsuarioCodigo == u && c.Data >= dezMin) >= MaximoComentariosEm10Min
            || await db.ArenaComentarios.CountAsync(c => c.UsuarioCodigo == u && c.Data >= umDia) >= MaximoComentariosPorDia)
            return (null, "Muitos comentários seguidos. Espere um pouco.");

        var comentario = new ArenaComentario { PostCodigo = postCodigo, UsuarioCodigo = u, Texto = limpo, Data = agora };
        db.ArenaComentarios.Add(comentario);
        await db.SaveChangesAsync();

        var autor = await db.Usuarios.Where(x => x.Codigo == u).Select(x => new { x.Nome, x.Foto }).FirstAsync();
        return (new ComentarioVisto
        {
            Codigo = comentario.Codigo,
            UsuarioCodigo = u,
            Nome = ehDono ? post.Nome : NomeCurto.De(autor.Nome),
            Foto = autor.Foto,
            Texto = limpo,
            Data = agora,
            EhDaArena = ehDono,
            PodeApagar = true
        }, null);
    }

    public async Task<bool> ApagarComentarioAsync(int comentarioCodigo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null) return false;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var comentario = await db.ArenaComentarios.Include(c => c.Post).FirstOrDefaultAsync(c => c.Codigo == comentarioCodigo);
        if (comentario is null) return false;
        if (comentario.UsuarioCodigo != usuario && !await PodeGerenciarAsync(db, comentario.Post.ArenaCodigo)) return false;

        await db.ArenaDenuncias.Where(d => d.ComentarioCodigo == comentarioCodigo).ExecuteDeleteAsync();
        db.ArenaComentarios.Remove(comentario);
        await db.SaveChangesAsync();
        return true;
    }

    // O dono não deixa mais a pessoa comentar (e apaga os comentários dela nos posts da arena)
    public async Task<bool> BloquearAsync(int arenaCodigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        if (!await PodeGerenciarAsync(db, arenaCodigo)) return false;
        if (await db.Arenas.AnyAsync(a => a.Codigo == arenaCodigo && a.DonoCodigo == usuarioCodigo)) return false;

        if (!await db.ArenaBloqueios.AnyAsync(b => b.ArenaCodigo == arenaCodigo && b.UsuarioCodigo == usuarioCodigo))
        {
            db.ArenaBloqueios.Add(new ArenaBloqueio { ArenaCodigo = arenaCodigo, UsuarioCodigo = usuarioCodigo });
            try { await db.SaveChangesAsync(); }
            catch (DbUpdateException ex) when (Duplicado(ex)) { }
        }

        var deles = db.ArenaComentarios.Where(c => c.UsuarioCodigo == usuarioCodigo && c.Post.ArenaCodigo == arenaCodigo);
        var codigos = await deles.Select(c => c.Codigo).ToListAsync();
        await db.ArenaDenuncias.Where(d => d.ComentarioCodigo != null && codigos.Contains(d.ComentarioCodigo.Value)).ExecuteDeleteAsync();
        await deles.ExecuteDeleteAsync();
        return true;
    }

    public async Task<List<(int UsuarioCodigo, string Nome)>> BloqueadosAsync(int arenaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        if (!await PodeGerenciarAsync(db, arenaCodigo)) return new();
        var lista = await db.ArenaBloqueios.AsNoTracking()
            .Where(b => b.ArenaCodigo == arenaCodigo)
            .Join(db.Usuarios, b => b.UsuarioCodigo, u => u.Codigo, (b, u) => new { u.Codigo, u.Nome })
            .OrderBy(x => x.Nome)
            .ToListAsync();
        return lista.Select(x => (x.Codigo, NomeCurto.De(x.Nome))).ToList();
    }

    public async Task<bool> DesbloquearAsync(int arenaCodigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        if (!await PodeGerenciarAsync(db, arenaCodigo)) return false;
        await db.ArenaBloqueios.Where(b => b.ArenaCodigo == arenaCodigo && b.UsuarioCodigo == usuarioCodigo).ExecuteDeleteAsync();
        return true;
    }

    // ===================================================================
    // Denúncias
    // ===================================================================

    public async Task<bool> DenunciarAsync(int arenaCodigo, int? postCodigo, int? comentarioCodigo, MotivoDenuncia motivo)
    {
        var usuario = await UsuarioAsync();
        if (usuario is null || !Enum.IsDefined(motivo)) return false;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var desde = DateTime.UtcNow.AddDays(-1);
        if (await db.ArenaDenuncias.CountAsync(d => d.UsuarioCodigo == usuario && d.Data >= desde) >= MaximoDenunciasPorDia)
            return true;   // não conta para a pessoa; só não grava

        // Confere que o conteúdo existe e é desta arena
        if (comentarioCodigo is not null)
        {
            var c = await db.ArenaComentarios.AsNoTracking().Where(x => x.Codigo == comentarioCodigo)
                .Select(x => new { x.PostCodigo, x.Post.ArenaCodigo }).FirstOrDefaultAsync();
            if (c is null || c.ArenaCodigo != arenaCodigo) return false;
            postCodigo = c.PostCodigo;
        }
        else if (postCodigo is not null)
        {
            if (!await db.ArenaPosts.AnyAsync(p => p.Codigo == postCodigo && p.ArenaCodigo == arenaCodigo)) return false;
        }
        else if (!await db.Arenas.AnyAsync(a => a.Codigo == arenaCodigo))
        {
            return false;
        }

        db.ArenaDenuncias.Add(new ArenaDenuncia
        {
            ArenaCodigo = arenaCodigo,
            PostCodigo = postCodigo,
            ComentarioCodigo = comentarioCodigo,
            UsuarioCodigo = usuario.Value,
            Motivo = motivo
        });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex) when (Duplicado(ex)) { /* já tinha denunciado */ }
        return true;
    }

    // ===================================================================
    // Administrador do sistema (/admin)
    // ===================================================================

    public async Task<List<DenunciaAdmin>> DenunciasPendentesAsync()
    {
        if (!await EhAdminAsync()) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var linhas = await db.ArenaDenuncias.AsNoTracking()
            .Where(d => !d.Resolvida)
            .OrderBy(d => d.Data)
            .Take(300)
            .Select(d => new
            {
                d.Codigo, d.ArenaCodigo, ArenaNome = d.Arena.Nome, ArenaSlug = d.Arena.Slug, d.PostCodigo, d.ComentarioCodigo,
                ComentarioTexto = d.ComentarioCodigo == null ? null
                    : db.ArenaComentarios.Where(c => c.Codigo == d.ComentarioCodigo).Select(c => c.Texto).FirstOrDefault(),
                d.Motivo, Quem = d.Usuario.Nome, d.Data
            })
            .ToListAsync();

        // Uma linha por conteúdo denunciado (com quantas denúncias recebeu)
        return linhas
            .GroupBy(d => (d.ArenaCodigo, d.PostCodigo, d.ComentarioCodigo))
            .Select(g =>
            {
                var d = g.First();
                return new DenunciaAdmin(d.Codigo, d.ArenaNome, d.ArenaSlug, d.PostCodigo, d.ComentarioCodigo, d.ComentarioTexto,
                    g.GroupBy(x => x.Motivo).OrderByDescending(m => m.Count()).First().Key, NomeCurto.De(d.Quem), d.Data, g.Count());
            })
            .OrderByDescending(d => d.Total).ThenBy(d => d.Data)
            .Take(50)
            .ToList();
    }

    // removerConteudo: apaga o comentário ou o post denunciado. Em todo caso, encerra as denúncias dele.
    public async Task<bool> ResolverDenunciaAsync(int denunciaCodigo, bool removerConteudo)
    {
        if (!await EhAdminAsync()) return false;
        await using var db = await _dbFactory.CreateDbContextAsync();
        var d = await db.ArenaDenuncias.AsNoTracking().FirstOrDefaultAsync(x => x.Codigo == denunciaCodigo);
        if (d is null) return false;

        if (removerConteudo)
        {
            if (d.ComentarioCodigo is not null) await ApagarComentarioAsync(d.ComentarioCodigo.Value);
            else if (d.PostCodigo is not null) await ApagarPostAsync(d.PostCodigo.Value);
        }

        await db.ArenaDenuncias
            .Where(x => x.ArenaCodigo == d.ArenaCodigo && x.PostCodigo == d.PostCodigo && x.ComentarioCodigo == d.ComentarioCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Resolvida, true));
        return true;
    }

    public async Task<List<ArenaAdmin>> ArenasAdminAsync(string? busca)
    {
        if (!await EhAdminAsync()) return new();
        await using var db = await _dbFactory.CreateDbContextAsync();
        var consulta = db.Arenas.AsNoTracking();
        var termo = Curto(busca, 60);
        if (termo is not null)
        {
            var chave = ChaveDoNome(termo);
            consulta = consulta.Where(a => (chave.Length > 0 && a.NomeChave.Contains(chave)) || a.Slug.Contains(termo)
                                           || a.Cidade.Contains(termo) || a.Dono.Email.Contains(termo));
        }
        return await consulta
            .OrderByDescending(a => a.Suspensa).ThenByDescending(a => a.DataCriacao)
            .Take(50)
            .Select(a => new ArenaAdmin(a.Codigo, a.Slug, a.Nome, a.Cidade, a.Uf, a.Dono.Nome, a.Dono.Email,
                a.Verificada, a.Suspensa, a.Seguidores.Count(), a.Posts.Count(), a.DataCriacao))
            .ToListAsync();
    }

    public async Task<bool> AlternarVerificadaAsync(int arenaCodigo)
    {
        if (!await EhAdminAsync()) return false;
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.Where(a => a.Codigo == arenaCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Verificada, a => !a.Verificada)) > 0;
    }

    public async Task<bool> AlternarSuspensaAsync(int arenaCodigo)
    {
        if (!await EhAdminAsync()) return false;
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arenas.Where(a => a.Codigo == arenaCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Suspensa, a => !a.Suspensa)) > 0;
    }
}
