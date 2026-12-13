namespace Campeonatos.web.Models.Enums;

public enum TipoFase
{
    Grupos = 0,
    Eliminatoria = 1,

    // Jogo entre os perdedores da semifinal (vale o 3º lugar). Fica fora da contagem do
    // chaveamento: as fases "Eliminatoria" continuam sendo só Oitavas/Quartas/Semi/Final.
    TerceiroLugar = 2
}
