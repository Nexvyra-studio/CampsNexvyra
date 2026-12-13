namespace Campeonatos.web.Services;

// Guarda por poucos segundos o que as telas públicas do QR mostram (placar e tabela), por campeonato.
// Mil celulares abertos fazem a mesma pergunta quase ao mesmo tempo: o banco responde uma vez
// e todos recebem a mesma resposta. Enquanto uma busca está em andamento, quem chega espera
// essa mesma busca em vez de abrir outra.
// Fica um só para o sistema todo (singleton). O que é guardado é só lido pelas telas, nunca alterado.
public class CacheAoVivo
{
    private sealed record Entrada(Task<object> Busca, DateTime ValeAte);

    private readonly Dictionary<string, Entrada> _itens = new();
    private readonly object _trava = new();
    private DateTime _proximaLimpeza = DateTime.UtcNow;

    public async Task<T> ObterAsync<T>(string chave, TimeSpan validade, Func<Task<T>> buscar) where T : class
    {
        var agora = DateTime.UtcNow;
        var chaveCompleta = $"{typeof(T).Name}:{chave}";
        Task<object> busca;
        TaskCompletionSource<object>? minhaBusca = null;

        lock (_trava)
        {
            LimparVelhos(agora);

            // Serve o que está guardado: ainda vale, ou a busca ainda está em andamento.
            // Busca que falhou não é servida: a próxima chamada tenta de novo.
            if (_itens.TryGetValue(chaveCompleta, out var entrada) &&
                !entrada.Busca.IsFaulted && !entrada.Busca.IsCanceled &&
                (!entrada.Busca.IsCompleted || entrada.ValeAte > agora))
            {
                busca = entrada.Busca;
            }
            else
            {
                minhaBusca = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
                busca = minhaBusca.Task;
                _itens[chaveCompleta] = new Entrada(busca, agora + validade);
            }
        }

        // Quem abriu a busca vai ao banco (fora da trava); os outros só esperam o resultado
        if (minhaBusca is not null)
        {
            try
            {
                minhaBusca.SetResult(await buscar());
            }
            catch (Exception erro)
            {
                minhaBusca.SetException(erro);
            }
        }

        return (T)await busca;
    }

    // De vez em quando tira o que venceu há tempo (campeonatos que ninguém está olhando)
    private void LimparVelhos(DateTime agora)
    {
        if (agora < _proximaLimpeza)
            return;

        var velhos = _itens
            .Where(i => i.Value.Busca.IsCompleted && i.Value.ValeAte < agora.AddMinutes(-1))
            .Select(i => i.Key)
            .ToList();
        foreach (var chave in velhos)
            _itens.Remove(chave);

        _proximaLimpeza = agora.AddMinutes(1);
    }
}
