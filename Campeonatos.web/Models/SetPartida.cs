namespace Campeonatos.web.Models;

public class SetPartida
{
    public int Codigo { get; set; }
    public int PartidaCodigo { get; set; }

    // 1, 2, 3...
    public int Numero { get; set; }

    public int PontosDuplaA { get; set; }
    public int PontosDuplaB { get; set; }

    public Partida Partida { get; set; } = null!;
}
