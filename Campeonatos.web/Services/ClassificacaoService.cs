using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Números de uma dupla na chave
public class LinhaClassificacao
{
    public int DuplaCodigo { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int Jogos { get; set; }
    public int Vitorias { get; set; }
    public int Derrotas { get; set; }
    public int SetsPro { get; set; }
    public int SetsContra { get; set; }
    public int PontosPro { get; set; }
    public int PontosContra { get; set; }

    public int SaldoSets => SetsPro - SetsContra;
    public int SaldoPontos => PontosPro - PontosContra;
}

// Resultado de um jogo encerrado, do jeito que a classificação precisa
public record ResultadoJogo(int DuplaA, int DuplaB, int Vencedor, int SetsA, int SetsB, int PontosA, int PontosB);

public record ClassificacaoChave(int ChaveCodigo, string NomeChave, List<LinhaClassificacao> Linhas, int JogosFaltando);

public class ClassificacaoService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public ClassificacaoService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<ClassificacaoChave>> ObterAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await CalcularAsync(db, campeonatoCodigo);
    }

    // ================= Regra pura (sem banco) =================

    // Texto da regra para mostrar na tela
    public static string TextoDesempate(CriterioDesempate criterio) => criterio == CriterioDesempate.SaldoEntreEmpatadas
        ? "vitórias, saldo de pontos entre as empatadas, saldo de pontos no grupo, sorteio"
        : "vitórias, saldo de sets, saldo de pontos, confronto direto";

    // Regra antiga (Classico): vitórias > saldo de sets > saldo de pontos > confronto direto > nome
    // Regra nova (SaldoEntreEmpatadas): vitórias > saldo de pontos só nos jogos entre as empatadas
    //   (refaz só entre as que continuaram empatadas) > saldo de pontos no grupo > sorteio fixo
    public static List<LinhaClassificacao> Ordenar(Dictionary<int, string> duplas, List<ResultadoJogo> jogos,
        CriterioDesempate criterio = CriterioDesempate.Classico, int semente = 0)
    {
        var linhas = duplas.ToDictionary(d => d.Key, d => new LinhaClassificacao { DuplaCodigo = d.Key, Nome = d.Value });

        foreach (var j in jogos)
        {
            if (!linhas.TryGetValue(j.DuplaA, out var a) || !linhas.TryGetValue(j.DuplaB, out var b))
                continue;

            a.Jogos++; b.Jogos++;
            a.SetsPro += j.SetsA; a.SetsContra += j.SetsB;
            b.SetsPro += j.SetsB; b.SetsContra += j.SetsA;
            a.PontosPro += j.PontosA; a.PontosContra += j.PontosB;
            b.PontosPro += j.PontosB; b.PontosContra += j.PontosA;

            if (j.Vencedor == j.DuplaA) { a.Vitorias++; b.Derrotas++; }
            else { b.Vitorias++; a.Derrotas++; }
        }

        if (criterio == CriterioDesempate.SaldoEntreEmpatadas)
        {
            var ordem = new List<LinhaClassificacao>();
            foreach (var grupo in linhas.Values.GroupBy(l => l.Vitorias).OrderByDescending(g => g.Key))
                ordem.AddRange(DesempatarPorSaldo(grupo.ToList(), jogos, semente));
            return ordem;
        }

        // Agrupa quem empatou nos três primeiros critérios e desempata pelo confronto direto
        var resultado = new List<LinhaClassificacao>();
        var grupos = linhas.Values
            .GroupBy(l => (l.Vitorias, l.SaldoSets, l.SaldoPontos))
            .OrderByDescending(g => g.Key.Vitorias)
            .ThenByDescending(g => g.Key.SaldoSets)
            .ThenByDescending(g => g.Key.SaldoPontos);

        foreach (var grupo in grupos)
        {
            var empatados = grupo.ToList();
            if (empatados.Count == 1)
            {
                resultado.AddRange(empatados);
                continue;
            }

            // Vitórias só nos jogos entre os empatados
            var codigos = empatados.Select(l => l.DuplaCodigo).ToHashSet();
            var vitoriasDiretas = empatados.ToDictionary(l => l.DuplaCodigo, _ => 0);
            foreach (var j in jogos.Where(j => codigos.Contains(j.DuplaA) && codigos.Contains(j.DuplaB)))
                vitoriasDiretas[j.Vencedor]++;

            resultado.AddRange(empatados
                .OrderByDescending(l => vitoriasDiretas[l.DuplaCodigo])
                .ThenBy(l => l.Nome));
        }

        return resultado;
    }

    // Saldo de pontos só nos jogos entre as empatadas. Se ainda sobrar empate, refaz só entre as que
    // continuaram empatadas (com 2, vira o jogo entre elas: sempre tem vencedor). Se a conta não separar
    // ninguém (ex.: ainda não jogaram entre si), vale o saldo de pontos no grupo e, por último, o sorteio.
    private static List<LinhaClassificacao> DesempatarPorSaldo(List<LinhaClassificacao> empatadas, List<ResultadoJogo> jogos, int semente)
    {
        if (empatadas.Count <= 1)
            return empatadas;

        var codigos = empatadas.Select(l => l.DuplaCodigo).ToHashSet();
        var saldo = empatadas.ToDictionary(l => l.DuplaCodigo, _ => 0);
        foreach (var j in jogos.Where(j => codigos.Contains(j.DuplaA) && codigos.Contains(j.DuplaB)))
        {
            saldo[j.DuplaA] += j.PontosA - j.PontosB;
            saldo[j.DuplaB] += j.PontosB - j.PontosA;
        }

        var grupos = empatadas.GroupBy(l => saldo[l.DuplaCodigo]).OrderByDescending(g => g.Key).ToList();
        if (grupos.Count == 1)
            return empatadas
                .OrderByDescending(l => l.SaldoPontos)
                .ThenBy(l => Sorteio(semente, l.DuplaCodigo))
                .ToList();

        var ordem = new List<LinhaClassificacao>();
        foreach (var grupo in grupos)
            ordem.AddRange(DesempatarPorSaldo(grupo.ToList(), jogos, semente));
        return ordem;
    }

    // Sorteio fixo: sempre o mesmo resultado para a mesma dupla no mesmo campeonato
    // (a tabela é recalculada toda hora e não pode mudar de ordem sozinha)
    private static ulong Sorteio(int semente, int duplaCodigo)
    {
        var x = ((ulong)(uint)semente << 32) ^ (uint)duplaCodigo;
        x += 0x9E3779B97F4A7C15UL;
        x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
        return x ^ (x >> 31);
    }

    // ================= Banco =================

    public static async Task<List<ClassificacaoChave>> CalcularAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var criterio = await db.Campeonatos.AsNoTracking()
            .Where(c => c.Codigo == campeonatoCodigo)
            .Select(c => c.CriterioDesempate)
            .FirstOrDefaultAsync();

        var chaves = await db.Chaves.AsNoTracking()
            .Where(c => c.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(c => c.Nome)
            .ToListAsync();

        var duplas = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo && d.ChaveCodigo != null)
            .Select(d => new { d.Codigo, d.ChaveCodigo, Nome = NomeCurto.Dupla(d.Jogador1.Nome, d.Jogador2.Nome) })
            .ToListAsync();

        var partidas = await db.Partidas.AsNoTracking()
            .Include(p => p.Fase)
            .Include(p => p.Sets)
            .Where(p => p.ChaveCodigo != null && p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.Grupos)
            .ToListAsync();

        var lista = new List<ClassificacaoChave>();
        foreach (var chave in chaves)
        {
            var daChave = partidas.Where(p => p.ChaveCodigo == chave.Codigo).ToList();
            var resultados = daChave
                .Where(p => p.Status == StatusPartida.Encerrada && p.DuplaVencedoraCodigo != null)
                .Select(p =>
                {
                    var (sa, sb) = PlacarRegras.SetsVencidos(p.Sets, p.Fase);
                    return new ResultadoJogo(p.DuplaACodigo, p.DuplaBCodigo, p.DuplaVencedoraCodigo!.Value,
                        sa, sb, p.Sets.Sum(s => s.PontosDuplaA), p.Sets.Sum(s => s.PontosDuplaB));
                })
                .ToList();

            var nomes = duplas.Where(d => d.ChaveCodigo == chave.Codigo).ToDictionary(d => d.Codigo, d => d.Nome);
            lista.Add(new ClassificacaoChave(chave.Codigo, chave.Nome, Ordenar(nomes, resultados, criterio, campeonatoCodigo),
                daChave.Count(p => p.Status != StatusPartida.Encerrada)));
        }

        return lista;
    }
}
