namespace Campeonatos.web.Models;

// Convite pendente: "Convidante quer fazer dupla com Convidado".
// Quando o convidado aceita, vira uma Dupla e o convite é apagado.
public class ConviteDupla
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }

    // Cada jogador só tem um convite enviado por vez
    public int ConvidanteCodigo { get; set; }
    public int ConvidadoCodigo { get; set; }

    public DateTime DataCriacao { get; set; }

    public Campeonato Campeonato { get; set; } = null!;
    public Jogador Convidante { get; set; } = null!;
    public Jogador Convidado { get; set; } = null!;
}
