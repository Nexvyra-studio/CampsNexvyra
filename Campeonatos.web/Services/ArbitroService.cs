using System.Security.Cryptography;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

public record JuizResumo(int Codigo, string Nome, string Telefone);

// Campeonato que o usuário pode apitar (aparece no início)
public record CampeonatoParaApitar(string Nome, string Slug, StatusCampeonato Status, DateOnly? Data, bool Organizador);

// Resultado de abrir o link de convite
public enum SituacaoConvite
{
    Invalido,       // link errado ou trocado pelo organizador
    Encerrado,      // campeonato já acabou
    JaEJuiz,        // já aceitou antes
    EOrganizador,   // organiza o campeonato (criou ou ajuda): já pode apitar
    Removido,       // foi tirado pelo organizador: não entra de novo pelo link
    PodeAceitar
}

// Juízes por convite: o organizador manda um link, a pessoa entra na conta e aceita.
// Só apita quem aceitou (ou o próprio organizador). O juiz escolhe a quadra na hora.
public class ArbitroService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public ArbitroService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // ============ Organizador ============

    // Código do link de convite. Cria na primeira vez.
    public async Task<string?> ObterConviteAsync(int campeonatoCodigo, int organizadorCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos
            .Where(OrganizacaoService.QuemOrganiza(organizadorCodigo))
            .FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return null;

        if (string.IsNullOrEmpty(campeonato.ConviteArbitro))
        {
            campeonato.ConviteArbitro = NovoCodigo();
            await db.SaveChangesAsync();
        }

        return campeonato.ConviteArbitro;
    }

    // Gera outro link: o antigo para de funcionar (quem já aceitou continua juiz)
    public async Task<string?> TrocarConviteAsync(int campeonatoCodigo, int organizadorCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos
            .Where(OrganizacaoService.QuemOrganiza(organizadorCodigo))
            .FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return null;

        campeonato.ConviteArbitro = NovoCodigo();
        await db.SaveChangesAsync();
        return campeonato.ConviteArbitro;
    }

    // Juízes que podem apitar (removidos = false) ou os que foram tirados (removidos = true)
    public async Task<List<JuizResumo>> ListarAsync(int campeonatoCodigo, bool removidos = false)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arbitros.AsNoTracking()
            .Where(a => a.CampeonatoCodigo == campeonatoCodigo && a.Removido == removidos)
            .OrderBy(a => a.Usuario.Nome)
            .Select(a => new JuizResumo(a.Codigo, a.Usuario.Nome, a.Usuario.Telefone))
            .ToListAsync();
    }

    // Tira o juiz: para de apitar na hora e não consegue entrar de novo pelo mesmo link
    public Task RemoverAsync(int campeonatoCodigo, int organizadorCodigo, int arbitroCodigo) =>
        MarcarRemovidoAsync(campeonatoCodigo, organizadorCodigo, arbitroCodigo, true);

    // Devolve o acesso a um juiz tirado por engano
    public Task DevolverAsync(int campeonatoCodigo, int organizadorCodigo, int arbitroCodigo) =>
        MarcarRemovidoAsync(campeonatoCodigo, organizadorCodigo, arbitroCodigo, false);

    private async Task MarcarRemovidoAsync(int campeonatoCodigo, int organizadorCodigo, int arbitroCodigo, bool removido)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        // Só quem organiza o campeonato (criou ou ajuda)
        var organiza = await db.Campeonatos
            .Where(OrganizacaoService.QuemOrganiza(organizadorCodigo))
            .AnyAsync(c => c.Codigo == campeonatoCodigo);
        if (!organiza)
            return;

        await db.Arbitros
            .Where(a => a.Codigo == arbitroCodigo && a.CampeonatoCodigo == campeonatoCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Removido, removido));
    }

    // ============ Juiz ============

    public async Task<SituacaoConvite> VerificarConviteAsync(Campeonato campeonato, string? codigo, int usuarioCodigo)
    {
        // Quem já pode apitar não depende do link estar valendo
        if (campeonato.OrganizadorCodigo == usuarioCodigo)
            return SituacaoConvite.EOrganizador;

        await using var db = await _dbFactory.CreateDbContextAsync();
        if (await db.Coorganizadores.AnyAsync(o => o.CampeonatoCodigo == campeonato.Codigo && o.UsuarioCodigo == usuarioCodigo
                                                    && o.Situacao == SituacaoCoorganizador.Ativo))
            return SituacaoConvite.EOrganizador;

        // Já aceitou antes: continua juiz, ou foi tirado (aí o link não serve mais para ele)
        var removido = await db.Arbitros
            .Where(a => a.CampeonatoCodigo == campeonato.Codigo && a.UsuarioCodigo == usuarioCodigo)
            .Select(a => (bool?)a.Removido)
            .FirstOrDefaultAsync();
        if (removido == true)
            return SituacaoConvite.Removido;
        if (removido == false)
            return SituacaoConvite.JaEJuiz;

        if (string.IsNullOrEmpty(campeonato.ConviteArbitro) || codigo != campeonato.ConviteArbitro)
            return SituacaoConvite.Invalido;

        if (campeonato.Status == StatusCampeonato.Encerrado)
            return SituacaoConvite.Encerrado;

        return SituacaoConvite.PodeAceitar;
    }

    // Devolve null quando deu certo, ou a mensagem de erro
    public async Task<string?> AceitarAsync(int campeonatoCodigo, string? codigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos.AsNoTracking().FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        var situacao = await VerificarConviteAsync(campeonato, codigo, usuarioCodigo);
        switch (situacao)
        {
            case SituacaoConvite.Invalido:
                return "Este convite não vale mais. Peça um link novo ao organizador.";
            case SituacaoConvite.Encerrado:
                return "Este campeonato já foi encerrado.";
            case SituacaoConvite.Removido:
                return MensagemRemovido;
            case SituacaoConvite.JaEJuiz:
            case SituacaoConvite.EOrganizador:
                return null;
        }

        db.Arbitros.Add(new Arbitro
        {
            CampeonatoCodigo = campeonatoCodigo,
            UsuarioCodigo = usuarioCodigo,
            DataAceite = DateTime.UtcNow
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
        "Você foi tirado da lista de juízes deste campeonato. Se foi engano, peça para quem organiza devolver o seu acesso.";

    // Pode apitar: aceitou o convite de juiz (e não foi tirado) ou organiza o campeonato (criou ou ajuda a organizar)
    public async Task<bool> PodeApitarAsync(int campeonatoCodigo, int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Campeonatos.Where(OrganizacaoService.QuemOrganiza(usuarioCodigo)).AnyAsync(c => c.Codigo == campeonatoCodigo)
            || await db.Arbitros.AnyAsync(a => a.CampeonatoCodigo == campeonatoCodigo && a.UsuarioCodigo == usuarioCodigo && !a.Removido);
    }

    // Campeonatos em que a pessoa é juiz e que ainda não acabaram
    public async Task<List<CampeonatoParaApitar>> ListarParaApitarAsync(int usuarioCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Arbitros.AsNoTracking()
            .Where(a => a.UsuarioCodigo == usuarioCodigo && !a.Removido && a.Campeonato.Status != StatusCampeonato.Encerrado)
            .OrderBy(a => a.Campeonato.DataCampeonato)
            .Select(a => new CampeonatoParaApitar(a.Campeonato.Nome, a.Campeonato.Slug, a.Campeonato.Status, a.Campeonato.DataCampeonato, false))
            .ToListAsync();
    }

    // 32 letras/números aleatórios (impossível de adivinhar)
    private static string NovoCodigo() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
}
