using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

public class Fase
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }

    // Ex: "Grupos", "Quartas", "Semifinal", "Final"
    public string Nome { get; set; } = string.Empty;

    public TipoFase Tipo { get; set; }
    public int PontosPorSet { get; set; } = 21;

    // Exige 2 pontos de vantagem para fechar o set
    public bool DiferencaMinima { get; set; } = true;

    // 1, 3 ou 5
    public int MelhorDe { get; set; } = 1;

    // Sequência das fases no campeonato
    public int Ordem { get; set; }

    // Mata-mata: 0 = Ouro (ou o único mata-mata) | 1 = Prata | 2 = Bronze. Grupos fica 0.
    public int Divisao { get; set; }

    // Mata-mata: alguém já respondeu quantas quadras usar nesta fase
    public bool QuadrasDefinidas { get; set; }

    // 1ª fase do mata-mata: confrontos guardados quando os jogos dela são criados
    // ("12,,7,9" = 12 x vaga vazia, 7 x 9; vazio = passa direto). Assim o chaveamento
    // nunca muda depois de criado, mesmo que a classificação ou o sistema mudem.
    public string? Chaveamento { get; set; }

    public Campeonato Campeonato { get; set; } = null!;
    public ICollection<Partida> Partidas { get; set; } = new List<Partida>();
}
