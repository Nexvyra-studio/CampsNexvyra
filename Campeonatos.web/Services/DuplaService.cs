using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Tudo o que a página do participante precisa mostrar
public class SituacaoDupla
{
    public Jogador Jogador { get; set; } = null!;
    public Jogador? Parceiro { get; set; }
    public List<Jogador> Disponiveis { get; set; } = new();
}

public class DuplaService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public DuplaService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // ============ Participante ============

    // CPF + 4 últimos dígitos do telefone
    public async Task<Jogador?> IdentificarAsync(int campeonatoCodigo, string cpf, string finalTelefone)
    {
        var numeros = CpfValidador.SomenteNumeros(cpf);
        var final = CpfValidador.SomenteNumeros(finalTelefone);
        if (numeros.Length != 11 || final.Length != 4)
            return null;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var jogador = await db.Jogadores.AsNoTracking()
            .FirstOrDefaultAsync(j => j.CampeonatoCodigo == campeonatoCodigo && j.Cpf == numeros);

        return jogador is not null && jogador.Telefone.EndsWith(final) ? jogador : null;
    }

    public async Task<SituacaoDupla?> ObterSituacaoAsync(int campeonatoCodigo, int jogadorCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var jogadores = await db.Jogadores.AsNoTracking()
            .Where(j => j.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(j => j.Nome)
            .ToListAsync();

        var eu = jogadores.FirstOrDefault(j => j.Codigo == jogadorCodigo);
        if (eu is null)
            return null;

        var duplas = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .ToListAsync();

        var situacao = new SituacaoDupla { Jogador = eu };

        var minhaDupla = duplas.FirstOrDefault(d => d.Jogador1Codigo == eu.Codigo || d.Jogador2Codigo == eu.Codigo);
        if (minhaDupla is not null)
        {
            var parceiroCodigo = minhaDupla.Jogador1Codigo == eu.Codigo ? minhaDupla.Jogador2Codigo : minhaDupla.Jogador1Codigo;
            situacao.Parceiro = jogadores.First(j => j.Codigo == parceiroCodigo);
            return situacao;
        }

        var emDupla = duplas.SelectMany(d => new[] { d.Jogador1Codigo, d.Jogador2Codigo }).ToHashSet();
        situacao.Disponiveis = jogadores
            .Where(j => j.Codigo != eu.Codigo && !emDupla.Contains(j.Codigo))
            .ToList();

        return situacao;
    }

    // O participante pode escolher (e desmanchar) a dupla desde que as inscrições abrem
    // até o professor sortear as chaves.
    public static bool EscolhaDuplasAberta(StatusCampeonato status) =>
        status is StatusCampeonato.Inscricoes or StatusCampeonato.FormacaoDuplas;

    // O participante escolhe o parceiro e a dupla já fica formada.
    // Devolve null quando deu certo, ou a mensagem de erro.
    public async Task<string?> EscolherParceiroAsync(int campeonatoCodigo, int jogadorCodigo, int parceiroCodigo)
    {
        if (jogadorCodigo == parceiroCodigo)
            return "Você não pode formar dupla com você mesmo.";

        await using var db = await _dbFactory.CreateDbContextAsync();

        var erro = await ValidarAsync(db, campeonatoCodigo, jogadorCodigo, parceiroCodigo, peloParticipante: true);
        if (erro is not null)
            return erro;

        return await FormarDuplaAsync(db, campeonatoCodigo, jogadorCodigo, parceiroCodigo);
    }

    // Qualquer um dos dois pode desmanchar a dupla (ex.: foi escolhido sem querer).
    // Devolve null quando deu certo, ou a mensagem de erro.
    public async Task<string?> DesmancharPeloParticipanteAsync(int campeonatoCodigo, int jogadorCodigo)
    {
        int? duplaCodigo;
        await using (var db = await _dbFactory.CreateDbContextAsync())
        {
            var status = await db.Campeonatos
                .Where(c => c.Codigo == campeonatoCodigo)
                .Select(c => (StatusCampeonato?)c.Status)
                .FirstOrDefaultAsync();

            if (status is null || !EscolhaDuplasAberta(status.Value))
                return "As chaves já foram sorteadas. Para trocar, fale com o organizador.";

            duplaCodigo = await db.Duplas
                .Where(d => d.CampeonatoCodigo == campeonatoCodigo
                            && (d.Jogador1Codigo == jogadorCodigo || d.Jogador2Codigo == jogadorCodigo))
                .Select(d => (int?)d.Codigo)
                .FirstOrDefaultAsync();
        }

        if (duplaCodigo is null)
            return null; // já estava sem dupla (ex.: o parceiro desmanchou antes)

        return await DesfazerAsync(campeonatoCodigo, duplaCodigo.Value);
    }

    // ============ Professor ============

    public async Task<string?> FormarManualAsync(int campeonatoCodigo, int jogador1Codigo, int jogador2Codigo)
    {
        if (jogador1Codigo == jogador2Codigo)
            return "Escolha duas pessoas diferentes.";

        await using var db = await _dbFactory.CreateDbContextAsync();

        var erro = await ValidarAsync(db, campeonatoCodigo, jogador1Codigo, jogador2Codigo, peloParticipante: false);
        if (erro is not null)
            return erro;

        return await FormarDuplaAsync(db, campeonatoCodigo, jogador1Codigo, jogador2Codigo);
    }

    public async Task<string?> DesfazerAsync(int campeonatoCodigo, int duplaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var dupla = await db.Duplas.FirstOrDefaultAsync(d => d.Codigo == duplaCodigo && d.CampeonatoCodigo == campeonatoCodigo);
        if (dupla is null)
            return "Dupla não encontrada.";

        if (dupla.ChaveCodigo is not null ||
            await db.Partidas.AnyAsync(p => p.DuplaACodigo == duplaCodigo || p.DuplaBCodigo == duplaCodigo))
            return "Essa dupla já está em uma chave ou tem jogos. Não dá para desfazer.";

        db.Duplas.Remove(dupla);
        await db.SaveChangesAsync();
        return null;
    }

    // ============ Regras comuns ============

    private static async Task<string?> ValidarAsync(CampeonatoContext db, int campeonatoCodigo, int jogadorA, int jogadorB, bool peloParticipante)
    {
        var status = await db.Campeonatos
            .Where(c => c.Codigo == campeonatoCodigo)
            .Select(c => (StatusCampeonato?)c.Status)
            .FirstOrDefaultAsync();

        if (status is null)
            return "Campeonato não encontrado.";

        if (peloParticipante && !EscolhaDuplasAberta(status.Value))
            return "A escolha de duplas não está aberta.";

        if (status is StatusCampeonato.EmAndamento or StatusCampeonato.Encerrado)
            return "O campeonato já começou.";

        var doCampeonato = await db.Jogadores
            .CountAsync(j => j.CampeonatoCodigo == campeonatoCodigo && (j.Codigo == jogadorA || j.Codigo == jogadorB));
        if (doCampeonato != 2)
            return "Participante não encontrado neste campeonato.";

        var jaTemDupla = await db.Duplas.AnyAsync(d =>
            d.Jogador1Codigo == jogadorA || d.Jogador2Codigo == jogadorA ||
            d.Jogador1Codigo == jogadorB || d.Jogador2Codigo == jogadorB);
        if (jaTemDupla)
            return "Essa pessoa acabou de formar dupla com outra pessoa. Escolha outra.";

        return null;
    }

    private static async Task<string?> FormarDuplaAsync(CampeonatoContext db, int campeonatoCodigo, int jogador1Codigo, int jogador2Codigo)
    {
        db.Duplas.Add(new Dupla
        {
            CampeonatoCodigo = campeonatoCodigo,
            Jogador1Codigo = jogador1Codigo,
            Jogador2Codigo = jogador2Codigo
        });

        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException)
        {
            // Duas escolhas ao mesmo tempo envolvendo a mesma pessoa: o banco barra a segunda
            // (UNIQUE de cada coluna + gatilho TR_Dupla_JogadorUnico, que confere as duas colunas)
            return "Essa pessoa acabou de formar dupla com outra pessoa. Escolha outra.";
        }
    }
}
