namespace Campeonatos.web.Models;

public class Chave
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }

    // Ex: "Chave A"
    public string Nome { get; set; } = string.Empty;

    public Campeonato Campeonato { get; set; } = null!;
    public ICollection<Dupla> Duplas { get; set; } = new List<Dupla>();
    public ICollection<Partida> Partidas { get; set; } = new List<Partida>();
}
