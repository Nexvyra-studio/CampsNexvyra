namespace Campeonatos.web.Services;

// Um lugar do pódio, pronto para mostrar. No 3º lugar "dividido" aparecem duas duplas com Posicao = 3.
// Divisao: 0 = Ouro (ou o único pódio) | 1 = Prata | 2 = Bronze.
public record LugarPodio(int Posicao, string Nome, int Divisao = 0);

// Regras da premiação, sem banco (fáceis de testar).
// LugaresPremiados: 1 = só o campeão | 2 = 1º e 2º | 3 = 1º, 2º e 3º
public static class PremiacaoRegras
{
    public const string NomeFaseTerceiro = "Disputa de 3º lugar";

    // ---------- Divisões (Ouro, Prata e Bronze) ----------

    // Cada divisão precisa de pelo menos 3 duplas: todo pódio tem 1º, 2º e 3º
    public const int MinimoPorDivisao = 3;

    public static string NomeDivisao(int divisao) => divisao switch
    {
        0 => "Ouro",
        1 => "Prata",
        _ => "Bronze"
    };

    // Nome da fase guardado no banco: "Semifinal · Prata". Com uma divisão só, fica "Semifinal".
    // Assim telão, juiz, placar e fila já mostram a divisão sem mudar nada neles.
    public static string NomeFase(string fase, int divisao, int divisoes) =>
        divisoes > 1 ? $"{fase} · {NomeDivisao(divisao)}" : fase;

    // "Semifinal · Prata" -> "Semifinal"
    public static string NomeBase(string nomeFase)
    {
        var i = nomeFase.IndexOf(" · ", StringComparison.Ordinal);
        return i < 0 ? nomeFase : nomeFase[..i];
    }

    // Botões da escolha: "1 pódio" / "2 pódios" (Ouro e Prata) / "3 pódios" (Ouro, Prata e Bronze)
    public static string TituloDivisoes(int divisoes) => divisoes <= 1 ? "1 pódio" : $"{divisoes} pódios";

    public static string SubDivisoes(int divisoes) => divisoes switch
    {
        <= 1 => "um mata-mata",
        2 => "Ouro e Prata",
        _ => "Ouro, Prata e Bronze"
    };

    // Sugestão pela quantidade de duplas: um pódio a cada ~8 duplas (no máximo 3)
    public static int SugerirDivisoes(int duplas) =>
        duplas >= 20 && duplas >= MinimoDuplas(3) ? 3 : duplas >= 12 ? 2 : 1;

    // Duplas que precisam sobrar para as divisões de baixo: cada uma começa pelo menos na semifinal
    // (leva até 4) e a última precisa de pelo menos 3. Ex.: 2 divisões abaixo = 4 + 3 = 7.
    public static int MinimoParaDivisoes(int quantas) => quantas <= 0 ? 0 : 4 * (quantas - 1) + MinimoPorDivisao;

    // Duplas mínimas para ter essa quantidade de divisões: Ouro com 4 + o que as de baixo precisam
    // (2 pódios: 7 duplas | 3 pódios: 11 duplas)
    public static int MinimoDuplas(int divisoes) => divisoes <= 1 ? 2 : 4 + MinimoParaDivisoes(divisoes - 1);

    // Sugestão pela quantidade de duplas: medalha para mais ou menos metade dos participantes.
    // Até 2 duplas: só o campeão | 3 a 5: 1º e 2º | 6 ou mais: pódio completo.
    public static int Sugerir(int duplas) => duplas >= 6 ? 3 : duplas >= 3 ? 2 : 1;

    public static string MotivoSugestao(int duplas) => duplas switch
    {
        >= 6 => $"Com {duplas} duplas, dá para premiar o pódio completo.",
        >= 3 => $"Com {duplas} duplas, ouro e prata fica equilibrado.",
        _ => $"Com {duplas} duplas, o mais comum é premiar só o campeão."
    };

    // Não dá para premiar mais lugares do que duplas
    public static int Maximo(int duplas) => Math.Clamp(duplas, 1, 3);

    // A disputa do 3º lugar só existe com semifinal (2 ou mais fases de mata-mata)
    public static bool PrecisaDisputaTerceiro(int lugares, bool disputaTerceiro, int fasesEliminatorias) =>
        lugares >= 3 && disputaTerceiro && fasesEliminatorias >= 2;

    public static string Titulo(int lugares) => lugares switch
    {
        1 => "Só o campeão",
        2 => "1º e 2º lugar",
        _ => "1º, 2º e 3º lugar"
    };

    public static string Medalhas(int lugares) => lugares switch
    {
        1 => "Ouro",
        2 => "Ouro e prata",
        _ => "Ouro, prata e bronze"
    };

    // Texto curto para chips e resumos: "1º, 2º e 3º · jogo pelo 3º"
    public static string Resumo(int lugares, bool disputaTerceiro, int? fasesEliminatorias = null)
    {
        if (lugares < 3)
            return Titulo(lugares);

        if (fasesEliminatorias is < 2)
            return "1º, 2º e 3º · 3º pela classificação";

        return disputaTerceiro ? "1º, 2º e 3º · jogo pelo 3º" : "1º, 2º e 3º · dois 3º lugares";
    }

    // Título da caixa do resultado: "Campeões" (só ouro), "Pódio" ou "Pódios" (Ouro, Prata e Bronze)
    public static string TituloResultado(IReadOnlyCollection<LugarPodio> lugares) =>
        lugares.Select(l => l.Divisao).Distinct().Count() > 1 ? "Pódios" :
        lugares.All(l => l.Posicao == 1) ? "Campeões" : "Pódio";
}
