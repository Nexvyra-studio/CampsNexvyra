namespace Campeonatos.web.Models;

public class Dupla
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }
    public int Jogador1Codigo { get; set; }
    public int Jogador2Codigo { get; set; }

    // Nulo até o sorteio/definição das chaves
    public int? ChaveCodigo { get; set; }

    public Campeonato Campeonato { get; set; } = null!;
    public Jogador Jogador1 { get; set; } = null!;
    public Jogador Jogador2 { get; set; } = null!;
    public Chave? Chave { get; set; }
}
