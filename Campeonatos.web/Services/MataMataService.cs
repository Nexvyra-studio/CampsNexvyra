using System.Data;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Um confronto do mata-mata para mostrar na tela
public record ConfrontoMataMata(string? NomeA, string? NomeB, string? Placar, bool? VenceuA, StatusPartida? Status)
{
    public bool PassaDireto => NomeA is null || NomeB is null;
}

// Divisao: 0 = Ouro (ou o único mata-mata) | 1 = Prata | 2 = Bronze
public record FaseMataMata(string Nome, int PontosPorSet, int MelhorDe, List<ConfrontoMataMata> Confrontos, int Divisao = 0);

public class MataMataService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public MataMataService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // ================= Regras puras (sem banco) =================

    // Posições das sementes no chaveamento: 4 -> [1,4,2,3]; 8 -> [1,8,4,5,2,7,3,6]
    // Assim o 1º e o 2º só se encontram na final.
    public static List<int> OrdemDoChaveamento(int tamanho)
    {
        var ordem = new List<int> { 1, 2 };
        while (ordem.Count < tamanho)
        {
            var novoTamanho = ordem.Count * 2;
            ordem = ordem.SelectMany(s => new[] { s, novoTamanho + 1 - s }).ToList();
        }
        return ordem;
    }

    // Vagas do mata-mata a partir de quantas fases eliminatórias foram criadas:
    // 1 fase (Final) = 2 | 2 (Semi, Final) = 4 | 3 (Quartas...) = 8 | 4 (Oitavas...) = 16
    public static int VagasDasFases(int fasesEliminatorias) =>
        fasesEliminatorias <= 0 ? 0 : 1 << fasesEliminatorias;

    // Melhor campanha primeiro (usado para comparar duplas de chaves diferentes)
    private static IEnumerable<(int Chave, LinhaClassificacao Linha)> PorCampanha(IEnumerable<(int Chave, LinhaClassificacao Linha)> lista) =>
        lista.OrderByDescending(x => x.Linha.Vitorias)
             .ThenByDescending(x => x.Linha.SaldoSets)
             .ThenByDescending(x => x.Linha.SaldoPontos)
             .ThenBy(x => x.Chave);

    // Quem vai para o mata-mata, separado por posição (todos os 1ºs, depois os 2ºs...).
    // Preenche as vagas posição por posição; quando uma posição não cabe inteira,
    // entram os de melhor campanha (ex.: Quartas com 3 chaves = 1ºs, 2ºs e os 2 melhores 3ºs).
    private static List<List<(int Chave, LinhaClassificacao Linha)>> SelecionarPorPosicao(List<ClassificacaoChave> classificacao, int vagas)
    {
        var resultado = new List<List<(int Chave, LinhaClassificacao Linha)>>();
        var restantes = vagas;
        var maiorChave = classificacao.Count == 0 ? 0 : classificacao.Max(c => c.Linhas.Count);

        for (var pos = 0; pos < maiorChave && restantes > 0; pos++)
        {
            var daPosicao = classificacao
                .Select((c, i) => (Chave: i, Linhas: c.Linhas))
                .Where(c => c.Linhas.Count > pos)
                .Select(c => (c.Chave, Linha: c.Linhas[pos]))
                .ToList();

            if (daPosicao.Count > restantes)
                daPosicao = PorCampanha(daPosicao).Take(restantes).ToList();

            resultado.Add(daPosicao);
            restantes -= daPosicao.Count;
        }

        return resultado;
    }

    // Duplas que se classificam (para pintar de verde na classificação)
    public static HashSet<int> Classificados(List<ClassificacaoChave> classificacao, int vagas) =>
        SelecionarPorPosicao(classificacao, vagas).SelectMany(p => p).Select(x => x.Linha.DuplaCodigo).ToHashSet();

    // ---------- Divisões (Ouro, Prata e Bronze) ----------

    // Classificação sem as duplas que já foram para uma divisão de cima.
    // Em cada chave quem sobrou sobe: na Prata, o melhor que sobrou de cada chave é o "1º".
    public static List<ClassificacaoChave> SemAsDuplas(List<ClassificacaoChave> classificacao, IReadOnlySet<int> fora) =>
        fora.Count == 0
            ? classificacao
            : classificacao.Select(c => c with { Linhas = c.Linhas.Where(l => !fora.Contains(l.DuplaCodigo)).ToList() }).ToList();

    // Chaveamento da 1ª fase de cada divisão, na ordem (Ouro, Prata, Bronze).
    // Cada divisão pega os melhores que sobraram das divisões de cima, com as mesmas regras do mata-mata
    // (cruzamento em casal, 1ºs o mais longe possível...). Com uma divisão só é o MontarChaveamento de sempre.
    public static List<List<int?>> MontarDivisoes(List<ClassificacaoChave> classificacao, IReadOnlyList<int> vagasPorDivisao)
    {
        var resultado = new List<List<int?>>();
        var usadas = new HashSet<int>();
        foreach (var vagas in vagasPorDivisao)
        {
            var chaveamento = MontarChaveamento(SemAsDuplas(classificacao, usadas), vagas);
            resultado.Add(chaveamento);
            foreach (var dupla in chaveamento)
            {
                if (dupla is { } codigo)
                    usadas.Add(codigo);
            }
        }
        return resultado;
    }

    // Divisão de cada dupla classificada (0 = Ouro, 1 = Prata, 2 = Bronze), para pintar a classificação
    public static Dictionary<int, int> DivisaoDasDuplas(List<ClassificacaoChave> classificacao, IReadOnlyList<int> vagasPorDivisao)
    {
        var divisoes = new Dictionary<int, int>();
        var chaveamentos = MontarDivisoes(classificacao, vagasPorDivisao);
        for (var d = 0; d < chaveamentos.Count; d++)
        {
            foreach (var dupla in chaveamentos[d])
            {
                if (dupla is { } codigo)
                    divisoes[codigo] = d;
            }
        }
        return divisoes;
    }

    // Ordem em que as fases são jogadas: grupos; depois, rodada a rodada, as fases de todas as divisões
    // (as quartas de todas, depois as semis de todas...); por fim os jogos de 3º lugar e as finais,
    // de Bronze para Ouro (a final do Ouro fecha o campeonato).
    // Com uma divisão só: grupos, mata-mata, disputa do 3º e a final (como sempre foi).
    // Dentro de cada divisão, as fases eliminatórias vêm na ordem em que estão na lista.
    public static List<T> OrdemDasFases<T>(IEnumerable<T> fases, Func<T, TipoFase> tipo, Func<T, int> divisao)
    {
        var lista = fases.ToList();
        var resultado = lista.Where(f => tipo(f) == TipoFase.Grupos).ToList();

        var porDivisao = lista
            .Where(f => tipo(f) != TipoFase.Grupos)
            .GroupBy(divisao)
            .OrderBy(g => g.Key)
            .Select(g => (Divisao: g.Key,
                          Eliminatorias: g.Where(f => tipo(f) == TipoFase.Eliminatoria).ToList(),
                          Terceiro: g.Where(f => tipo(f) == TipoFase.TerceiroLugar).ToList()))
            .ToList();
        if (!porDivisao.Any())
            return resultado;

        var maisFases = porDivisao.Max(d => d.Eliminatorias.Count);
        for (var faltam = maisFases; faltam >= 2; faltam--)
        {
            foreach (var d in porDivisao.Where(d => d.Eliminatorias.Count >= faltam))
                resultado.Add(d.Eliminatorias[d.Eliminatorias.Count - faltam]);
        }

        foreach (var d in porDivisao.OrderByDescending(d => d.Divisao))
            resultado.AddRange(d.Terceiro);
        foreach (var d in porDivisao.OrderByDescending(d => d.Divisao).Where(d => d.Eliminatorias.Any()))
            resultado.Add(d.Eliminatorias[^1]);

        return resultado;
    }

    // Monta os participantes da 1ª fase do mata-mata, já na ordem dos confrontos
    // (posições 0x1, 2x3...; os vencedores de 0x1 e de 2x3 se enfrentam na fase seguinte, e assim por diante).
    // null = vaga vazia: o adversário passa direto (só quando não há duplas para todas as vagas).
    //
    // 1. Confrontos da 1ª fase:
    //    - Cruzamento em "casal", quando o formato fecha certinho (número par de chaves, todas mandando
    //      a mesma quantidade de duplas e sem vaga vazia): chaves em pares A-B, C-D...;
    //      1º A x 2º B, 1º B x 2º A, 3º A x 4º B, 3º B x 4º A...
    //    - Nos outros formatos, os confrontos de antes (MontarChaveamentoAnterior).
    // 2. Lugar de cada confronto no chaveamento, escolhido para:
    //    a) os 1ºs de chave se encontrarem o mais tarde possível;
    //    b) duplas da mesma chave (revanche da fase de grupos) se encontrarem o mais tarde possível;
    //    c) os dois 1ºs de melhor campanha ficarem em lados opostos (só se encontram na final).
    public static List<int?> MontarChaveamento(List<ClassificacaoChave> classificacao, int vagasMataMata)
    {
        var porPosicao = SelecionarPorPosicao(classificacao, vagasMataMata);
        var total = porPosicao.Sum(p => p.Count);
        if (total < 2)
            return new List<int?>();

        var confrontos = ConfrontosEmCasal(classificacao.Count, porPosicao, total, vagasMataMata)
            ?? MontarChaveamentoAnterior(classificacao, vagasMataMata)
                .Chunk(2)
                .Select(par => (A: par[0], B: par[1]))
                .ToList();

        return OrganizarConfrontos(confrontos, DadosDosClassificados(porPosicao));
    }

    // Confrontos da 1ª fase como ficam guardados no banco: "12,,7,9" (vazio = passa direto)
    private static string SalvarChaveamento(List<int?> vagas) =>
        string.Join(",", vagas.Select(v => v?.ToString() ?? ""));

    // null quando não tem nada guardado (ou o texto não serve para estas vagas): aí calcula
    private static List<int?>? LerChaveamento(string? texto, int vagasMataMata)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var vagas = new List<int?>();
        foreach (var parte in texto.Split(','))
        {
            if (parte.Length == 0)
                vagas.Add(null);
            else if (int.TryParse(parte, out var codigo))
                vagas.Add(codigo);
            else
                return null;
        }

        return vagas.Count == vagasMataMata && vagas.Count >= 2 ? vagas : null;
    }

    // Chaveamento da 1ª fase quando ela pode já ter jogos criados. Campeonatos que começaram
    // o mata-mata com o chaveamento antigo continuam com ele (os jogos e quem passou direto
    // precisam bater com o que já foi criado).
    public static List<int?> ChaveamentoDaPrimeiraFase(List<ClassificacaoChave> classificacao, int vagasMataMata, IReadOnlyCollection<Partida> jogosDaPrimeiraFase)
    {
        var novo = MontarChaveamento(classificacao, vagasMataMata);
        if (jogosDaPrimeiraFase.Count == 0)
            return novo;

        var acertosNovo = ConfrontosQueBatem(novo, jogosDaPrimeiraFase);
        if (acertosNovo == novo.Count / 2)
            return novo;

        var anterior = MontarChaveamentoAnterior(classificacao, vagasMataMata);
        return ConfrontosQueBatem(anterior, jogosDaPrimeiraFase) > acertosNovo ? anterior : novo;
    }

    // Quantos confrontos do chaveamento batem com os jogos já criados (mesmas duplas na mesma posição;
    // vaga com quem passa direto não pode ter jogo)
    private static int ConfrontosQueBatem(List<int?> vagas, IReadOnlyCollection<Partida> jogos)
    {
        var acertos = 0;
        var pares = vagas.Chunk(2).ToList();
        for (var i = 0; i < pares.Count; i++)
        {
            var jogo = jogos.FirstOrDefault(p => p.Rodada == i + 1);
            if (pares[i][0] is { } a && pares[i][1] is { } b)
            {
                if (jogo is not null &&
                    ((jogo.DuplaACodigo == a && jogo.DuplaBCodigo == b) || (jogo.DuplaACodigo == b && jogo.DuplaBCodigo == a)))
                    acertos++;
            }
            else if (jogo is null)
            {
                acertos++;
            }
        }
        return acertos;
    }

    // Cruzamento em casal (A-B, C-D...). null quando o formato não fecha certinho.
    private static List<(int? A, int? B)>? ConfrontosEmCasal(
        int quantidadeChaves, List<List<(int Chave, LinhaClassificacao Linha)>> porPosicao, int total, int vagasMataMata)
    {
        if (quantidadeChaves < 2 || quantidadeChaves % 2 == 1)
            return null;
        if (total != vagasMataMata || (total & (total - 1)) != 0)
            return null;   // sobraria vaga vazia
        if (porPosicao.Any(p => p.Count != quantidadeChaves))
            return null;   // alguma posição entrou só em parte (ex.: os melhores 3ºs)

        var porChave = porPosicao.Count;
        int Dupla(int chave, int posicao) =>
            porPosicao[posicao - 1].First(x => x.Chave == chave).Linha.DuplaCodigo;

        var confrontos = new List<(int? A, int? B)>();
        for (var x = 0; x < quantidadeChaves; x += 2)
        {
            var y = x + 1;
            for (var posicao = 1; posicao <= porChave; posicao += 2)
            {
                if (posicao == porChave)
                {
                    // Número ímpar de classificados por chave: os últimos se enfrentam
                    confrontos.Add((Dupla(x, posicao), Dupla(y, posicao)));
                }
                else
                {
                    confrontos.Add((Dupla(x, posicao), Dupla(y, posicao + 1)));
                    confrontos.Add((Dupla(y, posicao), Dupla(x, posicao + 1)));
                }
            }
        }
        return confrontos;
    }

    // Chave, posição na chave e ordem de campanha (0 = melhor entre os da mesma posição) de cada classificado
    private static Dictionary<int, (int Chave, int Posicao, int Campanha)> DadosDosClassificados(
        List<List<(int Chave, LinhaClassificacao Linha)>> porPosicao)
    {
        var dados = new Dictionary<int, (int Chave, int Posicao, int Campanha)>();
        for (var pos = 0; pos < porPosicao.Count; pos++)
        {
            var ordem = PorCampanha(porPosicao[pos]).ToList();
            for (var i = 0; i < ordem.Count; i++)
                dados[ordem[i].Linha.DuplaCodigo] = (ordem[i].Chave, pos + 1, i);
        }
        return dados;
    }

    // Escolhe o lugar de cada confronto no chaveamento (os confrontos em si não mudam)
    private static List<int?> OrganizarConfrontos(
        List<(int? A, int? B)> confrontos, Dictionary<int, (int Chave, int Posicao, int Campanha)> dados)
    {
        var quantidade = confrontos.Count;
        var ordem = Enumerable.Range(0, quantidade).ToList();

        // Com até 2 confrontos não há o que escolher (e só potência de 2 forma chaveamento).
        // Busca só até 8 confrontos (315 jeitos): com 16 seriam mais de 600 milhões e o servidor travaria.
        // Acima disso fica na ordem em que os confrontos foram montados (já é um chaveamento equilibrado).
        if (quantidade >= 4 && quantidade <= 8 && (quantidade & (quantidade - 1)) == 0)
        {
            (long, long, long)? melhorCusto = null;
            foreach (var arranjo in Arranjos(ordem))
            {
                var custo = CustoDoArranjo(confrontos, arranjo, dados);
                if (melhorCusto is null || custo.CompareTo(melhorCusto.Value) < 0)
                {
                    melhorCusto = custo;
                    ordem = arranjo;
                }
            }
        }

        return ordem.SelectMany(i => new[] { confrontos[i].A, confrontos[i].B }).ToList();
    }

    // Quanto pior, maior: (1ºs se encontrando cedo, revanches da mesma chave cedo, os dois melhores 1ºs do mesmo lado)
    private static (long, long, long) CustoDoArranjo(
        List<(int? A, int? B)> confrontos, List<int> arranjo, Dictionary<int, (int Chave, int Posicao, int Campanha)> dados)
    {
        var niveis = 0;
        while ((1 << niveis) < arranjo.Count)
            niveis++;
        var maiorPosicao = dados.Values.Max(d => d.Posicao);

        // Cada dupla com o lugar do seu confronto
        var duplas = new List<(int Dupla, int Lugar)>();
        for (var lugar = 0; lugar < arranjo.Count; lugar++)
        {
            var (a, b) = confrontos[arranjo[lugar]];
            if (a is { } duplaA) duplas.Add((duplaA, lugar));
            if (b is { } duplaB) duplas.Add((duplaB, lugar));
        }

        long primeiros = 0, mesmaChave = 0, melhoresJuntos = 0;
        for (var i = 0; i < duplas.Count; i++)
        {
            for (var j = i + 1; j < duplas.Count; j++)
            {
                if (duplas[i].Lugar == duplas[j].Lugar)
                    continue; // já se enfrentam na 1ª fase: não depende do arranjo

                // Em que fase depois da 1ª podem se encontrar (niveis = final)
                int l1 = duplas[i].Lugar, l2 = duplas[j].Lugar, encontro = 0;
                while (l1 != l2) { l1 >>= 1; l2 >>= 1; encontro++; }
                var antesDaFinal = niveis - encontro;     // 0 = só na final
                var peso = (1L << (2 * antesDaFinal)) - 1; // quanto mais cedo, muito pior

                var x = dados[duplas[i].Dupla];
                var y = dados[duplas[j].Dupla];
                if (x.Posicao == 1 && y.Posicao == 1)
                {
                    primeiros += peso;
                    if (Math.Min(x.Campanha, y.Campanha) == 0 && Math.Max(x.Campanha, y.Campanha) == 1)
                        melhoresJuntos += antesDaFinal;
                }
                if (x.Chave == y.Chave)
                    mesmaChave += peso * (maiorPosicao + 1 - x.Posicao) * (maiorPosicao + 1 - y.Posicao);
            }
        }
        return (primeiros, mesmaChave, melhoresJuntos);
    }

    // Todos os jeitos diferentes de distribuir os confrontos no chaveamento
    // (sem repetir os que são só o espelho de outro: 8 confrontos = 315 jeitos)
    private static IEnumerable<List<int>> Arranjos(List<int> itens)
    {
        if (itens.Count == 1)
        {
            yield return itens;
            yield break;
        }

        var primeiro = itens[0];
        var resto = itens.Skip(1).ToList();
        foreach (var junto in Combinacoes(resto, itens.Count / 2 - 1))
        {
            var esquerda = new List<int> { primeiro };
            esquerda.AddRange(junto);
            var direita = resto.Where(x => !junto.Contains(x)).ToList();

            foreach (var e in Arranjos(esquerda))
                foreach (var d in Arranjos(direita))
                    yield return e.Concat(d).ToList();
        }
    }

    private static IEnumerable<List<int>> Combinacoes(List<int> itens, int quantidade)
    {
        if (quantidade == 0)
        {
            yield return new List<int>();
            yield break;
        }

        for (var i = 0; i <= itens.Count - quantidade; i++)
        {
            foreach (var resto in Combinacoes(itens.Skip(i + 1).ToList(), quantidade - 1))
            {
                var lista = new List<int> { itens[i] };
                lista.AddRange(resto);
                yield return lista;
            }
        }
    }

    // Chaveamento usado até 12/2026 (cabeças de chave pela letra da chave).
    // Continua valendo para os confrontos dos formatos em que o casal não fecha
    // e para os campeonatos que já começaram o mata-mata com ele.
    private static List<int?> MontarChaveamentoAnterior(List<ClassificacaoChave> classificacao, int vagasMataMata)
    {
        var quantidadeChaves = classificacao.Count;
        var porPosicao = SelecionarPorPosicao(classificacao, vagasMataMata);

        var total = porPosicao.Sum(p => p.Count);
        if (total < 2)
            return new List<int?>();

        var tamanho = 2;
        while (tamanho < total)
            tamanho *= 2;
        var temVagaVazia = tamanho != total;

        var sementes = new List<int>();
        for (var pos = 0; pos < porPosicao.Count; pos++)
        {
            IEnumerable<(int Chave, LinhaClassificacao Linha)> ordem;

            // Posição que entrou só em parte (ex.: os melhores 3ºs): já vem por campanha
            var parcial = porPosicao[pos].Count < classificacao.Count(c => c.Linhas.Count > pos);

            if (parcial)
            {
                ordem = porPosicao[pos];
            }
            else if (temVagaVazia)
            {
                // Quem passa direto são os melhores da mesma posição (melhor campanha)
                ordem = porPosicao[pos]
                    .OrderByDescending(x => x.Linha.Vitorias)
                    .ThenByDescending(x => x.Linha.SaldoSets)
                    .ThenByDescending(x => x.Linha.SaldoPontos)
                    .ThenBy(x => x.Chave);
            }
            else if (quantidadeChaves % 2 == 1 && quantidadeChaves > 1 && pos % 2 == 1)
            {
                // Número ímpar de chaves: inverte a ordem para não cruzar duplas da mesma chave
                ordem = porPosicao[pos].OrderByDescending(x => x.Chave);
            }
            else
            {
                // 2 chaves: A1, B1, A2, B2 -> 1º A x 2º B e 1º B x 2º A
                ordem = porPosicao[pos].OrderBy(x => x.Chave);
            }

            sementes.AddRange(ordem.Select(x => x.Linha.DuplaCodigo));
        }

        var vagas = OrdemDoChaveamento(tamanho)
            .Select(s => s <= sementes.Count ? (int?)sementes[s - 1] : null)
            .ToList();

        EvitarMesmaChave(vagas, porPosicao.SelectMany(p => p).ToDictionary(x => x.Linha.DuplaCodigo, x => x.Chave));
        return vagas;
    }

    // Se um confronto da 1ª fase ficou com duas duplas da mesma chave,
    // troca o adversário com o de outro confronto (quando a troca resolve os dois)
    private static void EvitarMesmaChave(List<int?> vagas, Dictionary<int, int> chaveDe)
    {
        bool Conflito(int i) =>
            vagas[i] is { } a && vagas[i + 1] is { } b && chaveDe[a] == chaveDe[b];

        for (var i = 0; i < vagas.Count; i += 2)
        {
            if (!Conflito(i))
                continue;

            for (var j = 0; j < vagas.Count; j += 2)
            {
                if (j == i || vagas[j] is null || vagas[j + 1] is null)
                    continue;

                (vagas[i + 1], vagas[j + 1]) = (vagas[j + 1], vagas[i + 1]);
                if (!Conflito(i) && !Conflito(j))
                    break;
                (vagas[i + 1], vagas[j + 1]) = (vagas[j + 1], vagas[i + 1]); // desfaz
            }
        }
    }

    // ================= Banco =================

    // Abre o banco, avança o mata-mata se der e chama jogos para as quadras livres
    public async Task VerificarAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        if (await AvancarAsync(db, campeonatoCodigo))
            await JogoService.PreencherQuadrasAsync(db, campeonatoCodigo);
    }

    // Chamado sempre que um jogo termina. Cria a próxima fase quando a anterior acabou
    // e encerra o campeonato quando a final acaba. Devolve true se criou jogos.
    //
    // Dois juízes terminando jogos no mesmo instante (ex.: as duas semis) chamam isto juntos.
    // Uma trava do próprio banco, por campeonato, faz um esperar o outro terminar: assim a
    // próxima fase (final, disputa do 3º...) nunca é criada duas vezes. O índice único
    // UX_Partida_MataMata_Posicao no banco é a segunda proteção.
    public static async Task<bool> AvancarAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        // A trava vale até o fim da transação; se quem chamou já abriu uma, usa a dela
        var transacaoPropria = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync()
            : null;

        try
        {
            // Esperou demais (o banco travou): não avança agora. A próxima chamada avança
            // (outro jogo terminando ou a página de chaves/quadras abrindo).
            if (!await TravarMataMataAsync(db, campeonatoCodigo))
                return false;

            var criou = await AvancarSemTravaAsync(db, campeonatoCodigo);

            if (transacaoPropria is not null)
                await transacaoPropria.CommitAsync();
            return criou;
        }
        catch (DbUpdateException) when (transacaoPropria is not null)
        {
            // Bateu no índice único: o jogo já tinha sido criado por outra chamada.
            // Desfaz o que esta tentou e limpa o que ficou pendente na memória.
            await transacaoPropria.RollbackAsync();
            db.ChangeTracker.Clear();
            return false;
        }
        finally
        {
            if (transacaoPropria is not null)
                await transacaoPropria.DisposeAsync();
        }
    }

    // Trava exclusiva do banco para o mata-mata deste campeonato (sp_getapplock).
    // Solta sozinha no fim da transação. Devolve false se não conseguiu em 15 segundos.
    private static async Task<bool> TravarMataMataAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var resultado = new SqlParameter("@resultado", SqlDbType.Int) { Direction = ParameterDirection.Output };
        var recurso = new SqlParameter("@recurso", SqlDbType.NVarChar, 255) { Value = $"campeonatos:mata-mata:{campeonatoCodigo}" };

        await db.Database.ExecuteSqlRawAsync(
            "EXEC @resultado = sp_getapplock @Resource = @recurso, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000",
            resultado, recurso);

        return resultado.Value is int valor && valor >= 0;
    }

    // Fases do mata-mata de uma divisão: eliminatórias na ordem e a disputa do 3º (se houver)
    private sealed record DivisaoMataMata(int Divisao, List<Fase> Eliminatorias, Fase? Terceiro);

    // Agrupa as fases (sem a de grupos) por divisão: Ouro, Prata, Bronze.
    // Campeonato antigo ou de uma divisão só: uma divisão (Ouro) com todo o mata-mata.
    private static List<DivisaoMataMata> AgruparPorDivisao(IEnumerable<Fase> fases) =>
        fases
            .Where(f => f.Tipo != TipoFase.Grupos)
            .GroupBy(f => f.Divisao)
            .OrderBy(g => g.Key)
            .Select(g => new DivisaoMataMata(
                g.Key,
                g.Where(f => f.Tipo == TipoFase.Eliminatoria).OrderBy(f => f.Ordem).ToList(),
                g.FirstOrDefault(f => f.Tipo == TipoFase.TerceiroLugar)))
            .Where(d => d.Eliminatorias.Any())
            .ToList();

    // Vagas do mata-mata de cada divisão, na ordem (Ouro, Prata, Bronze). Vazia = sem mata-mata.
    public static async Task<List<int>> VagasPorDivisaoAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var porDivisao = await db.Fases
            .Where(f => f.CampeonatoCodigo == campeonatoCodigo && f.Tipo == TipoFase.Eliminatoria)
            .GroupBy(f => f.Divisao)
            .Select(g => new { Divisao = g.Key, Fases = g.Count() })
            .ToListAsync();

        return porDivisao.OrderBy(d => d.Divisao).Select(d => VagasDasFases(d.Fases)).ToList();
    }

    // Quem joga a 1ª fase de cada divisão: o que ficou guardado quando os jogos foram criados;
    // antes disso, calcula pela classificação (cada divisão com os que sobraram das de cima).
    // Ouro de campeonato antigo, com jogos e sem nada guardado: compara com o chaveamento de antes.
    private static async Task<List<List<int?>>> PrimeirasFasesAsync(CampeonatoContext db, int campeonatoCodigo,
        List<DivisaoMataMata> divisoes, IReadOnlyCollection<Partida>? partidasConhecidas = null)
    {
        List<ClassificacaoChave>? classificacao = null;
        var resultado = new List<List<int?>>();
        var usadas = new HashSet<int>();

        foreach (var divisao in divisoes)
        {
            var primeira = divisao.Eliminatorias[0];
            var vagas = VagasDasFases(divisao.Eliminatorias.Count);
            var participantes = LerChaveamento(primeira.Chaveamento, vagas);

            if (participantes is null)
            {
                classificacao ??= await ClassificacaoService.CalcularAsync(db, campeonatoCodigo);
                if (resultado.Count == 0)
                {
                    var jogos = partidasConhecidas?.Where(p => p.FaseCodigo == primeira.Codigo).ToList()
                        ?? await db.Partidas.AsNoTracking().Where(p => p.FaseCodigo == primeira.Codigo).ToListAsync();
                    participantes = ChaveamentoDaPrimeiraFase(classificacao, vagas, jogos);
                }
                else
                {
                    participantes = MontarChaveamento(SemAsDuplas(classificacao, usadas), vagas);
                }
            }

            resultado.Add(participantes);
            foreach (var dupla in participantes)
            {
                if (dupla is { } codigo)
                    usadas.Add(codigo);
            }
        }

        return resultado;
    }

    private static async Task<bool> AvancarSemTravaAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var campeonato = await db.Campeonatos.FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null || campeonato.Status != StatusCampeonato.EmAndamento)
            return false;

        var faltamGrupos = await db.Partidas.AnyAsync(p =>
            p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.Grupos && p.Status != StatusPartida.Encerrada);
        if (faltamGrupos)
            return false;

        var fases = await db.Fases
            .Where(f => f.CampeonatoCodigo == campeonatoCodigo && f.Tipo != TipoFase.Grupos)
            .OrderBy(f => f.Ordem)
            .ToListAsync();
        var divisoes = AgruparPorDivisao(fases);

        if (!divisoes.Any())
        {
            // Sem mata-mata: o 1º da chave é o campeão
            campeonato.Status = StatusCampeonato.Encerrado;
            await db.SaveChangesAsync();
            return false;
        }

        var primeiras = await PrimeirasFasesAsync(db, campeonatoCodigo, divisoes);
        var criou = false;
        var todasAcabaram = true;

        // Cada divisão anda sozinha: as quartas do Ouro e da Prata são criadas juntas, e assim por diante
        for (var d = 0; d < divisoes.Count; d++)
        {
            // Disputa do 3º lugar: assim que as duas semifinais acabam, os perdedores se enfrentam
            if (await CriarDisputaTerceiroAsync(db, divisoes[d]))
                criou = true;

            var situacao = await AvancarDivisaoAsync(db, divisoes[d], primeiras[d]);
            if (situacao == SituacaoDivisao.CriouJogos)
                criou = true;
            if (situacao != SituacaoDivisao.FinalAcabou)
                todasAcabaram = false;
        }

        if (!todasAcabaram)
            return criou;

        // As finais acabaram. Se alguma disputa do 3º lugar ainda não terminou, espera por ela.
        var faltaTerceiro = await db.Partidas.AnyAsync(p =>
            p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.TerceiroLugar && p.Status != StatusPartida.Encerrada);
        if (faltaTerceiro)
            return criou;

        campeonato.Status = StatusCampeonato.Encerrado;
        await db.SaveChangesAsync();
        return criou;
    }

    private enum SituacaoDivisao { CriouJogos, EmAndamento, FinalAcabou }

    // Avança o mata-mata de uma divisão: cria a próxima fase quando a anterior acabou.
    // Divisão sem jogo possível (menos de 2 duplas) conta como acabada.
    private static async Task<SituacaoDivisao> AvancarDivisaoAsync(CampeonatoContext db, DivisaoMataMata divisao, List<int?> primeiraFase)
    {
        var participantes = primeiraFase;

        foreach (var fase in divisao.Eliminatorias)
        {
            var pares = participantes.Chunk(2).ToList();
            var jogos = await db.Partidas.Where(p => p.FaseCodigo == fase.Codigo).ToListAsync();

            if (!jogos.Any())
            {
                var criou = false;
                for (var i = 0; i < pares.Count; i++)
                {
                    if (pares[i][0] is { } a && pares[i][1] is { } b)
                    {
                        db.Partidas.Add(new Partida
                        {
                            FaseCodigo = fase.Codigo,
                            DuplaACodigo = a,
                            DuplaBCodigo = b,
                            Rodada = i + 1, // posição no chaveamento
                            Status = StatusPartida.Aguardando
                        });
                        criou = true;
                    }
                }

                if (criou)
                {
                    // Guarda os confrontos da 1ª fase: daqui para frente o chaveamento não muda
                    divisao.Eliminatorias[0].Chaveamento ??= SalvarChaveamento(primeiraFase);

                    await db.SaveChangesAsync();
                    return SituacaoDivisao.CriouJogos;
                }
            }
            else if (jogos.Any(p => p.Status != StatusPartida.Encerrada))
            {
                return SituacaoDivisao.EmAndamento;
            }

            // Fase terminada: vencedores (ou quem passou direto) seguem, na mesma ordem
            participantes = pares.Select((par, i) =>
                par[0] is null ? par[1] :
                par[1] is null ? par[0] :
                jogos.First(p => p.Rodada == i + 1).DuplaVencedoraCodigo).ToList();
        }

        return SituacaoDivisao.FinalAcabou;
    }

    // Cria o jogo do 3º lugar da divisão (perdedor da 1ª semifinal x perdedor da 2ª) quando as duas acabaram.
    // Só existe se a divisão tem a fase "Disputa de 3º lugar". Se uma semifinal teve
    // "passa direto", só há um perdedor: ele fica em 3º sem jogar. Devolve true se criou o jogo.
    private static async Task<bool> CriarDisputaTerceiroAsync(CampeonatoContext db, DivisaoMataMata divisao)
    {
        var eliminatorias = divisao.Eliminatorias;
        var faseTerceiro = divisao.Terceiro;
        if (eliminatorias.Count < 2 || faseTerceiro is null)
            return false;

        if (await db.Partidas.AnyAsync(p => p.FaseCodigo == faseTerceiro.Codigo))
            return false;

        var semifinal = eliminatorias[^2];
        var semis = await db.Partidas
            .Where(p => p.FaseCodigo == semifinal.Codigo)
            .OrderBy(p => p.Rodada)
            .ToListAsync();

        if (semis.Count != 2 || semis.Any(p => p.Status != StatusPartida.Encerrada || p.DuplaVencedoraCodigo is null))
            return false;

        db.Partidas.Add(new Partida
        {
            FaseCodigo = faseTerceiro.Codigo,
            DuplaACodigo = Perdedor(semis[0]),
            DuplaBCodigo = Perdedor(semis[1]),
            Rodada = 1,
            Status = StatusPartida.Aguardando
        });
        await db.SaveChangesAsync();
        return true;
    }

    private static int Perdedor(Partida p) =>
        p.DuplaVencedoraCodigo == p.DuplaACodigo ? p.DuplaBCodigo : p.DuplaACodigo;

    // Deixa a fase "Disputa de 3º lugar" de acordo com a premiação do campeonato
    // (usado quando o professor muda a premiação depois de montar as chaves).
    // - precisa e não tem: cria logo antes da final, com as regras da semifinal;
    //   se o campeonato já tinha acabado, ele volta para "Em andamento" para jogar o 3º lugar.
    // - tem e não precisa mais: apaga (só se o jogo do 3º lugar ainda não começou).
    //   Se já começou e o professor passou a premiar só 1 ou 2 lugares, o jogo fica guardado
    //   (só não aparece no pódio).
    // O campeonato vem rastreado e já com LugaresPremiados/DisputaTerceiro novos. Devolve erro ou null.
    public static async Task<string?> AjustarDisputaTerceiroAsync(CampeonatoContext db, Campeonato campeonato)
    {
        if (campeonato.Divisoes > 1)
            return await AjustarDisputaTerceiroDasDivisoesAsync(db, campeonato);

        var fases = await db.Fases
            .Where(f => f.CampeonatoCodigo == campeonato.Codigo)
            .OrderBy(f => f.Ordem)
            .ToListAsync();

        // Chaves ainda não montadas: a fase nasce junto com as outras, ao confirmar as chaves
        if (!fases.Any())
            return null;

        var eliminatorias = fases.Where(f => f.Tipo == TipoFase.Eliminatoria).ToList();
        var terceiro = fases.FirstOrDefault(f => f.Tipo == TipoFase.TerceiroLugar);
        var precisa = PremiacaoRegras.PrecisaDisputaTerceiro(campeonato.LugaresPremiados, campeonato.DisputaTerceiro, eliminatorias.Count);

        if (precisa && terceiro is null)
        {
            var semifinal = eliminatorias[^2];
            var final = eliminatorias[^1];

            // A ordem é única por campeonato: primeiro empurra a final, depois ocupa o lugar dela
            var ordemTerceiro = final.Ordem;
            final.Ordem = fases.Max(f => f.Ordem) + 1;
            await db.SaveChangesAsync();

            db.Fases.Add(new Fase
            {
                CampeonatoCodigo = campeonato.Codigo,
                Nome = PremiacaoRegras.NomeFaseTerceiro,
                Tipo = TipoFase.TerceiroLugar,
                PontosPorSet = semifinal.PontosPorSet,
                DiferencaMinima = semifinal.DiferencaMinima,
                MelhorDe = semifinal.MelhorDe,
                Ordem = ordemTerceiro
            });

            if (campeonato.Status == StatusCampeonato.Encerrado)
                campeonato.Status = StatusCampeonato.EmAndamento;

            await db.SaveChangesAsync();
        }
        else if (!precisa && terceiro is not null)
        {
            var comecou = await db.Partidas.AnyAsync(p => p.FaseCodigo == terceiro.Codigo && p.Status != StatusPartida.Aguardando);
            if (comecou)
            {
                return campeonato.LugaresPremiados < 3
                    ? null
                    : "O jogo pelo 3º lugar já começou: o 3º lugar sai dele.";
            }

            // Os jogos da fase saem junto (cascata no banco)
            db.Fases.Remove(terceiro);
            await db.SaveChangesAsync();
        }

        return null;
    }

    // Mesma coisa com divisões: cada divisão (sempre com 1º, 2º e 3º) ganha ou perde a sua disputa do 3º.
    // Depois acerta a ordem de todas as fases (finais por último, a do Ouro fechando o campeonato).
    private static async Task<string?> AjustarDisputaTerceiroDasDivisoesAsync(CampeonatoContext db, Campeonato campeonato)
    {
        var fases = await db.Fases
            .Where(f => f.CampeonatoCodigo == campeonato.Codigo)
            .OrderBy(f => f.Ordem)
            .ToListAsync();
        if (!fases.Any())
            return null;

        var mudou = false;
        foreach (var divisao in AgruparPorDivisao(fases))
        {
            var precisa = PremiacaoRegras.PrecisaDisputaTerceiro(3, campeonato.DisputaTerceiro, divisao.Eliminatorias.Count);

            if (precisa && divisao.Terceiro is null)
            {
                var semifinal = divisao.Eliminatorias[^2];
                var nova = new Fase
                {
                    CampeonatoCodigo = campeonato.Codigo,
                    Nome = PremiacaoRegras.NomeFase(PremiacaoRegras.NomeFaseTerceiro, divisao.Divisao, campeonato.Divisoes),
                    Tipo = TipoFase.TerceiroLugar,
                    Divisao = divisao.Divisao,
                    PontosPorSet = semifinal.PontosPorSet,
                    DiferencaMinima = semifinal.DiferencaMinima,
                    MelhorDe = semifinal.MelhorDe
                };
                db.Fases.Add(nova);
                fases.Add(nova);
                mudou = true;

                if (campeonato.Status == StatusCampeonato.Encerrado)
                    campeonato.Status = StatusCampeonato.EmAndamento;
            }
            else if (!precisa && divisao.Terceiro is { } terceiro)
            {
                var comecou = await db.Partidas.AnyAsync(p => p.FaseCodigo == terceiro.Codigo && p.Status != StatusPartida.Aguardando);
                if (comecou)
                    return "O jogo pelo 3º lugar já começou: o 3º lugar sai dele.";

                // Os jogos da fase saem junto (cascata no banco)
                db.Fases.Remove(terceiro);
                fases.Remove(terceiro);
                mudou = true;
            }
        }

        if (mudou)
            await ReordenarFasesAsync(db, fases);

        return null;
    }

    // Grava a ordem de jogo das fases (OrdemDasFases). A ordem é única por campeonato:
    // primeiro manda todas para números altos, depois coloca cada uma no lugar certo.
    private static async Task ReordenarFasesAsync(CampeonatoContext db, List<Fase> fases)
    {
        for (var i = 0; i < fases.Count; i++)
            fases[i].Ordem = 1000 + i;
        await db.SaveChangesAsync();

        var ordem = OrdemDasFases(fases, f => f.Tipo, f => f.Divisao);
        for (var i = 0; i < ordem.Count; i++)
            ordem[i].Ordem = i + 1;
        await db.SaveChangesAsync();
    }

    // Chave do mata-mata para mostrar (inclui quem passou direto).
    // Com divisões: o mata-mata do Ouro, depois o da Prata e o do Bronze (FaseMataMata.Divisao).
    public async Task<List<FaseMataMata>> ObterAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var todasAsFases = await db.Fases.AsNoTracking()
            .Where(f => f.CampeonatoCodigo == campeonatoCodigo && f.Tipo != TipoFase.Grupos)
            .OrderBy(f => f.Ordem)
            .ToListAsync();
        var divisoes = AgruparPorDivisao(todasAsFases);
        if (!divisoes.Any())
            return new List<FaseMataMata>();

        // O Select monta o nome dentro da consulta (os jogadores vêm junto do banco)
        var nomes = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonatoCodigo)
            .Select(d => new { d.Codigo, Nome = NomeCurto.Dupla(d.Jogador1.Nome, d.Jogador2.Nome) })
            .ToDictionaryAsync(d => d.Codigo, d => d.Nome);

        var faseCodigos = todasAsFases.Select(f => f.Codigo).ToList();
        var partidas = await db.Partidas.AsNoTracking()
            .Include(p => p.Sets)
            .Where(p => faseCodigos.Contains(p.FaseCodigo))
            .ToListAsync();

        // Quem passou direto só aparece depois que a fase de grupos acabou
        var faltamGrupos = await db.Partidas.AnyAsync(p =>
            p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.Grupos && p.Status != StatusPartida.Encerrada);

        var primeiras = faltamGrupos ? null : await PrimeirasFasesAsync(db, campeonatoCodigo, divisoes, partidas);

        var lista = new List<FaseMataMata>();
        for (var d = 0; d < divisoes.Count; d++)
        {
            var divisao = divisoes[d];
            var fases = divisao.Eliminatorias;
            var primeira = primeiras?[d];
            var daDivisao = new List<FaseMataMata>();

            for (var f = 0; f < fases.Count; f++)
            {
                var fase = fases[f];
                var confrontos = new List<ConfrontoMataMata>();
                var daFase = partidas.Where(p => p.FaseCodigo == fase.Codigo).ToDictionary(p => p.Rodada);

                if (f == 0 && primeira is not null)
                {
                    foreach (var (par, i) in primeira.Chunk(2).Select((p, i) => (p, i)))
                    {
                        if (daFase.TryGetValue(i + 1, out var p))
                            confrontos.Add(Confronto(p, fase, nomes));
                        else if (par[0] is not null || par[1] is not null)
                            confrontos.Add(new ConfrontoMataMata(par[0] is { } a ? nomes[a] : null, par[1] is { } b ? nomes[b] : null, null, null, null));
                    }
                }
                else
                {
                    confrontos.AddRange(daFase.OrderBy(x => x.Key).Select(x => Confronto(x.Value, fase, nomes)));
                }

                daDivisao.Add(new FaseMataMata(fase.Nome, fase.PontosPorSet, fase.MelhorDe, confrontos, divisao.Divisao));
            }

            // Disputa do 3º lugar: aparece logo antes da final
            var faseTerceiro = divisao.Terceiro;
            if (faseTerceiro is not null && fases.Count >= 2)
            {
                var jogosTerceiro = partidas.Where(p => p.FaseCodigo == faseTerceiro.Codigo).ToList();
                var semis = partidas.Where(p => p.FaseCodigo == fases[^2].Codigo).ToList();
                var semisAcabaram = semis.Any() && semis.All(p => p.Status == StatusPartida.Encerrada);

                // Semifinais acabaram e não houve jogo (uma delas teve "passa direto"): não mostra
                if (jogosTerceiro.Any() || !semisAcabaram)
                {
                    daDivisao.Insert(daDivisao.Count - 1, new FaseMataMata(faseTerceiro.Nome, faseTerceiro.PontosPorSet, faseTerceiro.MelhorDe,
                        jogosTerceiro.Select(p => Confronto(p, faseTerceiro, nomes)).ToList(), divisao.Divisao));
                }
            }

            lista.AddRange(daDivisao);
        }

        return lista;
    }

    // Pódio do campeonato encerrado (lista vazia enquanto não acabou).
    // Chamado a cada atualização do telão e do placar no celular: sem campeonato encerrado
    // custa só uma consulta.
    public async Task<List<LugarPodio>> ObterPodioAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos.AsNoTracking().FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null || campeonato.Status != StatusCampeonato.Encerrado)
            return new List<LugarPodio>();

        return await CalcularPodioAsync(db, campeonato);
    }

    // 1º: vencedor da final | 2º: perdedor da final
    // 3º: vencedor da disputa do 3º lugar; sem disputa, os perdedores da semifinal (dois 3º lugares);
    //     com mata-mata só na final, o melhor colocado da fase de grupos fora da final.
    // Sem mata-mata: a ordem da classificação.
    private static async Task<List<LugarPodio>> CalcularPodioAsync(CampeonatoContext db, Campeonato campeonato)
    {
        if (campeonato.Divisoes > 1)
            return await CalcularPodiosDasDivisoesAsync(db, campeonato);

        var lugares = Math.Clamp(campeonato.LugaresPremiados, 1, 3);

        var nomes = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonato.Codigo)
            .Select(d => new { d.Codigo, Nome = NomeCurto.Dupla(d.Jogador1.Nome, d.Jogador2.Nome) })
            .ToDictionaryAsync(d => d.Codigo, d => d.Nome);

        var fases = await db.Fases.AsNoTracking()
            .Where(f => f.CampeonatoCodigo == campeonato.Codigo && f.Tipo != TipoFase.Grupos)
            .OrderBy(f => f.Ordem)
            .ToListAsync();
        var eliminatorias = fases.Where(f => f.Tipo == TipoFase.Eliminatoria).ToList();

        var faseCodigos = fases.Select(f => f.Codigo).ToList();
        var encerradas = await db.Partidas.AsNoTracking()
            .Where(p => faseCodigos.Contains(p.FaseCodigo) && p.Status == StatusPartida.Encerrada && p.DuplaVencedoraCodigo != null)
            .ToListAsync();

        var podio = new List<(int Posicao, int Dupla)>();
        var final = eliminatorias.Any() ? encerradas.FirstOrDefault(p => p.FaseCodigo == eliminatorias[^1].Codigo) : null;

        if (final is not null)
        {
            podio.Add((1, final.DuplaVencedoraCodigo!.Value));
            podio.Add((2, Perdedor(final)));

            if (lugares >= 3)
            {
                var faseTerceiro = fases.FirstOrDefault(f => f.Tipo == TipoFase.TerceiroLugar);
                var disputa = faseTerceiro is null ? null : encerradas.FirstOrDefault(p => p.FaseCodigo == faseTerceiro.Codigo);

                if (disputa is not null)
                {
                    podio.Add((3, disputa.DuplaVencedoraCodigo!.Value));
                }
                else if (eliminatorias.Count >= 2)
                {
                    podio.AddRange(encerradas
                        .Where(p => p.FaseCodigo == eliminatorias[^2].Codigo)
                        .OrderBy(p => p.Rodada)
                        .Select(p => (3, Perdedor(p))));
                }
                else
                {
                    var ranking = RankingGeral(await ClassificacaoService.CalcularAsync(db, campeonato.Codigo));
                    var terceiro = ranking.FirstOrDefault(d => d != final.DuplaACodigo && d != final.DuplaBCodigo);
                    if (terceiro != 0)
                        podio.Add((3, terceiro));
                }
            }
        }
        else
        {
            var ranking = RankingGeral(await ClassificacaoService.CalcularAsync(db, campeonato.Codigo));
            podio.AddRange(ranking.Take(lugares).Select((dupla, i) => (i + 1, dupla)));
        }

        return podio
            .Where(x => x.Posicao <= lugares && nomes.ContainsKey(x.Dupla))
            .Select(x => new LugarPodio(x.Posicao, nomes[x.Dupla]))
            .ToList();
    }

    // Com divisões: um pódio por divisão (Ouro, Prata, Bronze), cada um com 1º, 2º e 3º.
    // 1º e 2º da final; 3º do jogo pelo 3º lugar ou os dois perdedores da semifinal.
    private static async Task<List<LugarPodio>> CalcularPodiosDasDivisoesAsync(CampeonatoContext db, Campeonato campeonato)
    {
        var nomes = await db.Duplas.AsNoTracking()
            .Where(d => d.CampeonatoCodigo == campeonato.Codigo)
            .Select(d => new { d.Codigo, Nome = NomeCurto.Dupla(d.Jogador1.Nome, d.Jogador2.Nome) })
            .ToDictionaryAsync(d => d.Codigo, d => d.Nome);

        var fases = await db.Fases.AsNoTracking()
            .Where(f => f.CampeonatoCodigo == campeonato.Codigo && f.Tipo != TipoFase.Grupos)
            .OrderBy(f => f.Ordem)
            .ToListAsync();

        var faseCodigos = fases.Select(f => f.Codigo).ToList();
        var encerradas = await db.Partidas.AsNoTracking()
            .Where(p => faseCodigos.Contains(p.FaseCodigo) && p.Status == StatusPartida.Encerrada && p.DuplaVencedoraCodigo != null)
            .ToListAsync();

        var lugares = new List<LugarPodio>();
        foreach (var divisao in AgruparPorDivisao(fases))
        {
            var final = encerradas.FirstOrDefault(p => p.FaseCodigo == divisao.Eliminatorias[^1].Codigo);
            if (final is null)
                continue;

            var podio = new List<(int Posicao, int Dupla)>
            {
                (1, final.DuplaVencedoraCodigo!.Value),
                (2, Perdedor(final))
            };

            var disputa = divisao.Terceiro is { } terceiro
                ? encerradas.FirstOrDefault(p => p.FaseCodigo == terceiro.Codigo)
                : null;
            if (disputa is not null)
            {
                podio.Add((3, disputa.DuplaVencedoraCodigo!.Value));
            }
            else if (divisao.Eliminatorias.Count >= 2)
            {
                podio.AddRange(encerradas
                    .Where(p => p.FaseCodigo == divisao.Eliminatorias[^2].Codigo)
                    .OrderBy(p => p.Rodada)
                    .Select(p => (3, Perdedor(p))));
            }

            lugares.AddRange(podio
                .Where(x => nomes.ContainsKey(x.Dupla))
                .Select(x => new LugarPodio(x.Posicao, nomes[x.Dupla], divisao.Divisao)));
        }

        return lugares;
    }

    // Todas as duplas em ordem de colocação: os 1ºs das chaves (pela campanha), depois os 2ºs...
    public static List<int> RankingGeral(List<ClassificacaoChave> classificacao)
    {
        var lista = new List<int>();
        var maiorChave = classificacao.Count == 0 ? 0 : classificacao.Max(c => c.Linhas.Count);

        for (var pos = 0; pos < maiorChave; pos++)
        {
            var daPosicao = classificacao
                .Select((c, i) => (Chave: i, Linhas: c.Linhas))
                .Where(c => c.Linhas.Count > pos)
                .Select(c => (c.Chave, Linha: c.Linhas[pos]));

            lista.AddRange(PorCampanha(daPosicao).Select(x => x.Linha.DuplaCodigo));
        }

        return lista;
    }

    // Nome do campeão (vencedor da final, ou 1º da chave quando não há mata-mata)
    public async Task<string?> ObterCampeaoAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var campeonato = await db.Campeonatos.AsNoTracking().FirstOrDefaultAsync(c => c.Codigo == campeonatoCodigo);
        if (campeonato is null || campeonato.Status != StatusCampeonato.Encerrado)
            return null;

        var final = await db.Partidas.AsNoTracking()
            .Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.Eliminatoria && p.DuplaVencedoraCodigo != null)
            .OrderByDescending(p => p.Fase.Ordem)
            .Select(p => NomeCurto.Dupla(p.DuplaVencedora!.Jogador1.Nome, p.DuplaVencedora.Jogador2.Nome))
            .FirstOrDefaultAsync();
        if (final is not null)
            return final;

        var classificacao = await ClassificacaoService.CalcularAsync(db, campeonatoCodigo);
        return classificacao.FirstOrDefault()?.Linhas.FirstOrDefault()?.Nome;
    }

    private static ConfrontoMataMata Confronto(Partida p, Fase fase, Dictionary<int, string> nomes)
    {
        string? placar = null;
        bool? venceuA = null;

        if (p.Status == StatusPartida.Encerrada)
        {
            var sets = p.Sets.OrderBy(s => s.Numero).ToList();
            var (sa, sb) = PlacarRegras.SetsVencidos(sets, fase);
            placar = sets.Count == 1
                ? $"{sets[0].PontosDuplaA} x {sets[0].PontosDuplaB}"
                : $"{sa} x {sb} ({string.Join(", ", sets.Select(s => $"{s.PontosDuplaA}-{s.PontosDuplaB}"))})";
            venceuA = p.DuplaVencedoraCodigo == p.DuplaACodigo;
        }
        else if (p.Status == StatusPartida.EmAndamento)
        {
            placar = "em jogo";
        }

        return new ConfrontoMataMata(nomes[p.DuplaACodigo], nomes[p.DuplaBCodigo], placar, venceuA, p.Status);
    }
}
