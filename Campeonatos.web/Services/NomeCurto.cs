namespace Campeonatos.web.Services;

// Nome curto para o jogo (placar, telão, juiz, tabela, chaves, pódio): só os 2 primeiros nomes,
// pulando "da", "de", "do", "das", "dos" e "e".
//   "Gabriel da Silva Augusto"  -> "Gabriel Silva"
//   "Maria Eduarda Souza Lima"  -> "Maria Eduarda"
//   "Ana"                       -> "Ana"
// O cadastro continua com o nome completo; listas de inscritos e conta mostram o nome inteiro.
public static class NomeCurto
{
    private static readonly HashSet<string> Ligacoes = new(StringComparer.OrdinalIgnoreCase)
    {
        "da", "de", "do", "das", "dos", "e"
    };

    public static string De(string? nome)
    {
        var partes = (nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (partes.Length == 0)
            return "";

        var segundo = partes.Skip(1).FirstOrDefault(p => !Ligacoes.Contains(p));
        return segundo is null ? partes[0] : $"{partes[0]} {segundo}";
    }

    // Nome completo = pelo menos 2 nomes de verdade (sem contar "da", "de"...), cada um com 2+ letras.
    // "Gabriel Silva" ok · "Gabriel da Silva" ok · "Gabriel" não · "Gabriel S" não · "Gabriel da" não
    public static bool Completo(string? nome) =>
        (nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Count(p => !Ligacoes.Contains(p) && p.Count(char.IsLetter) >= 2) >= 2;

    // Tira espaços sobrando: "  Gabriel   da  Silva " -> "Gabriel da Silva"
    public static string Limpar(string? nome) =>
        string.Join(' ', (nome ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    // "Gabriel Silva / Lucas Fernandes"
    public static string Dupla(string? nome1, string? nome2) => $"{De(nome1)} / {De(nome2)}";
}
