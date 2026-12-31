namespace Campeonatos.web.Models.Enums;

// Como a classificação dos grupos desempata. Cada campeonato guarda a sua regra:
// os que já foram jogados continuam com a regra com que foram jogados.
public enum CriterioDesempate
{
    // Antiga: vitórias > saldo de sets > saldo de pontos > confronto direto > nome
    Classico = 0,

    // Nova (padrão desde 15/12/2026): vitórias > saldo de pontos só nos jogos entre as empatadas
    // (refaz só entre as que continuaram empatadas) > saldo de pontos no grupo > sorteio
    SaldoEntreEmpatadas = 1
}
