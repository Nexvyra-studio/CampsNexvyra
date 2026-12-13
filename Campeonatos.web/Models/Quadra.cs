namespace Campeonatos.web.Models;

public class Quadra
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }

    // Ex: "Quadra 1"
    public string Nome { get; set; } = string.Empty;

    // false = deixou de ser usada (ex.: mata-mata passou para menos quadras).
    // Não recebe jogos nem aparece para juiz/telão, mas o histórico dela continua.
    public bool Ativa { get; set; } = true;

    public Campeonato Campeonato { get; set; } = null!;
    public ICollection<Partida> Partidas { get; set; } = new List<Partida>();
}
