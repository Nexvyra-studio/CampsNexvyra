using Campeonatos.web.Models;

namespace Campeonatos.web.Services;

// Regras do placar, sem banco (fáceis de testar)
public static class PlacarRegras
{
    // Ponto do set decisivo no vôlei de praia (3º set do melhor de 3)
    public const int PontosSetDecisivo = 15;

    // Quantos sets uma dupla precisa vencer: melhor de 1 -> 1, de 3 -> 2, de 5 -> 3
    public static int SetsParaVencer(int melhorDe) => melhorDe / 2 + 1;

    // Até quantos pontos vai este set
    public static int PontosDoSet(Fase fase, int numeroSet)
    {
        var decisivo = fase.MelhorDe > 1 && numeroSet == fase.MelhorDe;
        return decisivo ? Math.Min(fase.PontosPorSet, PontosSetDecisivo) : fase.PontosPorSet;
    }

    // 'A', 'B' ou null (set ainda não acabou)
    public static char? VencedorDoSet(int pontosA, int pontosB, int alvo, bool diferencaMinima)
    {
        var maior = Math.Max(pontosA, pontosB);
        var diferenca = Math.Abs(pontosA - pontosB);

        if (maior < alvo || diferenca == 0)
            return null;

        if (diferencaMinima && diferenca < 2)
            return null;

        return pontosA > pontosB ? 'A' : 'B';
    }

    // Sets já vencidos por cada lado (só sets encerrados)
    public static (int A, int B) SetsVencidos(IEnumerable<SetPartida> setsEncerrados, Fase fase)
    {
        int a = 0, b = 0;
        foreach (var s in setsEncerrados)
        {
            var v = VencedorDoSet(s.PontosDuplaA, s.PontosDuplaB, PontosDoSet(fase, s.Numero), fase.DiferencaMinima);
            if (v == 'A') a++;
            else if (v == 'B') b++;
        }
        return (a, b);
    }
}
