using System.Collections.Concurrent;
using System.Security.Cryptography;
using Campeonatos.web.Data;
using Campeonatos.web.Models;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Situação de um jogo, pronta para mostrar (árbitro e painel do professor)
public class JogoAoVivo
{
    public Partida Partida { get; set; } = null!;
    public Fase Fase { get; set; } = null!;
    public string? NomeChave { get; set; }
    public string NomeA { get; set; } = string.Empty;
    public string NomeB { get; set; } = string.Empty;

    public List<SetPartida> Sets { get; set; } = new();
    public SetPartida? SetAtual { get; set; }

    public int SetsA { get; set; }
    public int SetsB { get; set; }
    public int PontosDoSet { get; set; }

    // 'A' ou 'B' quando o set atual já pode ser encerrado
    public char? VencedorSetAtual { get; set; }

    public bool Comecou => Partida.Status != StatusPartida.Aguardando;

    // "Chave A · Rodada 2" na fase de grupos; "Semifinal" no mata-mata
    public string Descricao => NomeChave is not null ? $"{NomeChave} · Rodada {Partida.Rodada}" : Fase.Nome;

    // Versão curta para listas: "Chave A · R2" ou "Semifinal"
    public string DescricaoCurta => NomeChave is not null ? $"{NomeChave} · R{Partida.Rodada}" : Fase.Nome;
}

public class QuadraPainel
{
    public Quadra Quadra { get; set; } = null!;
    public JogoAoVivo? Jogo { get; set; }
}

// Um jogo da lista de "próximos jogos" do telão
public record ProximoJogo(string? NomeQuadra, JogoAoVivo Jogo);

// Pergunta do começo de cada fase do mata-mata: continuar com quantas quadras?
public record PerguntaQuadras(int FaseCodigo, string NomeFase, int QuadrasAtivas);

public class JogoService
{
    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public JogoService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // Uma operação de quadras por vez em cada campeonato (o sistema roda num processo só).
    // Sem isto, dois juízes terminando jogos no mesmo instante podiam colocar dois jogos na
    // mesma quadra, ou um jogo ir para uma quadra que estava sendo desligada (e sumir da fila).
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> TravasQuadras = new();

    private static async Task<T> ComTravaDeQuadrasAsync<T>(int campeonatoCodigo, Func<Task<T>> acao)
    {
        var trava = TravasQuadras.GetOrAdd(campeonatoCodigo, _ => new SemaphoreSlim(1, 1));
        await trava.WaitAsync();
        try
        {
            return await acao();
        }
        finally
        {
            trava.Release();
        }
    }

    // =================== Quadras (professor) ===================

    public async Task<List<QuadraPainel>> ListarQuadrasAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var quadras = await db.Quadras.AsNoTracking()
            .Where(q => q.CampeonatoCodigo == campeonatoCodigo && q.Ativa)
            .OrderBy(q => q.Codigo)
            .ToListAsync();

        var lista = new List<QuadraPainel>();
        foreach (var q in quadras)
            lista.Add(new QuadraPainel { Quadra = q, Jogo = await MontarJogoDaQuadraAsync(db, q.Codigo) });
        return lista;
    }

    // Quantas quadras estão sendo usadas. Diminuir não apaga quadra: as que sobram ficam inativas
    // (o histórico de jogos delas continua). Aumentar reativa as inativas antes de criar novas.
    public async Task<string?> DefinirQuantidadeAsync(int campeonatoCodigo, int quantidade)
    {
        if (quantidade is < 1 or > 20)
            return "Escolha entre 1 e 20 quadras.";

        await using var db = await _dbFactory.CreateDbContextAsync();
        return await ComTravaDeQuadrasAsync(campeonatoCodigo, async () =>
        {
            var erro = await DefinirQuantidadeAsync(db, campeonatoCodigo, quantidade);
            if (erro is not null)
                return erro;

            await PreencherSemTravaAsync(db, campeonatoCodigo);
            return (string?)null;
        });
    }

    private static async Task<string?> DefinirQuantidadeAsync(CampeonatoContext db, int campeonatoCodigo, int quantidade)
    {
        var quadras = await db.Quadras
            .Where(q => q.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(q => q.Codigo)
            .ToListAsync();

        var ativas = quadras.Where(q => q.Ativa).ToList();

        if (quantidade < ativas.Count)
        {
            // Desliga as últimas. Jogo em andamento numa delas impede (precisa terminar antes).
            var desligar = ativas.Skip(quantidade).ToList();
            var codigos = desligar.Select(q => q.Codigo).ToList();

            var emAndamento = await db.Partidas
                .Where(p => p.QuadraCodigo != null && codigos.Contains(p.QuadraCodigo.Value) && p.Status == StatusPartida.EmAndamento)
                .Select(p => p.Quadra!.Nome)
                .FirstOrDefaultAsync();
            if (emAndamento is not null)
                return $"A {emAndamento} está com jogo em andamento. Espere terminar para diminuir as quadras.";

            // Jogo que estava esperando numa quadra desligada volta para a fila
            var esperando = await db.Partidas
                .Where(p => p.QuadraCodigo != null && codigos.Contains(p.QuadraCodigo.Value) && p.Status == StatusPartida.Aguardando)
                .ToListAsync();
            foreach (var partida in esperando)
                partida.QuadraCodigo = null;

            foreach (var quadra in desligar)
                quadra.Ativa = false;
        }
        else if (quantidade > ativas.Count)
        {
            var faltam = quantidade - ativas.Count;

            // Primeiro religa as que estavam desligadas
            foreach (var quadra in quadras.Where(q => !q.Ativa).Take(faltam).ToList())
            {
                quadra.Ativa = true;
                faltam--;
            }

            for (var i = 0; i < faltam; i++)
            {
                db.Quadras.Add(new Quadra
                {
                    CampeonatoCodigo = campeonatoCodigo,
                    Nome = $"Quadra {quadras.Count + i + 1}",
                    Ativa = true
                });
            }
        }

        await db.SaveChangesAsync();
        return null;
    }

    // =================== Quadras no mata-mata ===================

    // Começou uma fase do mata-mata e ainda há mais de uma quadra: pergunta quantas usar.
    // Depois que alguém escolher 1 quadra, não pergunta mais.
    public async Task<PerguntaQuadras?> ObterPerguntaQuadrasAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var ativas = await db.Quadras.CountAsync(q => q.CampeonatoCodigo == campeonatoCodigo && q.Ativa);
        if (ativas <= 1)
            return null;

        // Fase do mata-mata que está acontecendo: tem jogos e ainda falta algum terminar
        var fase = await db.Fases.AsNoTracking()
            .Where(f => f.CampeonatoCodigo == campeonatoCodigo && f.Tipo == TipoFase.Eliminatoria
                        && f.Partidas.Any() && f.Partidas.Any(p => p.Status != StatusPartida.Encerrada))
            .OrderBy(f => f.Ordem)
            .FirstOrDefaultAsync();

        if (fase is null || fase.QuadrasDefinidas)
            return null;

        // Com divisões, a mesma rodada de todas (semis do Ouro, da Prata...) é uma pergunta só: "Semifinal"
        // A disputa do 3º lugar acontece junto com a final: uma pergunta só para as duas
        var nome = PremiacaoRegras.NomeBase(fase.Nome);
        var terceiroAcontecendo = await db.Partidas.AnyAsync(p =>
            p.Fase.CampeonatoCodigo == campeonatoCodigo && p.Fase.Tipo == TipoFase.TerceiroLugar && p.Status != StatusPartida.Encerrada);
        if (terceiroAcontecendo)
            nome = $"{nome} e 3º lugar";

        return new PerguntaQuadras(fase.Codigo, nome, ativas);
    }

    // Resposta do professor ou do juiz
    public async Task<string?> ResponderQuadrasAsync(int campeonatoCodigo, int faseCodigo, int quantidade)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var fase = await db.Fases.FirstOrDefaultAsync(f => f.Codigo == faseCodigo && f.CampeonatoCodigo == campeonatoCodigo);
        if (fase is null)
            return "Fase não encontrada.";

        return await ComTravaDeQuadrasAsync(campeonatoCodigo, async () =>
        {
            var ativas = await db.Quadras.CountAsync(q => q.CampeonatoCodigo == campeonatoCodigo && q.Ativa);
            if (quantidade < 1 || quantidade > ativas)
                return "Escolha uma quantidade válida.";

            var erro = await DefinirQuantidadeAsync(db, campeonatoCodigo, quantidade);
            if (erro is not null)
                return erro;

            fase.QuadrasDefinidas = true;

            // Com divisões: a mesma rodada das outras divisões já fica respondida junto
            var nomeBase = PremiacaoRegras.NomeBase(fase.Nome);
            var mesmaRodada = await db.Fases
                .Where(f => f.CampeonatoCodigo == campeonatoCodigo && f.Tipo == TipoFase.Eliminatoria
                            && f.Codigo != fase.Codigo && !f.QuadrasDefinidas)
                .ToListAsync();
            foreach (var outra in mesmaRodada.Where(f => PremiacaoRegras.NomeBase(f.Nome) == nomeBase))
                outra.QuadrasDefinidas = true;

            await db.SaveChangesAsync();
            await PreencherSemTravaAsync(db, campeonatoCodigo);
            return (string?)null;
        });
    }

    // Jogos que ainda não foram para nenhuma quadra, na ordem da fila.
    // maximo: monta só os primeiros (cada jogo montado são consultas no banco)
    public async Task<List<JogoAoVivo>> ListarFilaAsync(int campeonatoCodigo, int? maximo = null)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var codigos = await CodigosDaFilaAsync(db, campeonatoCodigo);
        if (maximo is { } quantos)
            codigos = codigos.Take(quantos).ToList();

        var fila = new List<JogoAoVivo>();
        foreach (var c in codigos)
            fila.Add((await MontarJogoAsync(db, c))!);
        return fila;
    }

    // Quantos jogos do começo da fila o juiz pode escolher.
    // Fica pequeno de propósito: o juiz adianta um jogo próximo, mas não pula para jogos distantes.
    public const int JanelaEscolhaJuiz = 3;

    // Jogos que o juiz pode colocar na quadra dele: os primeiros da fila,
    // menos os que têm dupla jogando (ou esperando) em outra quadra
    public async Task<List<JogoAoVivo>> ListarOpcoesDoJuizAsync(int campeonatoCodigo, int quadraCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        var atual = await db.Partidas
            .Where(p => p.QuadraCodigo == quadraCodigo && p.Status == StatusPartida.Aguardando)
            .Select(p => (int?)p.Codigo)
            .FirstOrDefaultAsync();

        var ocupadas = await DuplasOcupadasAsync(db, campeonatoCodigo, ignorarPartida: atual);
        var proximos = (await CodigosDaFilaAsync(db, campeonatoCodigo)).Take(JanelaEscolhaJuiz).ToList();

        var opcoes = new List<JogoAoVivo>();
        foreach (var codigo in proximos)
        {
            var jogo = (await MontarJogoAsync(db, codigo))!;
            if (!ocupadas.Contains(jogo.Partida.DuplaACodigo) && !ocupadas.Contains(jogo.Partida.DuplaBCodigo))
                opcoes.Add(jogo);
        }
        return opcoes;
    }

    // Troca o jogo de uma quadra (só se o jogo atual ainda não começou).
    // pertoDoInicio: usado pelo juiz, só aceita um dos primeiros jogos da fila.
    public Task<string?> TrocarJogoAsync(int campeonatoCodigo, int quadraCodigo, int novaPartidaCodigo, bool pertoDoInicio = false) =>
        ComTravaDeQuadrasAsync(campeonatoCodigo, () => TrocarJogoSemTravaAsync(campeonatoCodigo, quadraCodigo, novaPartidaCodigo, pertoDoInicio));

    private async Task<string?> TrocarJogoSemTravaAsync(int campeonatoCodigo, int quadraCodigo, int novaPartidaCodigo, bool pertoDoInicio)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();

        if (pertoDoInicio)
        {
            var proximos = (await CodigosDaFilaAsync(db, campeonatoCodigo)).Take(JanelaEscolhaJuiz);
            if (!proximos.Contains(novaPartidaCodigo))
                return "Esse jogo está longe na fila. Escolha um dos próximos.";
        }

        var atual = await db.Partidas.FirstOrDefaultAsync(p =>
            p.QuadraCodigo == quadraCodigo && p.Fase.CampeonatoCodigo == campeonatoCodigo &&
            (p.Status == StatusPartida.Aguardando || p.Status == StatusPartida.EmAndamento));

        if (atual is not null && atual.Status == StatusPartida.EmAndamento)
            return "O jogo desta quadra já começou. Não dá para trocar.";

        var nova = await db.Partidas.FirstOrDefaultAsync(p =>
            p.Codigo == novaPartidaCodigo && p.Fase.CampeonatoCodigo == campeonatoCodigo &&
            p.Status == StatusPartida.Aguardando && p.QuadraCodigo == null);
        if (nova is null)
            return "Esse jogo não está mais na fila.";

        // A dupla não pode estar em outra quadra ao mesmo tempo
        var ocupadas = await DuplasOcupadasAsync(db, campeonatoCodigo, ignorarPartida: atual?.Codigo);
        if (ocupadas.Contains(nova.DuplaACodigo) || ocupadas.Contains(nova.DuplaBCodigo))
            return "Uma das duplas desse jogo está em outra quadra agora.";

        if (atual is not null)
            atual.QuadraCodigo = null; // volta para a fila

        nova.QuadraCodigo = quadraCodigo;
        await db.SaveChangesAsync();
        return null;
    }

    // =================== Árbitro ===================

    public async Task<Quadra?> ObterQuadraAsync(int campeonatoCodigo, int quadraCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Quadras.AsNoTracking()
            .FirstOrDefaultAsync(q => q.Codigo == quadraCodigo && q.CampeonatoCodigo == campeonatoCodigo && q.Ativa);
    }

    public async Task<JogoAoVivo?> ObterJogoDaQuadraAsync(int quadraCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await MontarJogoDaQuadraAsync(db, quadraCodigo);
    }

    public async Task IniciarAsync(int quadraCodigo, int partidaCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var partida = await db.Partidas.FirstOrDefaultAsync(p =>
            p.Codigo == partidaCodigo && p.QuadraCodigo == quadraCodigo && p.Status == StatusPartida.Aguardando);
        if (partida is null)
            return;

        partida.Status = StatusPartida.EmAndamento;
        db.SetsPartida.Add(new SetPartida { PartidaCodigo = partida.Codigo, Numero = 1 });
        await db.SaveChangesAsync();
    }

    // Soma (+1) ou tira (-1) um ponto. "esperado" é o placar que o árbitro estava vendo:
    // se não bater (toque repetido, sinal ruim), o ponto não é contado de novo.
    public async Task MarcarPontoAsync(int quadraCodigo, int partidaCodigo, int numeroSet, int esperadoA, int esperadoB, char lado, int delta)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var set = await SetAtualParaMudarAsync(db, quadraCodigo, partidaCodigo, numeroSet, esperadoA, esperadoB);
        if (set is null)
            return;

        if (lado == 'A')
            set.PontosDuplaA = Math.Max(0, set.PontosDuplaA + delta);
        else
            set.PontosDuplaB = Math.Max(0, set.PontosDuplaB + delta);

        await db.SaveChangesAsync();
    }

    // Encerra o set. Se alguém fechou o jogo, encerra o jogo e chama o próximo para a quadra.
    // Devolve a mensagem para mostrar ao árbitro.
    public async Task<string?> EncerrarSetAsync(int quadraCodigo, int partidaCodigo, int numeroSet, int esperadoA, int esperadoB)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var set = await SetAtualParaMudarAsync(db, quadraCodigo, partidaCodigo, numeroSet, esperadoA, esperadoB);
        if (set is null)
            return null;

        var partida = await db.Partidas.Include(p => p.Fase).FirstAsync(p => p.Codigo == partidaCodigo);
        var fase = partida.Fase;

        var vencedorSet = PlacarRegras.VencedorDoSet(set.PontosDuplaA, set.PontosDuplaB,
            PlacarRegras.PontosDoSet(fase, set.Numero), fase.DiferencaMinima);
        if (vencedorSet is null)
            return "O set ainda não acabou.";

        var sets = await db.SetsPartida.Where(s => s.PartidaCodigo == partidaCodigo).ToListAsync();
        var (setsA, setsB) = PlacarRegras.SetsVencidos(sets, fase);
        var precisa = PlacarRegras.SetsParaVencer(fase.MelhorDe);

        if (setsA >= precisa || setsB >= precisa)
        {
            partida.Status = StatusPartida.Encerrada;
            partida.DuplaVencedoraCodigo = setsA > setsB ? partida.DuplaACodigo : partida.DuplaBCodigo;
            await db.SaveChangesAsync();

            // Fim da fase? Monta a próxima do mata-mata (ou encerra o campeonato)
            await MataMataService.AvancarAsync(db, fase.CampeonatoCodigo);
            await PreencherQuadrasAsync(db, fase.CampeonatoCodigo);
            return "fim";
        }

        db.SetsPartida.Add(new SetPartida { PartidaCodigo = partidaCodigo, Numero = set.Numero + 1 });
        await db.SaveChangesAsync();
        return null;
    }

    // =================== Telão ===================

    public async Task<List<Quadra>> ListarQuadrasDoCampeonatoAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        return await db.Quadras.AsNoTracking()
            .Where(q => q.CampeonatoCodigo == campeonatoCodigo)
            .OrderBy(q => q.Codigo)
            .ToListAsync();
    }

    // Último jogo encerrado nesta quadra (pelo set mais recente registrado)
    public async Task<JogoAoVivo?> ObterUltimoResultadoAsync(int quadraCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        var codigo = await db.Partidas
            .Where(p => p.QuadraCodigo == quadraCodigo && p.Status == StatusPartida.Encerrada)
            .OrderByDescending(p => p.Sets.Max(s => (int?)s.Codigo))
            .Select(p => (int?)p.Codigo)
            .FirstOrDefaultAsync();

        return codigo is null ? null : await MontarJogoAsync(db, codigo.Value);
    }

    // Jogos já chamados para uma quadra (ainda não começaram) + jogos da fila, nessa ordem
    public async Task<List<ProximoJogo>> ListarProximosAsync(int campeonatoCodigo)
    {
        var quadras = await ListarQuadrasAsync(campeonatoCodigo);
        var chamados = quadras
            .Where(q => q.Jogo is { Comecou: false })
            .Select(q => new ProximoJogo(q.Quadra.Nome, q.Jogo!));

        var fila = (await ListarFilaAsync(campeonatoCodigo)).Select(j => new ProximoJogo(null, j));

        return chamados.Concat(fila).ToList();
    }

    // =================== Fila automática ===================

    // Coloca um jogo em cada quadra livre, pela ordem das rodadas,
    // sem colocar a mesma dupla em duas quadras ao mesmo tempo.
    public async Task PreencherQuadrasAsync(int campeonatoCodigo)
    {
        await using var db = await _dbFactory.CreateDbContextAsync();
        await PreencherQuadrasAsync(db, campeonatoCodigo);
    }

    public static Task PreencherQuadrasAsync(CampeonatoContext db, int campeonatoCodigo) =>
        ComTravaDeQuadrasAsync(campeonatoCodigo, async () =>
        {
            await PreencherSemTravaAsync(db, campeonatoCodigo);
            return true;
        });

    // Só chamar com a trava de quadras do campeonato
    private static async Task PreencherSemTravaAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var quadras = await db.Quadras
            .Where(q => q.CampeonatoCodigo == campeonatoCodigo && q.Ativa)
            .OrderBy(q => q.Codigo)
            .Select(q => q.Codigo)
            .ToListAsync();

        // Sem rastreio: quem chamou pode ter jogos antigos na memória (ex.: carregados antes de
        // esperar a trava) e aqui precisa do que está no banco agora
        var ativas = await db.Partidas
            .AsNoTracking()
            .Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo && p.QuadraCodigo != null &&
                        (p.Status == StatusPartida.Aguardando || p.Status == StatusPartida.EmAndamento))
            .ToListAsync();

        var quadrasLivres = quadras.Where(q => ativas.All(p => p.QuadraCodigo != q)).ToList();
        if (!quadrasLivres.Any())
            return;

        var ocupadas = ativas.SelectMany(p => new[] { p.DuplaACodigo, p.DuplaBCodigo }).ToHashSet();

        var codigos = await CodigosDaFilaAsync(db, campeonatoCodigo);
        var porCodigo = await db.Partidas.Where(p => codigos.Contains(p.Codigo)).ToDictionaryAsync(p => p.Codigo);
        var fila = codigos.Select(c => porCodigo[c]).ToList();

        foreach (var quadra in quadrasLivres)
        {
            var proximo = fila.FirstOrDefault(p => !ocupadas.Contains(p.DuplaACodigo) && !ocupadas.Contains(p.DuplaBCodigo));
            if (proximo is null)
                break;

            proximo.QuadraCodigo = quadra;
            ocupadas.Add(proximo.DuplaACodigo);
            ocupadas.Add(proximo.DuplaBCodigo);
            fila.Remove(proximo);
        }

        await db.SaveChangesAsync();
    }

    // Ordem da fila: fase por fase e, dentro da fase, INTERCALANDO as chaves:
    // A, B, A, B... (com 3 chaves: A, B, C, A, B, C...). Cada chave mantém a ordem de rodadas do rodízio.
    //
    // O lugar de cada jogo é FIXO, calculado com TODOS os jogos da chave (inclusive os já jogados).
    // Antes era calculado só com os que faltavam: a chave A sempre empatava em 1º e ganhava,
    // e as quadras ficavam jogando A, A, B, A, A, B... (a chave B ficava para trás).
    //
    // Lugar = (posição na chave + 0,5) / jogos da chave: chaves do mesmo tamanho ficam exatamente
    // A, B, A, B; se uma chave tem mais jogos, ela ganha um jogo a mais de vez em quando e todas
    // terminam juntas (sem sobrar uma sequência só da chave maior com quadra parada no fim).
    private static async Task<List<int>> CodigosDaFilaAsync(CampeonatoContext db, int campeonatoCodigo)
    {
        var todos = await db.Partidas
            .Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo)
            .Select(p => new { p.Codigo, FaseOrdem = p.Fase.Ordem, p.Rodada, p.ChaveCodigo, p.Status, p.QuadraCodigo })
            .ToListAsync();

        return todos
            .GroupBy(p => new { p.FaseOrdem, p.ChaveCodigo })
            .SelectMany(chave =>
            {
                var daChave = chave.OrderBy(p => p.Rodada).ThenBy(p => p.Codigo).ToList();
                return daChave.Select((p, posicao) => new { p, Lugar = (posicao + 0.5) / daChave.Count });
            })
            .Where(x => x.p.Status == StatusPartida.Aguardando && x.p.QuadraCodigo == null)
            .OrderBy(x => x.p.FaseOrdem)
            .ThenBy(x => x.Lugar)
            .ThenBy(x => x.p.ChaveCodigo ?? 0)
            .ThenBy(x => x.p.Codigo)
            .Select(x => x.p.Codigo)
            .ToList();
    }

    private static async Task<HashSet<int>> DuplasOcupadasAsync(CampeonatoContext db, int campeonatoCodigo, int? ignorarPartida)
    {
        var ativas = await db.Partidas
            .Where(p => p.Fase.CampeonatoCodigo == campeonatoCodigo && p.QuadraCodigo != null &&
                        (p.Status == StatusPartida.Aguardando || p.Status == StatusPartida.EmAndamento) &&
                        p.Codigo != ignorarPartida)
            .Select(p => new { p.DuplaACodigo, p.DuplaBCodigo })
            .ToListAsync();
        return ativas.SelectMany(p => new[] { p.DuplaACodigo, p.DuplaBCodigo }).ToHashSet();
    }

    // =================== Auxiliares ===================

    private static async Task<SetPartida?> SetAtualParaMudarAsync(CampeonatoContext db, int quadraCodigo, int partidaCodigo, int numeroSet, int esperadoA, int esperadoB)
    {
        var emAndamento = await db.Partidas.AnyAsync(p =>
            p.Codigo == partidaCodigo && p.QuadraCodigo == quadraCodigo && p.Status == StatusPartida.EmAndamento);
        if (!emAndamento)
            return null;

        var set = await db.SetsPartida
            .Where(s => s.PartidaCodigo == partidaCodigo)
            .OrderByDescending(s => s.Numero)
            .FirstOrDefaultAsync();

        if (set is null || set.Numero != numeroSet || set.PontosDuplaA != esperadoA || set.PontosDuplaB != esperadoB)
            return null;

        return set;
    }

    private static async Task<JogoAoVivo?> MontarJogoDaQuadraAsync(CampeonatoContext db, int quadraCodigo)
    {
        // Prioridade: jogo em andamento; senão, o próximo que já foi chamado para a quadra
        var codigo = await db.Partidas
            .Where(p => p.QuadraCodigo == quadraCodigo &&
                        (p.Status == StatusPartida.EmAndamento || p.Status == StatusPartida.Aguardando))
            .OrderByDescending(p => p.Status)
            .Select(p => (int?)p.Codigo)
            .FirstOrDefaultAsync();

        return codigo is null ? null : await MontarJogoAsync(db, codigo.Value);
    }

    private static async Task<JogoAoVivo?> MontarJogoAsync(CampeonatoContext db, int partidaCodigo)
    {
        var dados = await db.Partidas.AsNoTracking()
            .Where(p => p.Codigo == partidaCodigo)
            .Select(p => new
            {
                Partida = p,
                p.Fase,
                Chave = p.Chave != null ? p.Chave.Nome : null,
                A = NomeCurto.Dupla(p.DuplaA.Jogador1.Nome, p.DuplaA.Jogador2.Nome),
                B = NomeCurto.Dupla(p.DuplaB.Jogador1.Nome, p.DuplaB.Jogador2.Nome)
            })
            .FirstOrDefaultAsync();

        if (dados is null)
            return null;

        var sets = await db.SetsPartida.AsNoTracking()
            .Where(s => s.PartidaCodigo == partidaCodigo)
            .OrderBy(s => s.Numero)
            .ToListAsync();

        var jogo = new JogoAoVivo
        {
            Partida = dados.Partida,
            Fase = dados.Fase,
            NomeChave = dados.Chave,
            NomeA = dados.A,
            NomeB = dados.B,
            Sets = sets
        };

        if (sets.Any())
        {
            var encerrado = dados.Partida.Status == StatusPartida.Encerrada;
            jogo.SetAtual = encerrado ? null : sets.Last();

            var setsFechados = encerrado ? sets : sets.Take(sets.Count - 1);
            (jogo.SetsA, jogo.SetsB) = PlacarRegras.SetsVencidos(setsFechados, dados.Fase);

            if (jogo.SetAtual is not null)
            {
                jogo.PontosDoSet = PlacarRegras.PontosDoSet(dados.Fase, jogo.SetAtual.Numero);
                jogo.VencedorSetAtual = PlacarRegras.VencedorDoSet(
                    jogo.SetAtual.PontosDuplaA, jogo.SetAtual.PontosDuplaB, jogo.PontosDoSet, dados.Fase.DiferencaMinima);
            }
        }
        else
        {
            jogo.PontosDoSet = PlacarRegras.PontosDoSet(dados.Fase, 1);
        }

        return jogo;
    }
}
