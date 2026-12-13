namespace Campeonatos.web.Models;

// Juiz de um campeonato: um usuário que aceitou o convite do organizador
public class Arbitro
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }
    public int UsuarioCodigo { get; set; }
    public DateTime DataAceite { get; set; } = DateTime.UtcNow;

    // Tirado pelo organizador: não apita e não entra de novo pelo mesmo link
    // (o organizador pode devolver o acesso)
    public bool Removido { get; set; }

    public Campeonato Campeonato { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}
