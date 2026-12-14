using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Regras de uma fase, preenchidas na tela antes de confirmar
public class ConfigFase
{
    public string Nome { get; set; } = string.Empty;
    public TipoFase Tipo { get; set; }
    public int PontosPorSet { get; set; } = 21;
    public bool DiferencaMinima { get; set; } = true;
    public int MelhorDe { get; set; } = 1;

    // Mata-mata: 0 = Ouro | 1 = Prata | 2 = Bronze
    public int Divisao { get; set; }
}

// Uma dupla com os nomes já prontos para mostrar
public record DuplaResumo(int Codigo, string Nome1, string Nome2)
{
    public string Nome => NomeCurto.Dupla(Nome1, Nome2);   // só os 2 primeiros nomes de cada um
}

// Um jogo gerado pelo rodízio (antes de salvar)
public record JogoGerado(int Rodada, int DuplaA, int DuplaB);

// Chaves já salvas, prontas para mostrar (tela de chaves e imagem para compartilhar)
public record JogoResumo(int Rodada, string DuplaA, string DuplaB);
public record ChaveComJogos(string Nome, List<DuplaResumo> Duplas, List<JogoResumo> Jogos);

public class ChaveService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public ChaveService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // ================= Regras puras (sem banco) =================

    // Letras das chaves: 0 -> A, 1 -> B ...
    public static string LetraChave(int indice) => ((char)('A' + indice)).ToString();

    // 10 duplas, 4 por chave -> 3 chaves
    public static int QuantidadeDeChaves(int totalDuplas, int duplasPorChave) =>
        Math.Max(1, (int)Math.Ceiling(totalDuplas / (double)duplasPorChave));

    // Embaralha e distribui de forma equilibrada (10 duplas em 3 chaves -> 4, 3, 3)
    public static List<List<DuplaResumo>> Sortear(IList<DuplaResumo> duplas, int quantidadeChaves, Random? aleatorio = null)
    {
        aleatorio ??= Random.Shared;
        var embaralhadas = duplas.OrderBy(_ => aleatorio.Next()).ToList();

        var chaves = Enumerable.Range(0, quantidadeChaves).Select(_ => new List<DuplaResumo>()).ToList();
        for (var i = 0; i < embaralhadas.Count; i++)
            chaves[i % quantidadeChaves].Add(embaralhadas[i]);

        return chaves;
    }

    // Fases do mata-mata a partir do total de classificados
    // 2 -> Final | 4 -> Semifinal, Final | 8 -> Quartas, Semifinal, Final | 16 -> Oitavas...
    public static List<string> FasesMataMata(int totalClassificados)
    {
        if (totalClassificados < 2)
            return new List<string>();

        var fases = new List<string>();
        var vagas = 2;
        while (vagas < totalClassificados)
            vagas *= 2;

        while (vagas >= 2)
        {
            fases.Add(vagas switch
            {
                2 => "Final",
                4 => "Semifinal",
                8 => "Quartas de final",
                16 => "Oitavas de final",
                _ => $"Rodada de {vagas}"
            });
            vagas /= 2;
        }

        return fases;
    }

    // Todos contra todos pelo "método do círculo" (em giro):
    // - Rodada 1: a 1ª joga com a última, a 2ª com a penúltima... (10 duplas: 1x10, 2x9, 3x8, 4x7, 5x6)
    // - A 1ª fica fixa como base e as outras giram uma posição a cada rodada (rodada 2: 1x9, 10x8, 2x7...)
    // - Número ímpar: entra uma "folga" fixa no lugar da base. Na rodada 1 a última dupla folga
    //   (9 duplas: 9 folga, 1x8, 2x7, 3x6, 4x5) e a folga vai girando: cada dupla folga uma vez.
    // Em cada rodada, cada dupla joga no máximo uma vez.
    public static List<JogoGerado> GerarRodizio(IList<int> duplas)
    {
        var lista = duplas.Select(d => (int?)d).ToList();
        if (lista.Count % 2 == 1)
            lista.Insert(0, null); // a folga vira a base fixa do giro

        var n = lista.Count;
        var jogos = new List<JogoGerado>();

        for (var rodada = 0; rodada < n - 1; rodada++)
        {
            for (var i = 0; i < n / 2; i++)
            {
                var a = lista[i];
                var b = lista[n - 1 - i];
                if (a is not null && b is not null)
                {
                    // Alterna o lado para ninguém ser sempre a "dupla A"
                    jogos.Add(rodada % 2 == 0
                        ? new JogoGerado(rodada + 1, a.Value, b.Value)
                        : new JogoGerado(rodada + 1, b.Value, a.Value));
                }
            }

            // Gira todo mundo menos o primeiro
            var ultimo = lista[n - 1];
            lista.RemoveAt(n - 1);
            lista.Insert(1, ultimo);
        }

        return jogos;
    }

    // ================= Banco =================

    public async Task<List<DuplaResumo>> ListarDuplasAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(d => d.Jogador1.Nome)
            .Select(d => new DuplaResumo(d.Codigo, d.Jogador1.Nome, d.Jogador2.Nome))
            .ToListAsync();
    }

    public async Task<List<ChaveComJogos>> ObterTabelaAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var chaves = await db.Chaves.AsNoTracking()
            .Where(c => c.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(c => c.Nome)
            .ToListAsync();

        if (!chaves.Any())
            return new List<ChaveComJogos>();

        var duplas = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .Select(d => new { d.ChaveCodigo, Resumo = new DuplaResumo(d.Codigo, d.Jogador1.Nome, d.Jogador2.Nome) })
            .ToListAsync();
        var nomes = duplas.ToDictionary(d => d.Resumo.Codigo, d => d.Resumo.Nome);

        var codigosChaves = chaves.Select(c => c.Codigo).ToList();
        var jogos = await db.Partidas.AsNoTracking()
            .Where(p => p.ChaveCodigo != null && codigosChaves.Contains(p.ChaveCodigo.Value))
            .OrderBy(p => p.Rodada).ThenBy(p => p.Codigo)
            .ToListAsync();

        return chaves.Select(c => new ChaveComJogos(
            c.Nome,
            duplas.Where(d => d.ChaveCodigo == c.Codigo).Select(d => d.Resumo).OrderBy(d => d.Nome1).ToList(),
            jogos.Where(j => j.ChaveCodigo == c.Codigo)
                .Select(j => new JogoResumo(j.Rodada, nomes[j.DuplaACodigo], nomes[j.DuplaBCodigo]))
                .ToList()
        )).ToList();
    }

    // Fases na ordem em que são jogadas: grupos, mata-mata e, logo antes da final, a disputa
    // do 3º lugar (só quando a premiação pede e existe semifinal). Garante isso mesmo que a
    // tela mande a lista de outro jeito.
    public static List<ConfigFase> OrdenarFases(List<ConfigFase> fases, int lugaresPremiados, bool disputaTerceiro)
    {
        var grupos = fases.Where(f => f.Tipo == TipoFase.Grupos).ToList();
        var eliminatorias = fases.Where(f => f.Tipo == TipoFase.Eliminatoria).ToList();
        var terceiro = fases.FirstOrDefault(f => f.Tipo == TipoFase.TerceiroLugar);

        var ordenadas = new List<ConfigFase>(grupos);
        if (!PremiacaoRegras.PrecisaDisputaTerceiro(lugaresPremiados, disputaTerceiro, eliminatorias.Count))
        {
            ordenadas.AddRange(eliminatorias);
            return ordenadas;
        }

        // Sem as regras da tela: usa as mesmas da semifinal
        var semifinal = eliminatorias[^2];
        terceiro ??= new ConfigFase
        {
            Nome = PremiacaoRegras.NomeFaseTerceiro,
            Tipo = TipoFase.TerceiroLugar,
            PontosPorSet = semifinal.PontosPorSet,
            DiferencaMinima = semifinal.DiferencaMinima,
            MelhorDe = semifinal.MelhorDe
        };

        ordenadas.AddRange(eliminatorias.Take(eliminatorias.Count - 1));
        ordenadas.Add(terceiro);
        ordenadas.Add(eliminatorias[^1]);
        return ordenadas;
    }

    // Fases que vão para o banco: grupos + o mata-mata de cada divisão (Ouro, Prata, Bronze), já na ordem de jogo.
    // As regras da tela valem por rodada: a semifinal do Ouro e a da Prata usam as mesmas.
    // Com uma divisão só, sai exatamente como sempre (mesmos nomes, mesma ordem).
    public static List<ConfigFase> MontarFasesDasDivisoes(List<ConfigFase> modelos, IReadOnlyList<int> vagasPorDivisao,
        int lugaresPremiados, bool disputaTerceiro)
    {
        var divisoes = vagasPorDivisao.Count;
        var regras = modelos.Where(f => f.Tipo == TipoFase.Eliminatoria)
            .GroupBy(f => PremiacaoRegras.NomeBase(f.Nome))
            .ToDictionary(g => g.Key, g => g.First());
        var regraTerceiro = modelos.FirstOrDefault(f => f.Tipo == TipoFase.TerceiroLugar);

        var todas = modelos.Where(f => f.Tipo == TipoFase.Grupos).Take(1).ToList();
        for (var d = 0; d < divisoes; d++)
        {
            var nomes = FasesMataMata(vagasPorDivisao[d]);
            var eliminatorias = nomes.Select(nome =>
            {
                regras.TryGetValue(nome, out var regra);
                return new ConfigFase
                {
                    Nome = PremiacaoRegras.NomeFase(nome, d, divisoes),
                    Tipo = TipoFase.Eliminatoria,
                    Divisao = d,
                    PontosPorSet = regra?.PontosPorSet ?? 21,
                    DiferencaMinima = regra?.DiferencaMinima ?? true,
                    // Normalmente a final é melhor de 3
                    MelhorDe = regra?.MelhorDe ?? (nome == "Final" ? 3 : 1)
                };
            }).ToList();
            todas.AddRange(eliminatorias);

            // Com divisões, todo pódio vai até o 3º lugar
            var lugares = divisoes > 1 ? 3 : lugaresPremiados;
            if (PremiacaoRegras.PrecisaDisputaTerceiro(lugares, disputaTerceiro, eliminatorias.Count))
            {
                var semifinal = eliminatorias[^2];
                todas.Add(new ConfigFase
                {
                    Nome = PremiacaoRegras.NomeFase(PremiacaoRegras.NomeFaseTerceiro, d, divisoes),
                    Tipo = TipoFase.TerceiroLugar,
                    Divisao = d,
                    PontosPorSet = regraTerceiro?.PontosPorSet ?? semifinal.PontosPorSet,
                    DiferencaMinima = regraTerceiro?.DiferencaMinima ?? semifinal.DiferencaMinima,
                    MelhorDe = regraTerceiro?.MelhorDe ?? semifinal.MelhorDe
                });
            }
        }

        return MataMataService.OrdemDasFases(todas, f => f.Tipo, f => f.Divisao);
    }

    // Confere as vagas de cada divisão. Com divisões: todas começam pelo menos na semifinal e
    // cada uma recebe pelo menos 3 duplas (pódio com 1º, 2º e 3º). Devolve o erro ou null.
    public static string? ConferirDivisoes(IReadOnlyList<int> vagasPorDivisao, int totalDuplas, int quantidadeChaves)
    {
        if (vagasPorDivisao.Count is < 1 or > 3)
            return "Escolha de 1 a 3 divisões.";

        bool PotenciaDe2(int v) => v >= 2 && (v & (v - 1)) == 0;

        if (vagasPorDivisao.Count == 1)
        {
            var vagas = vagasPorDivisao[0];
            if (vagas == 0 ? quantidadeChaves != 1 : !PotenciaDe2(vagas))
                return "Escolha onde o mata-mata começa.";
            return null;
        }

        var sobram = totalDuplas;
        for (var d = 0; d < vagasPorDivisao.Count; d++)
        {
            var vagas = vagasPorDivisao[d];
            if (!PotenciaDe2(vagas) || vagas < 4)
                return $"O mata-mata da divisão {PremiacaoRegras.NomeDivisao(d)} precisa começar pelo menos na semifinal.";

            var entram = Math.Min(vagas, sobram);
            if (entram < PremiacaoRegras.MinimoPorDivisao)
                return $"Não sobram duplas suficientes para a divisão {PremiacaoRegras.NomeDivisao(d)} (precisa de pelo menos {PremiacaoRegras.MinimoPorDivisao}).";
            sobram -= entram;
        }
        return null;
    }

    // Aviso de quando o campeonato mudou com a tela aberta (outro organizador mexeu): a tela recarrega
    public const string AvisoCampeonatoMudou =
        "O campeonato mudou enquanto esta página estava aberta (outro organizador mexeu). A página foi atualizada: confira e tente de novo.";

    // Salva chaves, fases, jogos e a premiação de uma vez (ou nada, se der erro no meio)
    // fases: as regras da tela (grupos + uma por rodada do mata-mata); vagasPorDivisao: onde o mata-mata
    // de cada divisão começa (1 item = só Ouro, como sempre foi).
    public async Task<string?> ConfirmarAsync(int campeonatoCodigo, List<List<DuplaResumo>> chaves, List<ConfigFase> fases,
        IReadOnlyList<int> vagasPorDivisao, int lugaresPremiados, bool disputaTerceiro)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var campeonato = await db.Campeonatos.FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        if (campeonato.Status != StatusCampeonato.FormacaoDuplas)
            return "As chaves só podem ser montadas na fase de formação de duplas.";

        // Outro organizador já confirmou com esta tela aberta
        if (await db.Chaves.AnyAsync(c => c.CampeonatoCodigo == campeonatoCodigo))
            return AvisoCampeonatoMudou;

        if (chaves.Any(c => c.Count < 2))
            return "Todas as chaves precisam ter pelo menos 2 duplas.";

        // As duplas da tela precisam ser exatamente as do banco: alguém pode ter formado
        // ou desfeito uma dupla com esta tela aberta (senão uma dupla ficaria sem chave)
        var codigosDaTela = chaves.SelectMany(c => c).Select(d => d.Codigo).OrderBy(c => c).ToList();
        var codigosDoBanco = await db.Duplas
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .Select(d => d.Codigo)
            .OrderBy(c => c)
            .ToListAsync();
        if (!codigosDaTela.SequenceEqual(codigosDoBanco))
            return AvisoCampeonatoMudou;

        var totalDuplas = chaves.Sum(c => c.Count);
        var erroDivisoes = ConferirDivisoes(vagasPorDivisao, totalDuplas, chaves.Count);
        if (erroDivisoes is not null)
            return erroDivisoes;

        // Com divisões, todo pódio vai até o 3º lugar
        var divisoes = vagasPorDivisao.Count;
        lugaresPremiados = divisoes > 1 ? 3 : Math.Clamp(lugaresPremiados, 1, PremiacaoRegras.Maximo(totalDuplas));
        fases = MontarFasesDasDivisoes(fases, vagasPorDivisao, lugaresPremiados, disputaTerceiro);

        await using (var transacao = await db.Database.BeginTransactionAsync())
        {
            try
            {
                await SalvarChavesAsync(db, campeonato, chaves, fases, lugaresPremiados, disputaTerceiro, divisoes);
                await transacao.CommitAsync();
            }
            catch (DbUpdateException)
            {
                // Dois organizadores confirmando no mesmo instante: o banco barra o segundo
                // (chave e fase não se repetem). Nada deste fica gravado.
                await transacao.RollbackAsync();
                return AvisoCampeonatoMudou;
            }
        }

        // Se as quadras já existem (ex.: sorteio refeito), já coloca um jogo em cada uma.
        // Fica fora da transação: a trava das quadras não espera o banco (nem o contrário).
        // Se falhar, as chaves já estão salvas: o próximo juiz que abrir a quadra chama o jogo.
        try
        {
            await JogoService.PreencherQuadrasAsync(db, campeonatoCodigo);
        }
        catch (Exception)
        {
            // Nada a fazer aqui
        }
        return null;
    }

    private static async Task SalvarChavesAsync(CampeonatoContext db, Campeonato campeonato, List<List<DuplaResumo>> chaves,
        List<ConfigFase> fases, int lugaresPremiados, bool disputaTerceiro, int divisoes)
    {
        var campeonatoCodigo = campeonato.Codigo;
        campeonato.LugaresPremiados = lugaresPremiados;
        campeonato.DisputaTerceiro = disputaTerceiro;
        campeonato.Divisoes = divisoes;

        // 1) Fases
        var faseEntidades = fases.Select((f, i) => new Fase
        {
            CampeonatoCodigo = campeonatoCodigo,
            Nome = f.Nome,
            Tipo = f.Tipo,
            PontosPorSet = f.PontosPorSet,
            DiferencaMinima = f.DiferencaMinima,
            MelhorDe = f.MelhorDe,
            Divisao = f.Divisao,
            Ordem = i + 1
        }).ToList();
        db.Fases.AddRange(faseEntidades);

        // 2) Chaves
        var chaveEntidades = chaves.Select((_, i) => new Chave
        {
            CampeonatoCodigo = campeonatoCodigo,
            Nome = $"Chave {LetraChave(i)}"
        }).ToList();
        db.Chaves.AddRange(chaveEntidades);

        await db.SaveChangesAsync();

        // 3) Duplas em cada chave + jogos todos contra todos
        var faseGrupos = faseEntidades.First(f => f.Tipo == TipoFase.Grupos);
        var duplasDoBanco = await db.Duplas.Where(d => d.CampeonatoCodigo == campeonatoCodigo).ToListAsync();

        for (var i = 0; i < chaves.Count; i++)
        {
            var codigos = chaves[i].Select(d => d.Codigo).ToList();

            foreach (var dupla in duplasDoBanco.Where(d => codigos.Contains(d.Codigo)))
                dupla.ChaveCodigo = chaveEntidades[i].Codigo;

            foreach (var jogo in GerarRodizio(codigos))
            {
                db.Partidas.Add(new Partida
                {
                    FaseCodigo = faseGrupos.Codigo,
                    ChaveCodigo = chaveEntidades[i].Codigo,
                    DuplaACodigo = jogo.DuplaA,
                    DuplaBCodigo = jogo.DuplaB,
                    Rodada = jogo.Rodada,
                    Status = StatusPartida.Aguardando
                });
            }
        }

        campeonato.Status = StatusCampeonato.EmAndamento;
        await db.SaveChangesAsync();
    }

    // Desfaz chaves, fases e jogos (só se nenhum jogo começou)
    public async Task<string?> RefazerAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var campeonato = await db.Campeonatos.FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null)
            return "Campeonato não encontrado.";

        var algumJogoComecou = await db.Partidas
            .AnyAsync(p => p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Status != StatusPartida.Aguardando);
        if (algumJogoComecou)
            return "Já existe jogo começado. Não dá para refazer o sorteio.";

        await using var transacao = await db.Database.BeginTransactionAsync();

        await db.Partidas.Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo).ExecuteDeleteAsync();
        await db.Duplas.Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ChaveCodigo, (int?)null));
        await db.Chaves.Where(c => c.CampeonatoCodigo == campeonatoCodigo).ExecuteDeleteAsync();
        await db.Fases.Where(f => f.CampeonatoCodigo == campeonatoCodigo).ExecuteDeleteAsync();

        campeonato.Status = StatusCampeonato.FormacaoDuplas;
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
        return null;
    }
}
