using Campeonatos.web.Data;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Um jogo da fase de grupos para a tabela ao vivo do celular (só nomes e placar, nada pessoal)
public record JogoTabela(string Chave, int Rodada, string NomeA, string NomeB, StatusPartida Status, string? Placar, bool? VenceuA, string? Quadra);

// Tudo o que a tela do placar ao vivo mostra (igual para todos os celulares)
public record PlacarAoVivo(StatusCampeonato Status, List<LugarPodio> Podio, List<QuadraPainel> Quadras, List<JogoAoVivo> Fila);

// Tudo o que a tela da tabela ao vivo mostra (igual para todos os celulares)
// Classificados: quem vai para o mata-mata (Ouro). Divisoes: com Prata/Bronze, a divisão de cada
// dupla classificada (0 Ouro, 1 Prata, 2 Bronze); vazio quando o campeonato tem uma divisão só.
public record TabelaAoVivo(List<ClassificacaoChave> Classificacao, HashSet<int> Classificados,
    List<FaseMataMata> MataMata, List<JogoTabela> Jogos, List<LugarPodio> Podio, Dictionary<int, int> Divisoes);

// Dados das telas públicas do QR code do telão.
// Placar e tabela passam pelo CacheAoVivo: o banco calcula uma vez a cada poucos segundos
// e todos os celulares abertos recebem a mesma resposta.
public class AoVivoService
{
    // Quanto tempo a mesma resposta vale (as telas atualizam a cada 3 e 5 segundos)
    private static readonly TimeSpan ValidadePlacar = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan ValidadeTabela = TimeSpan.FromSeconds(3);

    // O placar mostra só os primeiros da fila
    private const int JogosNaFila = 4;

    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;
    private readonly CacheAoVivo _cache;
    private readonly JogoService _jogos;
    private readonly MataMataService _mataMata;
    private readonly ClassificacaoService _classificacao;

    public AoVivoService(IDbContextFactory<CampeonatoContext> dbFactory, CacheAoVivo cache, JogoService jogos,
        MataMataService mataMata, ClassificacaoService classificacao)
    {
        _dbFactory = dbFactory;
        _cache = cache;
        _jogos = jogos;
        _mataMata = mataMata;
        _classificacao = classificacao;
    }

    public Task<PlacarAoVivo> ObterPlacarAsync(int campeonatoCodigo) =>
        _cache.ObterAsync($"placar:{campeonatoCodigo}", ValidadePlacar, async () =>
        {
            StatusCampeonato status;
            await using (var db = await _dbFactory.CreateDbContextAsync())
            {
                status = await db.Campeonatos
                    .Where(c => c.Codigo == campeonatoCodigo)
                    .Select(c => c.Status)
                    .FirstOrDefaultAsync();
            }

            // Acabou: só o pódio. Ainda não começou: nada de quadras.
            var podio = await _mataMata.ObterPodioAsync(campeonatoCodigo);
            if (podio.Any() || status != StatusCampeonato.EmAndamento)
                return new PlacarAoVivo(status, podio, new List<QuadraPainel>(), new List<JogoAoVivo>());

            var quadras = await _jogos.ListarQuadrasAsync(campeonatoCodigo);
            var fila = await _jogos.ListarFilaAsync(campeonatoCodigo, JogosNaFila);
            return new PlacarAoVivo(status, podio, quadras, fila);
        });

    public Task<TabelaAoVivo> ObterTabelaAsync(int campeonatoCodigo) =>
        _cache.ObterAsync($"tabela:{campeonatoCodigo}", ValidadeTabela, async () =>
        {
            var classificacao = await _classificacao.ObterAsync(campeonatoCodigo);

            List<int> vagasPorDivisao;
            await using (var db = await _dbFactory.CreateDbContextAsync())
            {
                vagasPorDivisao = await MataMataService.VagasPorDivisaoAsync(db, campeonatoCodigo);
            }

            var divisoes = new Dictionary<int, int>();
            HashSet<int> classificados;
            if (vagasPorDivisao.Count > 1)
            {
                divisoes = MataMataService.DivisaoDasDuplas(classificacao, vagasPorDivisao);
                classificados = divisoes.Where(d => d.Value == 0).Select(d => d.Key).ToHashSet();
            }
            else
            {
                classificados = MataMataService.Classificados(classificacao, vagasPorDivisao.FirstOrDefault());
            }

            var mataMata = await _mataMata.ObterAsync(campeonatoCodigo);
            var jogos = await ListarJogosDosGruposAsync(campeonatoCodigo);
            var podio = await _mataMata.ObterPodioAsync(campeonatoCodigo);
            return new TabelaAoVivo(classificacao, classificados, mataMata, jogos, podio, divisoes);
        });

    public async Task<List<JogoTabela>> ListarJogosDosGruposAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var jogos = await db.Partidas.AsNoTracking()
            .Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.Grupos)
            .OrderBy(p => p.Chave!.Nome).ThenBy(p => p.Rodada).ThenBy(p => p.Codigo)
            .Select(p => new
            {
                p.Codigo,
                Chave = p.Chave != null ? p.Chave.Nome : "",
                p.Rodada,
                p.Status,
                p.DuplaACodigo,
                p.DuplaVencedoraCodigo,
                p.Fase,
                A = NomeCurto.Dupla(p.DuplaA.Jogador1.Nome, p.DuplaA.Jogador2.Nome),
                B = NomeCurto.Dupla(p.DuplaB.Jogador1.Nome, p.DuplaB.Jogador2.Nome),
                Quadra = p.Quadra != null ? p.Quadra.Nome : null
            })
            .ToListAsync();

        var codigos = jogos.Select(j => j.Codigo).ToList();
        var sets = (await db.SetsPartida.AsNoTracking()
                .Where(s => codigos.Contains(s.PartidaCodigo))
                .OrderBy(s => s.Numero)
                .ToListAsync())
            .GroupBy(s => s.PartidaCodigo)
            .ToDictionary(g => g.Key, g => g.ToList());

        return jogos.Select(j =>
        {
            string? placar = null;
            if (j.Status != StatusPartida.Aguardando && sets.TryGetValue(j.Codigo, out var dosSets) && dosSets.Any())
            {
                if (j.Fase.MelhorDe == 1)
                {
                    // 1 set: mostra os pontos
                    var s = dosSets.Last();
                    placar = $"{s.PontosDuplaA} x {s.PontosDuplaB}";
                }
                else
                {
                    // Mais sets: mostra os sets vencidos (e os pontos do set atual, se estiver jogando)
                    var fechados = j.Status == StatusPartida.Encerrada ? dosSets : dosSets.Take(dosSets.Count - 1);
                    var (a, b) = PlacarRegras.SetsVencidos(fechados, j.Fase);
                    placar = j.Status == StatusPartida.Encerrada
                        ? $"{a} x {b} sets"
                        : $"{a} x {b} sets ({dosSets.Last().PontosDuplaA} x {dosSets.Last().PontosDuplaB})";
                }
            }

            bool? venceuA = j.DuplaVencedoraCodigo is null ? null : j.DuplaVencedoraCodigo == j.DuplaACodigo;
            return new JogoTabela(j.Chave, j.Rodada, j.A, j.B, j.Status, placar, venceuA,
                j.Status == StatusPartida.Encerrada ? null : j.Quadra);
        }).ToList();
    }
}
