using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using Campeonatos.web.Data;
using Campeonatos.web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Campeonatos.TesteCarga;

internal static class Programa
{
    private record Resumo(
        int Alvo, double Ativos, double Teloes, long Tentativas, long Falhas, long Quedas,
        double PaginaP50, double PaginaP95, double TelaP50, double TelaP95, double BancoP95, double PontoP95, long Pontos,
        double LotesSeg, double KBSeg, double CpuTotal, double CpuSistema, double CpuSql, double CpuTunel, double CpuTeste,
        double RamSistema, double RamSql, double RamLivre, bool Ok, string Motivo);

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = new CultureInfo("pt-BR");
        ThreadPool.SetMinThreads(256, 256);

        Opcoes op;
        try
        {
            op = Opcoes.Ler(args);
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            Opcoes.MostrarAjuda();
            return 1;
        }
        if (op.Campeonato is null)
        {
            Opcoes.MostrarAjuda();
            return 1;
        }

        using var cancelar = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\nParando o teste (Ctrl+C)...");
            cancelar.Cancel();
        };

        Titulo("TESTE DE CARGA — Campeonatos");
        Console.WriteLine($"Sistema:     {op.Url}");
        Console.WriteLine($"Campeonato:  {op.Campeonato}");
        Console.WriteLine($"Etapas:      {string.Join(" → ", op.Etapas)} pessoas ({op.Duracao}s medindo cada)");

        // ---------- Banco: quadras do campeonato e juízes virtuais ----------
        JogoService? jogos = null;
        var quadras = new List<int>();
        string nomeCampeonato = op.Campeonato;
        int campeonatoCodigo = 0;
        try
        {
            var servicos = new ServiceCollection();
            servicos.AddDbContextFactory<CampeonatoContext>(o => o.UseSqlServer(op.Banco));
            servicos.AddSingleton<JogoService>();
            var provedor = servicos.BuildServiceProvider();

            var fabrica = provedor.GetRequiredService<IDbContextFactory<CampeonatoContext>>();
            await using var db = await fabrica.CreateDbContextAsync();
            var campeonato = await db.Campeonatos.AsNoTracking().FirstOrDefaultAsync(c => c.Slug == op.Campeonato);
            if (campeonato is null)
            {
                Erro($"Não achei o campeonato \"{op.Campeonato}\" no banco. Use o nome que aparece no link (/campeonato/<nome>/...).");
                return 1;
            }

            nomeCampeonato = campeonato.Nome;
            campeonatoCodigo = campeonato.Codigo;
            jogos = provedor.GetRequiredService<JogoService>();
            quadras = (await jogos.ListarQuadrasDoCampeonatoAsync(campeonato.Codigo))
                .Where(q => q.Ativa).Select(q => q.Codigo).ToList();
            Console.WriteLine($"Nome:        {campeonato.Nome} ({quadras.Count} quadra(s) ativa(s))");
        }
        catch (Exception e)
        {
            Console.WriteLine($"Aviso: sem acesso ao banco ({e.Message}).");
            Console.WriteLine("       O teste segue só com as telas, sem juízes e sem medir o banco.");
            if (op.Juizes)
            {
                Erro("Para --juizes o teste precisa acessar o banco.");
                return 1;
            }
        }

        if (op.Juizes && jogos is not null)
        {
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine($"ATENÇÃO: os juízes virtuais vão MARCAR PONTOS DE VERDADE no campeonato \"{nomeCampeonato}\",");
            Console.WriteLine("encerrar sets e jogos e chamar os próximos — o campeonato avança de verdade.");
            Console.WriteLine("Use só em um campeonato de TESTE.");
            Console.ResetColor();
            Console.Write("Digite SIM para continuar: ");
            if (!string.Equals(Console.ReadLine()?.Trim(), "SIM", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("Cancelado.");
                return 1;
            }
            await jogos.PreencherQuadrasAsync(campeonatoCodigo);
        }

        // ---------- Conexões HTTP compartilhadas ----------
        var http = new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = 512,
            AutomaticDecompression = DecompressionMethods.All,
            UseCookies = false,
            ConnectTimeout = TimeSpan.FromSeconds(15)
        })
        { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (TesteCarga Campeonatos)");

        var cx = new Contexto(op, http);
        var monitor = new MonitorSistema();
        monitor.Ler(); // primeira leitura só prepara as próximas

        string CaminhoCelular(int i)
        {
            var quadra = quadras.Count > 0 ? $"?quadra={quadras[i % quadras.Count]}" : string.Empty;
            // 1 em cada 8 abre a tabela ao vivo; o resto, o placar
            return Random.Shared.Next(8) == 0
                ? $"campeonato/{op.Campeonato}/ao-vivo/tabela{quadra}"
                : $"campeonato/{op.Campeonato}/ao-vivo{quadra}";
        }

        string CaminhoTelao(int i) =>
            quadras.Count > 0 ? $"campeonato/{op.Campeonato}/telao?quadra={quadras[i % quadras.Count]}" : $"campeonato/{op.Campeonato}/telao";

        // ---------- Diagnóstico: uma tela antes de tudo ----------
        Titulo("Conferindo se uma tela abre ao vivo...");
        cx.Atual = new Medidas();
        using (var diagnostico = CancellationTokenSource.CreateLinkedTokenSource(cancelar.Token))
        {
            var ok = await Espectador.RodarAsync(cx, CaminhoCelular(0), TimeSpan.FromSeconds(8), telao: false, detalhes: op.Detalhes, diagnostico.Token);
            if (!ok || cx.Atual.Lotes == 0)
            {
                Erro("A tela de teste não abriu ao vivo. O teste parou antes de começar.");
                MostrarErros(cx);
                Console.WriteLine("Dicas: confira se o serviço está no ar (abra o endereço no navegador),");
                Console.WriteLine("       e rode de novo com --detalhes. Me mande o que aparecer.");
                return 2;
            }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"OK: página em {Medidas.Pct(cx.Atual.TempoPagina, 50):N0} ms, ao vivo em {Medidas.Pct(cx.Atual.TempoCircuito, 50):N0} ms, " +
                              $"{cx.Atual.Lotes} atualização(ões) recebida(s) em 8s.");
            Console.ResetColor();
            cx.Erros.Clear();
        }

        // ---------- Tarefas de fundo ----------
        var tarefas = new List<Task>();
        var ct = cancelar.Token;

        // Monitor de CPU/RAM e "sondas" (abrir página e consultar o banco a cada 2s)
        tarefas.Add(Task.Run(async () =>
        {
            var i = 0;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var m = cx.Atual;
                    var a = monitor.Ler();
                    Guardar(m.CpuTotal, a.CpuTotal);
                    Guardar(m.CpuSistema, a.CpuSistema);
                    Guardar(m.CpuSql, a.CpuSql);
                    Guardar(m.CpuTunel, a.CpuTunel);
                    Guardar(m.CpuTeste, a.CpuTeste);
                    Guardar(m.RamSistema, a.RamSistemaMB);
                    Guardar(m.RamSql, a.RamSqlMB);
                    Guardar(m.RamLivre, a.RamLivreMB);
                    m.Ativos.Enqueue(Interlocked.Read(ref cx.Ativos));

                    // Sonda: uma pessoa nova abrindo o placar agora
                    var relogio = Stopwatch.StartNew();
                    using (var resposta = await http.GetAsync(new Uri(op.Url, CaminhoCelular(i++)), ct))
                    {
                        await resposta.Content.ReadAsStringAsync(ct);
                        if (resposta.IsSuccessStatusCode)
                            m.TempoPagina.Enqueue(relogio.Elapsed.TotalMilliseconds);
                        else
                            cx.RegistrarErro($"Sonda: página respondeu {(int)resposta.StatusCode}");
                    }

                    // Sonda: o banco respondendo o placar de uma quadra
                    if (jogos is not null && quadras.Count > 0)
                    {
                        relogio.Restart();
                        await jogos.ObterJogoDaQuadraAsync(quadras[i % quadras.Count]);
                        m.TempoBanco.Enqueue(relogio.Elapsed.TotalMilliseconds);
                    }

                    await Task.Delay(2000, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception e)
                {
                    cx.RegistrarErro("Sonda: " + e.Message);
                    try { await Task.Delay(2000, ct); } catch (OperationCanceledException) { break; }
                }
            }
        }));

        // Telões: ficam abertos o teste todo
        var teloes = op.Teloes ?? Math.Max(1, quadras.Count);
        for (var t = 0; t < teloes; t++)
        {
            var indice = t;
            tarefas.Add(Task.Run(() => VagaAsync(cx, () => CaminhoTelao(indice), fixo: true, telao: true, ct)));
        }

        // Juízes virtuais: um por quadra ativa
        if (op.Juizes && jogos is not null)
        {
            foreach (var quadra in quadras)
                tarefas.Add(Task.Run(() => JuizAsync(cx, jogos, quadra, ct)));
            Console.WriteLine($"{quadras.Count} juiz(es) virtual(is) marcando um ponto a cada ~{op.PontoACada:N1}s por quadra.");
        }

        // ---------- Etapas ----------
        var resultados = new List<Resumo>();
        var vagas = 0;
        foreach (var alvo in op.Etapas)
        {
            if (ct.IsCancellationRequested)
                break;

            Titulo($"Etapa: {alvo} pessoas com o placar aberto (+{teloes} telão/telões)");

            // Entrada das pessoas: ~50 por segundo, como gente lendo o QR
            var novas = alvo - vagas;
            Console.Write($"Entrando {novas} pessoa(s)...");
            for (var n = 0; n < novas && !ct.IsCancellationRequested; n++)
            {
                var indice = vagas + n;
                tarefas.Add(Task.Run(() => VagaAsync(cx, () => CaminhoCelular(indice), fixo: !op.Rotatividade, telao: false, ct)));
                if (n % 10 == 9)
                    await Esperar(200, ct);
            }
            vagas = alvo;

            // Espera estabilizar antes de medir
            for (var s = 0; s < 30 && !ct.IsCancellationRequested; s++)
            {
                if (Interlocked.Read(ref cx.Ativos) >= alvo * 0.95 && s >= 5)
                    break;
                await Esperar(1000, ct);
            }
            Console.WriteLine($" {Interlocked.Read(ref cx.Ativos)} ao vivo. Medindo {op.Duracao}s...");

            var medidas = new Medidas();
            cx.Atual = medidas;
            var fim = DateTime.UtcNow.AddSeconds(op.Duracao);
            while (DateTime.UtcNow < fim && !ct.IsCancellationRequested)
            {
                await Esperar(5000, ct);
                Status(alvo, cx, medidas);
            }

            var resumo = Resumir(alvo, cx, medidas, op);
            resultados.Add(resumo);
            Console.WriteLine();
            MostrarResumo(resumo, op.Juizes);

            if (!resumo.Ok && !op.NaoParar)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Passou do limite nesta etapa: parando para não sobrecarregar o PC.");
                Console.ResetColor();
                break;
            }
        }

        // ---------- Fim ----------
        Console.WriteLine("\nEncerrando as conexões...");
        cancelar.Cancel();
        await Task.WhenAny(Task.WhenAll(tarefas), Task.Delay(15000));

        if (resultados.Count > 0)
        {
            var relatorio = MontarRelatorio(op, nomeCampeonato, teloes, resultados, cx);
            Titulo("RESULTADO");
            Console.WriteLine(relatorio);
            var arquivo = $"resultado-teste-carga-{DateTime.Now:yyyyMMdd-HHmm}.md";
            await File.WriteAllTextAsync(arquivo, relatorio, Encoding.UTF8);
            Console.WriteLine($"Relatório salvo em: {Path.GetFullPath(arquivo)}");
        }
        return 0;
    }

    // Uma "vaga" de pessoa: abre a tela, fica um tempo, sai e outra pessoa entra no lugar
    private static async Task VagaAsync(Contexto cx, Func<string> caminho, bool fixo, bool telao, CancellationToken ct)
    {
        await Esperar(Random.Shared.Next(0, 1500), ct);
        while (!ct.IsCancellationRequested)
        {
            var vida = fixo ? Timeout.InfiniteTimeSpan : TimeSpan.FromSeconds(Random.Shared.Next(60, 241));
            var ok = await Espectador.RodarAsync(cx, caminho(), vida, telao, detalhes: false, ct);
            await Esperar(ok ? Random.Shared.Next(500, 3000) : Random.Shared.Next(3000, 6000), ct);
        }
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> QuadrasSemJogo = new();

    // Juiz virtual: faz o que o juiz faz na tela dele, usando o mesmo código do sistema
    private static async Task JuizAsync(Contexto cx, JogoService jogos, int quadra, CancellationToken ct)
    {
        await Esperar(Random.Shared.Next(0, 3000), ct);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var jogo = await jogos.ObterJogoDaQuadraAsync(quadra);
                if (jogo is null)
                {
                    // Quadra sem jogo (fila acabou, campeonato encerrado ou mata-mata esperando a pergunta das quadras)
                    if (QuadrasSemJogo.TryAdd(quadra, true))
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.WriteLine($"  AVISO: juiz virtual parado — a quadra {quadra} não tem jogo para apitar.");
                        Console.ResetColor();
                        cx.RegistrarErro($"Juiz virtual parado: quadra {quadra} sem jogo (campeonato encerrado ou aguardando a próxima fase)");
                    }
                    await Esperar(5000, ct);
                    continue;
                }
                QuadrasSemJogo.TryRemove(quadra, out _);

                var relogio = Stopwatch.StartNew();
                if (!jogo.Comecou)
                {
                    await jogos.IniciarAsync(quadra, jogo.Partida.Codigo);
                }
                else if (jogo.SetAtual is null)
                {
                    await Esperar(5000, ct);
                    continue;
                }
                else if (jogo.VencedorSetAtual is not null)
                {
                    var set = jogo.SetAtual;
                    await jogos.EncerrarSetAsync(quadra, jogo.Partida.Codigo, set.Numero, set.PontosDuplaA, set.PontosDuplaB);
                }
                else
                {
                    var set = jogo.SetAtual;
                    var lado = Random.Shared.Next(2) == 0 ? 'A' : 'B';
                    await jogos.MarcarPontoAsync(quadra, jogo.Partida.Codigo, set.Numero, set.PontosDuplaA, set.PontosDuplaB, lado, 1);
                    Interlocked.Increment(ref cx.Atual.Pontos);
                }
                cx.Atual.TempoPonto.Enqueue(relogio.Elapsed.TotalMilliseconds);

                var intervalo = cx.Op.PontoACada * (0.6 + Random.Shared.NextDouble() * 0.8);
                await Esperar((int)(intervalo * 1000), ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                cx.RegistrarErro("Juiz virtual: " + e.Message);
                await Esperar(5000, ct);
            }
        }
    }

    private static Resumo Resumir(int alvo, Contexto cx, Medidas m, Opcoes op)
    {
        var segundos = Math.Max(1, m.Relogio.Elapsed.TotalSeconds);
        var ativos = Medidas.Media(m.Ativos);
        var paginaP95 = Medidas.Pct(m.TempoPagina, 95);
        var telaP95 = Medidas.Pct(m.TempoCircuito, 95);
        var cpuTotal = Medidas.Media(m.CpuTotal);
        var erros = m.Falhas + m.Quedas;
        var taxaErro = (double)erros / Math.Max(1, m.Tentativas + (long)ativos);

        var motivos = new List<string>();
        if (taxaErro > 0.02)
            motivos.Add($"{taxaErro:P1} de telas com erro");
        if (!double.IsNaN(paginaP95) && paginaP95 > 3000)
            motivos.Add($"abrir o placar levou {paginaP95 / 1000:N1}s (95%)");
        if (!double.IsNaN(telaP95) && telaP95 > 5000)
            motivos.Add($"ficar ao vivo levou {telaP95 / 1000:N1}s (95%)");
        if (!double.IsNaN(cpuTotal) && cpuTotal > 90)
            motivos.Add($"CPU do PC em {cpuTotal:N0}%");
        if (!double.IsNaN(ativos) && ativos < alvo * 0.9)
            motivos.Add($"só {ativos:N0} de {alvo} telas ficaram ao vivo");

        return new Resumo(alvo, ativos, Interlocked.Read(ref cx.AtivosTelao),
            m.Tentativas, m.Falhas, m.Quedas,
            Medidas.Pct(m.TempoPagina, 50), paginaP95, Medidas.Pct(m.TempoCircuito, 50), telaP95,
            Medidas.Pct(m.TempoBanco, 95), Medidas.Pct(m.TempoPonto, 95), m.Pontos,
            m.Lotes / segundos, m.Bytes / 1024.0 / segundos,
            cpuTotal, Medidas.Media(m.CpuSistema), Medidas.Media(m.CpuSql), Medidas.Media(m.CpuTunel), Medidas.Media(m.CpuTeste),
            Medidas.Maximo(m.RamSistema), Medidas.Maximo(m.RamSql), Medidas.Media(m.RamLivre),
            motivos.Count == 0, motivos.Count == 0 ? "OK" : string.Join("; ", motivos));
    }

    private static void Status(int alvo, Contexto cx, Medidas m)
    {
        Console.WriteLine(
            $"  ao vivo {Interlocked.Read(ref cx.Ativos)}/{alvo} | abrir placar (95%) {Ms(Medidas.Pct(m.TempoPagina, 95))} | " +
            $"CPU PC {Pc(Ultimo(m.CpuTotal))} (sistema {Pc(Ultimo(m.CpuSistema))}, SQL {Pc(Ultimo(m.CpuSql))}) | " +
            $"RAM livre {Mb(Ultimo(m.RamLivre))} | falhas {m.Falhas} quedas {m.Quedas}");
    }

    private static void MostrarResumo(Resumo r, bool juizes)
    {
        Console.ForegroundColor = r.Ok ? ConsoleColor.Green : ConsoleColor.Red;
        Console.WriteLine($"Etapa {r.Alvo}: {(r.Ok ? "OK" : "LIMITE")} — {r.Motivo}");
        Console.ResetColor();
        Console.WriteLine($"  Telas ao vivo (média): {r.Ativos:N0} celulares + {r.Teloes:N0} telão/telões");
        Console.WriteLine($"  Abrir o placar:        metade em até {Ms(r.PaginaP50)}, 95% em até {Ms(r.PaginaP95)}");
        Console.WriteLine($"  Ficar ao vivo:         metade em até {Ms(r.TelaP50)}, 95% em até {Ms(r.TelaP95)}");
        Console.WriteLine($"  Banco (placar):        95% em até {Ms(r.BancoP95)}" + (juizes ? $" | juízes: {r.Pontos} ponto(s), gravar 95% em até {Ms(r.PontoP95)}" : ""));
        Console.WriteLine($"  Atualizações enviadas: {r.LotesSeg:N0}/s ({r.KBSeg:N0} KB/s)");
        Console.WriteLine($"  CPU:                   PC {Pc(r.CpuTotal)} | sistema {Pc(r.CpuSistema)} | SQL {Pc(r.CpuSql)} | túnel {Pc(r.CpuTunel)} | este teste {Pc(r.CpuTeste)}");
        Console.WriteLine($"  Memória:               sistema {Mb(r.RamSistema)} | SQL {Mb(r.RamSql)} | livre no PC {Mb(r.RamLivre)}");
        Console.WriteLine($"  Erros:                 {r.Falhas} tela(s) não abriram, {r.Quedas} caíram (de {r.Tentativas} aberturas)");
    }

    private static string MontarRelatorio(Opcoes op, string nome, int teloes, List<Resumo> resultados, Contexto cx)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Teste de carga — {nome}");
        sb.AppendLine();
        sb.AppendLine($"- Data: {DateTime.Now:dd/MM/yyyy HH:mm}");
        sb.AppendLine($"- Endereço testado: {op.Url}");
        sb.AppendLine($"- Telões abertos: {teloes} | Juízes virtuais: {(op.Juizes ? "sim" : "não")} | Pessoas entrando e saindo: {(op.Rotatividade ? "sim" : "não")}");
        sb.AppendLine();
        sb.AppendLine("| Pessoas | Ao vivo | Abrir placar (95%) | Ficar ao vivo (95%) | Banco (95%) | CPU PC | CPU sistema | CPU SQL | RAM sistema | RAM livre | Erros | Resultado |");
        sb.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|");
        foreach (var r in resultados)
        {
            sb.AppendLine($"| {r.Alvo} | {r.Ativos:N0} | {Ms(r.PaginaP95)} | {Ms(r.TelaP95)} | {Ms(r.BancoP95)} | {Pc(r.CpuTotal)} | {Pc(r.CpuSistema)} | {Pc(r.CpuSql)} | " +
                          $"{Mb(r.RamSistema)} | {Mb(r.RamLivre)} | {r.Falhas + r.Quedas} | {(r.Ok ? "OK" : "LIMITE: " + r.Motivo)} |");
        }
        sb.AppendLine();

        var ultimoOk = resultados.LastOrDefault(r => r.Ok);
        sb.AppendLine(ultimoOk is null
            ? "**Conclusão:** nenhuma etapa ficou dentro do limite. Veja os erros abaixo."
            : $"**Conclusão:** o PC aguentou bem **{ultimoOk.Alvo} pessoas** com o placar aberto ao mesmo tempo (+{teloes} telão/telões)" +
              (resultados.Any(r => !r.Ok) ? "; acima disso passou do limite." : ", que foi o máximo testado."));
        sb.AppendLine();

        if (!cx.Erros.IsEmpty)
        {
            sb.AppendLine("## Erros encontrados");
            foreach (var (mensagem, vezes) in cx.Erros.OrderByDescending(e => e.Value).Take(15))
                sb.AppendLine($"- {vezes}x — {mensagem}");
        }
        return sb.ToString();
    }

    private static void MostrarErros(Contexto cx)
    {
        foreach (var (mensagem, vezes) in cx.Erros.OrderByDescending(e => e.Value).Take(10))
            Console.WriteLine($"  {vezes}x — {mensagem}");
    }

    private static void Guardar(System.Collections.Concurrent.ConcurrentQueue<double> fila, double valor)
    {
        if (!double.IsNaN(valor))
            fila.Enqueue(valor);
    }

    private static double Ultimo(System.Collections.Concurrent.ConcurrentQueue<double> fila) =>
        fila.IsEmpty ? double.NaN : fila.Last();

    private static async Task Esperar(int ms, CancellationToken ct)
    {
        try
        {
            await Task.Delay(ms, ct);
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static string Ms(double v) => double.IsNaN(v) ? "—" : v >= 1000 ? $"{v / 1000:N1} s" : $"{v:N0} ms";
    private static string Pc(double v) => double.IsNaN(v) ? "—" : $"{v:N0}%";
    private static string Mb(double v) => double.IsNaN(v) ? "—" : v >= 1024 ? $"{v / 1024:N1} GB" : $"{v:N0} MB";

    private static void Titulo(string texto)
    {
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(texto);
        Console.WriteLine(new string('─', Math.Min(texto.Length, 80)));
        Console.ResetColor();
    }

    private static void Erro(string texto)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine(texto);
        Console.ResetColor();
    }
}
