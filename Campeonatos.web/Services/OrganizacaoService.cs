using System.Linq.Expressions;
using System.Security.Cryptography;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Pessoa da lista de organização. Codigo = código do Coorganizador (0 no criador);
// UsuarioCodigo = a conta da pessoa. Situacao do criador vem como Ativo.
public record OrganizadorResumo(int Codigo, int UsuarioCodigo, string Nome, string Telefone, bool Criador, SituacaoCoorganizador Situacao);

// Resultado de abrir o link de convite para organizar
public enum SituacaoConviteOrganizador
{
    Invalido,       // link errado ou trocado pelo criador
    Encerrado,      // campeonato já acabou
    JaOrganiza,     // é o criador ou já foi aprovado
    Aguardando,     // já pediu: esperando o criador aprovar
    Removido,       // foi tirado ou recusado pelo criador: não entra de novo pelo link
    PodePedir
}

// Vários organizadores no mesmo campeonato:
// 1. o criador manda o link de convite;
// 2. a pessoa entra na conta e pede para organizar (fica "esperando aprovação", sem acesso a nada);
// 3. o criador aprova ou recusa na página do campeonato.
// Quem é aprovado pode fazer tudo no campeonato (inclusive apitar). Só o criador convida,
// aprova, recusa, tira e devolve o acesso. Link repassado para estranhos não dá acesso sozinho.
public class OrganizacaoService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;
    private readonly UsuarioAtual _usuarioAtual;

    public OrganizacaoService(IDbContextFactory<CampeonatoContext> dbFactory, UsuarioAtual usuarioAtual)
    {
        _dbFactory = dbFactory;
        _usuarioAtual = usuarioAtual;
    }

    // Filtro usado em todas as telas do organizador: o usuário criou o campeonato
    // ou foi aprovado para ajudar a organizar. Usuário null não organiza nada.
    public static Expression<Func<Campeonato, bool>> QuemOrganiza(int? usuarioCodigo) =>
        c => usuarioCodigo != null
             && (c.OrganizadorCodigo == usuarioCodigo
                 || c.Coorganizadores.Any(o => o.UsuarioCodigo == usuarioCodigo && o.Situacao == SituacaoCoorganizador.Ativo));

    // Confere de novo no banco se o usuário logado ainda organiza o campeonato.
    // As telas chamam antes de gravar: quem foi tirado com a página aberta não consegue mais mexer.
    public async Task<bool> AindaOrganizaAsync(int campeonatoCodigo)
    {
        var usuarioCodigo = await _usuarioAtual.ObterCodigoAsync();
        if (usuarioCodigo is null)
            return false;

        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Campeonatos
            .Where(QuemOrganiza(usuarioCodigo))
            .AnyAsync(c => c.Codigo == campeonatoCodigo);
    }

    // ============ Criador ============

    // Código do link de convite. Cria na primeira vez. Só o criador recebe o link.
    public async Task<string?> ObterConviteAsync(int campeonatoCodigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos
            .FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo && c.OrganizadorCodigo == usuarioCodigo);
        if (campeonato is null)
            return null;

        if (string.IsNullOrEmpty(campeonato.ConviteOrganizador))
        {
            campeonato.ConviteOrganizador = NovoCodigo();
            await db.SaveChangesAsync();
        }

        return campeonato.ConviteOrganizador;
    }

    // Gera outro link: o antigo para de funcionar (quem já organiza ou já pediu continua como está)
    public async Task<string?> TrocarConviteAsync(int campeonatoCodigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos
            .FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo && c.OrganizadorCodigo == usuarioCodigo);
        if (campeonato is null)
            return null;

        campeonato.ConviteOrganizador = NovoCodigo();
        await db.SaveChangesAsync();
        return campeonato.ConviteOrganizador;
    }

    // Criador primeiro, depois todo mundo que pediu (aprovados, esperando e tirados)
    public async Task<List<OrganizadorResumo>> ListarAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var criador = await db.Campeonatos.AsNoTracking()
            .Where(c => c.Codigo == campeonatoCodigo)
            .Select(c => new OrganizadorResumo(0, c.OrganizadorCodigo, c.Organizador.Nome, c.Organizador.Telefone, true, SituacaoCoorganizador.Ativo))
            .FirstOrDefaultAsync();

        var pessoas = await db.Coorganizadores.AsNoTracking()
            .Where(o => o.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(o => o.Usuario.Nome)
            .Select(o => new OrganizadorResumo(o.Codigo, o.UsuarioCodigo, o.Usuario.Nome, o.Usuario.Telefone, false, o.Situacao))
            .ToListAsync();

        if (criador is not null)
            pessoas.Insert(0, criador);
        return pessoas;
    }

    // Pedidos esperando aprovação. Só conta para o criador (para os outros devolve 0).
    public async Task<int> ContarPedidosAsync(int campeonatoCodigo)
    {
        var usuarioCodigo = await _usuarioAtual.ObterCodigoAsync();
        if (usuarioCodigo is null)
            return 0;

        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Coorganizadores.CountAsync(o => o.CampeonatoCodigo == campeonatoCodigo
                                                        && o.Campeonato.OrganizadorCodigo == usuarioCodigo
                                                        && o.Situacao == SituacaoCoorganizador.Pendente);
    }

    // Aprova um pedido ou devolve o acesso de quem foi tirado (só o criador)
    public Task AprovarAsync(int campeonatoCodigo, int usuarioCodigo, int coorganizadorCodigo) =>
        MudarSituacaoAsync(campeonatoCodigo, usuarioCodigo, coorganizadorCodigo, SituacaoCoorganizador.Ativo);

    // Recusa um pedido ou tira alguém da organização (só o criador).
    // A pessoa não consegue entrar de novo pelo link; o criador pode devolver o acesso depois.
    public Task RemoverAsync(int campeonatoCodigo, int usuarioCodigo, int coorganizadorCodigo) =>
        MudarSituacaoAsync(campeonatoCodigo, usuarioCodigo, coorganizadorCodigo, SituacaoCoorganizador.Removido);

    private async Task MudarSituacaoAsync(int campeonatoCodigo, int usuarioCodigo, int coorganizadorCodigo, SituacaoCoorganizador nova)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Coorganizadores
            .Where(o => o.Codigo == coorganizadorCodigo
                        && o.CampeonatoCodigo == campeonatoCodigo
                        && o.Campeonato.OrganizadorCodigo == usuarioCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(o => o.Situacao, nova));
    }

    // ============ Quem ajuda a organizar ============

    // Sai da organização por conta própria (só quem foi aprovado; o criador não sai).
    // Para voltar, pede de novo pelo link e o criador aprova. Quem foi tirado continua tirado.
    public async Task SairAsync(int campeonatoCodigo)
    {
        var usuarioCodigo = await _usuarioAtual.ObterCodigoAsync();
        if (usuarioCodigo is null)
            return;

        await using var db = await _dbFactory.CreateDbContextAsync();
        await db.Coorganizadores
            .Where(o => o.CampeonatoCodigo == campeonatoCodigo
                        && o.UsuarioCodigo == usuarioCodigo
                        && o.Situacao == SituacaoCoorganizador.Ativo)
            .ExecuteDeleteAsync();
    }

    // ============ Quem recebe o convite ============

    public async Task<SituacaoConviteOrganizador> VerificarConviteAsync(Campeonato campeonato, string? codigo, int usuarioCodigo)
    {
        if (campeonato.OrganizadorCodigo == usuarioCodigo)
            return SituacaoConviteOrganizador.JaOrganiza;

        // Quem já pediu não depende do link estar valendo
        await using var db = await _dbFactory.CreateDbContextAsync();
        var situacao = await db.Coorganizadores
            .Where(o => o.CampeonatoCodigo == campeonato.Codigo && o.UsuarioCodigo == usuarioCodigo)
            .Select(o => (SituacaoCoorganizador?)o.Situacao)
            .FirstOrDefaultAsync();

        switch (situacao)
        {
            case SituacaoCoorganizador.Ativo:
                return SituacaoConviteOrganizador.JaOrganiza;
            case SituacaoCoorganizador.Pendente:
                return SituacaoConviteOrganizador.Aguardando;
            case SituacaoCoorganizador.Removido:
                return SituacaoConviteOrganizador.Removido;
        }

        if (string.IsNullOrEmpty(campeonato.ConviteOrganizador) || codigo != campeonato.ConviteOrganizador)
            return SituacaoConviteOrganizador.Invalido;

        if (campeonato.Status == StatusCampeonato.Encerrado)
            return SituacaoConviteOrganizador.Encerrado;

        return SituacaoConviteOrganizador.PodePedir;
    }

    // Pede para organizar (fica esperando o criador aprovar). Devolve null quando deu certo, ou a mensagem de erro.
    public async Task<string?> PedirAsync(int campeonatoCodigo, string? codigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos.AsNoTracking().FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        var situacao = await VerificarConviteAsync(campeonato, codigo, usuarioCodigo);
        switch (situacao)
        {
            case SituacaoConviteOrganizador.Invalido:
                return "Este convite não vale mais. Peça um link novo a quem criou o campeonato.";
            case SituacaoConviteOrganizador.Encerrado:
                return "Este campeonato já foi encerrado.";
            case SituacaoConviteOrganizador.Removido:
                return MensagemRemovido;
            case SituacaoConviteOrganizador.JaOrganiza:
            case SituacaoConviteOrganizador.Aguardando:
                return null;
        }

        db.Coorganizadores.Add(new Coorganizador
        {
            CampeonatoCodigo = campeonatoCodigo,
            UsuarioCodigo = usuarioCodigo,
            DataAceite = DateTime.UtcNow,
            Situacao = SituacaoCoorganizador.Pendente
        });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Tocou duas vezes: o índice único (campeonato + usuário) barra o segundo
        }

        return null;
    }

    public const string MensagemRemovido =
        "Você não faz parte da organização deste campeonato. Se foi engano, fale com quem criou o campeonato.";

    // 32 letras/números aleatórios (impossível de adivinhar)
    private static string NovoCodigo() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}
