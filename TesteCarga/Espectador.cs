using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.SignalR.Protocol;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Campeonatos.TesteCarga;

// O que todos os espectadores compartilham
internal sealed class Contexto
{
    public Contexto(Opcoes op, HttpClient http)
    {
        Op = op;
        Http = http;
    }

    public Opcoes Op { get; }
    public HttpClient Http { get; }

    // Trocado a cada etapa: os números são contados na etapa atual
    private Medidas _atual = new();
    public Medidas Atual
    {
        get => Volatile.Read(ref _atual);
        set => Volatile.Write(ref _atual, value);
    }

    public long Ativos;       // telas ao vivo agora
    public long AtivosTelao;  // telões ao vivo agora

    public readonly ConcurrentDictionary<string, int> Erros = new();

    public void RegistrarErro(string mensagem)
    {
        if (mensagem.Length > 220)
            mensagem = mensagem[..220];
        Erros.AddOrUpdate(mensagem, 1, (_, n) => n + 1);
    }

    public void Falha(Medidas m, string mensagem)
    {
        Interlocked.Increment(ref m.Falhas);
        RegistrarErro(mensagem);
    }
}

// Uma pessoa com uma tela aberta (celular no placar, tabela ao vivo ou telão).
// Faz o mesmo que o navegador: baixa a página, abre a conexão ao vivo (WebSocket)
// com o Blazor e confirma cada atualização de tela que chega do servidor.
internal static class Espectador
{
    private static readonly Regex Marcador = new(@"<!--Blazor:(\{.*?\})-->", RegexOptions.Singleline | RegexOptions.Compiled);
    private static readonly Regex Estado = new(@"<!--Blazor-Server-Component-State:(.*?)-->", RegexOptions.Singleline | RegexOptions.Compiled);

    // vida: quanto tempo a pessoa fica com a tela aberta (Infinite = até o fim do teste)
    public static async Task<bool> RodarAsync(Contexto cx, string caminho, TimeSpan vida, bool telao, bool detalhes, CancellationToken ct)
    {
        var m = cx.Atual;
        Interlocked.Increment(ref m.Tentativas);
        var paginaUri = new Uri(cx.Op.Url, caminho);

        // 1. Baixar a página (como o celular ao ler o QR)
        var relogio = Stopwatch.StartNew();
        string html;
        try
        {
            using var resposta = await cx.Http.GetAsync(paginaUri, ct);
            html = await resposta.Content.ReadAsStringAsync(ct);
            if (!resposta.IsSuccessStatusCode)
            {
                cx.Falha(m, $"Abrir página: o servidor respondeu {(int)resposta.StatusCode} ({paginaUri.AbsolutePath})");
                return false;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception e)
        {
            cx.Falha(m, "Abrir página: " + Mensagem(e));
            return false;
        }
        m.TempoPagina.Enqueue(relogio.Elapsed.TotalMilliseconds);

        var marcadores = ExtrairMarcadores(html);
        if (marcadores.Count == 0)
        {
            cx.Falha(m, "A página abriu, mas não tem a parte ao vivo (marcadores do Blazor não encontrados). Confira o --campeonato.");
            return false;
        }
        var estado = Estado.Match(html) is { Success: true } achado ? achado.Groups[1].Value : string.Empty;

        if (detalhes)
            Console.WriteLine($"  [detalhes] página {paginaUri} ({html.Length:N0} bytes, {marcadores.Count} componente(s) ao vivo)");

        // 2. Abrir a conexão ao vivo
        var construtor = new HubConnectionBuilder()
            .WithUrl(new Uri(cx.Op.Url, "_blazor"), o => o.Transports = HttpTransportType.WebSockets);
        if (detalhes)
            construtor.ConfigureLogging(l => l.AddSimpleConsole().SetMinimumLevel(LogLevel.Information));
        construtor.Services.RemoveAll<IHubProtocol>();
        construtor.Services.AddSingleton<IHubProtocol>(new ProtocoloBlazorPack());

        await using var conexao = construtor.Build();

        var primeiraTela = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var caiu = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var encerradoPorNos = new Sinal();
        var jsMostrados = 0;

        // O servidor manda um "lote" com as mudanças da tela; o navegador confirma que desenhou
        conexao.On("JS.RenderBatch", new[] { typeof(object), typeof(object) }, async (args, _) =>
        {
            var lote = Convert.ToInt64(args[0]);
            var dados = args.Length > 1 ? args[1] as byte[] : null;
            var medidas = cx.Atual;
            Interlocked.Increment(ref medidas.Lotes);
            Interlocked.Add(ref medidas.Bytes, dados?.Length ?? 0);
            await conexao.SendAsync("OnRenderCompleted", lote, null);
            primeiraTela.TrySetResult();
        }, conexao);

        // Chamadas de JavaScript (fogos do telão etc.): responde "feito" como o navegador faria
        conexao.On("JS.BeginInvokeJS", new[] { typeof(object) }, async (args, _) =>
        {
            if (detalhes && jsMostrados++ < 5)
                Console.WriteLine("  [detalhes] JS pedido pelo servidor: " + string.Join(" | ", args.Select(a => a?.ToString())));
            var chamada = args.Length > 0 ? Convert.ToInt64(args[0]) : 0;
            if (chamada != 0)
                await conexao.SendAsync("EndInvokeJSFromDotNet", chamada, true, $"[{chamada},true,null]");
        }, conexao);

        conexao.On("JS.Error", new[] { typeof(object) }, (args, _) =>
        {
            cx.RegistrarErro("Erro no circuito do Blazor: " + args.FirstOrDefault());
            primeiraTela.TrySetException(new Exception("o servidor encerrou a tela com erro: " + args.FirstOrDefault()));
            return Task.CompletedTask;
        }, conexao);

        conexao.Closed += erro =>
        {
            if (!encerradoPorNos.Ligado)
            {
                Interlocked.Increment(ref cx.Atual.Quedas);
                cx.RegistrarErro("Conexão ao vivo caiu: " + (erro is null ? "fechada pelo servidor" : Mensagem(erro)));
            }
            primeiraTela.TrySetException(new Exception("a conexão fechou antes da tela aparecer"));
            caiu.TrySetResult();
            return Task.CompletedTask;
        };

        relogio.Restart();
        var contado = false;
        try
        {
            await conexao.StartAsync(ct);

            // Mesmo pedido que o blazor.web.js faz ao abrir a página
            var circuito = await conexao.InvokeAsync<string?>("StartCircuit",
                cx.Op.Url.ToString(), paginaUri.ToString(), "[]", estado, ct);
            if (string.IsNullOrEmpty(circuito))
                throw new Exception("o servidor recusou abrir a tela ao vivo (StartCircuit voltou vazio)");

            await conexao.SendAsync("UpdateRootComponents", MontarOperacoes(marcadores), estado, ct);

            try
            {
                await primeiraTela.Task.WaitAsync(TimeSpan.FromSeconds(20), ct);
            }
            catch (TimeoutException)
            {
                throw new Exception("a tela não apareceu em 20 segundos");
            }

            m.TempoCircuito.Enqueue(relogio.Elapsed.TotalMilliseconds);
            Interlocked.Increment(ref m.Sucessos);
            if (telao)
                Interlocked.Increment(ref cx.AtivosTelao);
            else
                Interlocked.Increment(ref cx.Ativos);
            contado = true;

            if (detalhes)
                Console.WriteLine($"  [detalhes] tela ao vivo em {relogio.ElapsedMilliseconds} ms (circuito {circuito[..Math.Min(8, circuito.Length)]}...)");

            // 3. Fica com a tela aberta recebendo atualizações
            await Task.WhenAny(Task.Delay(vida, ct), caiu.Task);

            encerradoPorNos.Ligado = true;

            // Como o navegador ao fechar a aba: avisa o servidor para liberar a memória na hora.
            // (Quem só bloqueia o celular não avisa; o servidor guarda a tela por alguns minutos.)
            if (!ct.IsCancellationRequested && !caiu.Task.IsCompleted && Random.Shared.NextDouble() < 0.7)
                await AvisarSaidaAsync(cx, circuito);

            return !caiu.Task.IsCompleted || ct.IsCancellationRequested;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception e)
        {
            if (!contado)
                cx.Falha(m, "Abrir tela ao vivo: " + Mensagem(e));
            return false;
        }
        finally
        {
            encerradoPorNos.Ligado = true;
            if (contado)
            {
                if (telao)
                    Interlocked.Decrement(ref cx.AtivosTelao);
                else
                    Interlocked.Decrement(ref cx.Ativos);
            }
        }
    }

    private static async Task AvisarSaidaAsync(Contexto cx, string circuito)
    {
        try
        {
            using var corpo = new FormUrlEncodedContent(new[] { KeyValuePair.Create("circuitId", circuito) });
            using var resposta = await cx.Http.PostAsync(new Uri(cx.Op.Url, "_blazor/disconnect"), corpo);
        }
        catch
        {
            // Não importa: o servidor libera sozinho depois de alguns minutos
        }
    }

    private static List<string> ExtrairMarcadores(string html)
    {
        var lista = new List<string>();
        foreach (Match achado in Marcador.Matches(html))
        {
            try
            {
                var no = JsonNode.Parse(achado.Groups[1].Value);
                if (no?["descriptor"] is not null && (string?)no["type"] == "server")
                    lista.Add(achado.Groups[1].Value);
            }
            catch (JsonException)
            {
            }
        }
        return lista;
    }

    // {"batchId":1,"operations":[{"type":"add","ssrComponentId":1,"marker":{...}}]}
    private static string MontarOperacoes(List<string> marcadores)
    {
        var operacoes = new JsonArray();
        var id = 1;
        foreach (var marcador in marcadores)
        {
            operacoes.Add(new JsonObject
            {
                ["type"] = "add",
                ["ssrComponentId"] = id++,
                ["marker"] = JsonNode.Parse(marcador)
            });
        }
        return new JsonObject { ["batchId"] = 1, ["operations"] = operacoes }.ToJsonString();
    }

    private sealed class Sinal
    {
        private volatile bool _ligado;
        public bool Ligado { get => _ligado; set => _ligado = value; }
    }

    private static string Mensagem(Exception e) =>
        e is AggregateException { InnerException: { } interna } ? interna.Message : e.Message;
}
