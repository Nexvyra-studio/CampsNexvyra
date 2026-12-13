using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

public class Partida
{
    public int Codigo { get; set; }
    public int FaseCodigo { get; set; }

    // Nulo no mata-mata
    public int? ChaveCodigo { get; set; }

    public int? QuadraCodigo { get; set; }
    public int DuplaACodigo { get; set; }
    public int DuplaBCodigo { get; set; }
    public StatusPartida Status { get; set; } = StatusPartida.Aguardando;
    public int? DuplaVencedoraCodigo { get; set; }

    // Ordem dos jogos
    public int Rodada { get; set; }

    public Fase Fase { get; set; } = null!;
    public Chave? Chave { get; set; }
    public Quadra? Quadra { get; set; }
    public Dupla DuplaA { get; set; } = null!;
    public Dupla DuplaB { get; set; } = null!;
    public Dupla? DuplaVencedora { get; set; }
    public ICollection<SetPartida> Sets { get; set; } = new List<SetPartida>();
}
