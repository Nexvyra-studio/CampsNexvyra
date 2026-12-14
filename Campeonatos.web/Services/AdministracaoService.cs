using System.Security.Claims;
using Campeonatos.web.Data;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Área do administrador do sistema (só os e-mails em "Administracao:Emails" do appsettings.json).
// Hoje: criar backup do banco (.bak) numa pasta do servidor. Nada é baixado pela internet.
public class AdministracaoService
{
    public const string Politica = "Administrador";

    // Um backup por vez no sistema inteiro
    private static readonly SemaphoreSlim _trava = new(1, 1);

    private readonly AuthenticationStateProvider _autenticacao;
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;
    private readonly IConfiguration _config;
    private readonly ILogger<AdministracaoService> _log;

    public AdministracaoService(AuthenticationStateProvider autenticacao, IDbContextFactory<CampeonatoContext> dbFactory,
                                IConfiguration config, ILogger<AdministracaoService> log)
    {
        _autenticacao = autenticacao;
        _dbFactory = dbFactory;
        _config = config;
        _log = log;
    }

    public string PastaBackup => _config["Administracao:PastaBackup"] is { Length: > 0 } p ? p : @"C:\Backups\Campeonatos";

    public static bool EmailAdministrador(IConfiguration config, string? email) =>
        !string.IsNullOrWhiteSpace(email) &&
        (config.GetSection("Administracao:Emails").Get<string[]>() ?? [])
            .Any(e => string.Equals(e.Trim(), email.Trim(), StringComparison.OrdinalIgnoreCase));

    // Confere o login E o banco: o e-mail do cookie precisa ser o mesmo da conta hoje
    public async Task<bool> EhAdministradorAsync()
    {
        var usuario = (await _autenticacao.GetAuthenticationStateAsync()).User;
        if (usuario.Identity?.IsAuthenticated != true) return false;

        var email = usuario.FindFirstValue(ClaimTypes.Email);
        if (!EmailAdministrador(_config, email)) return false;
        if (!int.TryParse(usuario.FindFirstValue(ClaimTypes.NameIdentifier), out var codigo)) return false;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var emailNoBanco = await db.Usuarios.Where(u => u.Codigo == codigo).Select(u => u.Email).FirstOrDefaultAsync();
        return EmailAdministrador(_config, emailNoBanco)
               && string.Equals(emailNoBanco?.Trim(), email?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    public record ArquivoBackup(string Nome, long Bytes, DateTime Data);
    public record SituacaoBackup(List<ArquivoBackup> Arquivos, long? BytesLivres, string? Problema);
    public record ResultadoBackup(bool Ok, string Mensagem, ArquivoBackup? Arquivo = null, TimeSpan? Tempo = null);

    public async Task<SituacaoBackup> ListarAsync()
    {
        if (!await EhAdministradorAsync()) return new([], null, "Sem acesso.");

        long? livres = null;
        try { livres = new DriveInfo(Path.GetPathRoot(PastaBackup)!).AvailableFreeSpace; } catch { }

        try
        {
            var arquivos = new DirectoryInfo(PastaBackup).GetFiles("*.bak")
                .OrderByDescending(a => a.LastWriteTime)
                .Select(a => new ArquivoBackup(a.Name, a.Length, a.LastWriteTime))
                .ToList();
            return new(arquivos, livres, null);
        }
        catch (DirectoryNotFoundException)
        {
            return new([], livres, "A pasta de backup ainda não existe. Rode Servidor\\PrepararBackup.cmd.");
        }
        catch (UnauthorizedAccessException)
        {
            return new([], livres, "O sistema não consegue ler a pasta. Rode Servidor\\PrepararBackup.cmd.");
        }
    }

    public async Task<ResultadoBackup> CriarBackupAsync()
    {
        if (!await EhAdministradorAsync()) return new(false, "Sem acesso.");
        if (!await _trava.WaitAsync(0)) return new(false, "Já tem um backup sendo criado. Espere terminar.");

        var quem = (await _autenticacao.GetAuthenticationStateAsync()).User.FindFirstValue(ClaimTypes.Email);
        var nome = $"Campeonatos_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.bak";
        var caminho = Path.Combine(PastaBackup, nome);
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            await using var conexao = new SqlConnection(_config.GetConnectionString("Padrao"));
            await conexao.OpenAsync();
            await using var comando = conexao.CreateCommand();
            // COPY_ONLY: não interfere em outros backups; CHECKSUM: confere as páginas enquanto copia
            comando.CommandText = """
                DECLARE @banco sysname = DB_NAME();
                BACKUP DATABASE @banco TO DISK = @arquivo
                    WITH COPY_ONLY, CHECKSUM, INIT, NAME = @nome;
                """;
            comando.Parameters.AddWithValue("@arquivo", caminho);
            comando.Parameters.AddWithValue("@nome", "Campeonatos - backup pela área do administrador");
            comando.CommandTimeout = 900;
            await comando.ExecuteNonQueryAsync();
            relogio.Stop();

            _log.LogInformation("Backup criado por {Email}: {Arquivo} em {Segundos:0.0}s", quem, caminho, relogio.Elapsed.TotalSeconds);

            ArquivoBackup? arquivo = null;
            try
            {
                var info = new FileInfo(caminho);
                if (info.Exists) arquivo = new(info.Name, info.Length, info.LastWriteTime);
            }
            catch { }
            return new(true, "Backup criado", arquivo ?? new(nome, 0, DateTime.Now), relogio.Elapsed);
        }
        catch (SqlException ex)
        {
            _log.LogError(ex, "Falha no backup pedido por {Email} em {Arquivo}", quem, caminho);
            var mensagem = ex.Number switch
            {
                262 => "O banco não deixou o sistema fazer backup. Rode Banco\\PermissaoBackup.sql no SSMS.",
                3201 => "O SQL Server não conseguiu gravar na pasta. Rode Servidor\\PrepararBackup.cmd.",
                _ when ex.Message.Contains("Operating system error", StringComparison.OrdinalIgnoreCase)
                     => "O SQL Server não conseguiu gravar na pasta. Rode Servidor\\PrepararBackup.cmd.",
                _ => $"O backup falhou (erro {ex.Number}). Detalhes no Visualizador de Eventos."
            };
            return new(false, mensagem);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Falha no backup pedido por {Email}", quem);
            return new(false, "O backup falhou. Detalhes no Visualizador de Eventos.");
        }
        finally
        {
            _trava.Release();
        }
    }
}
