namespace Campeonatos.web.Models;

public class Jogador
{
    public int Codigo { get; set; }
    public int CampeonatoCodigo { get; set; }
    public string Nome { get; set; } = string.Empty;
    public int Idade { get; set; }

    // Somente números, único por campeonato
    public string Cpf { get; set; } = string.Empty;

    public string Telefone { get; set; } = string.Empty;

    // Conta de quem joga. Nulo quando o professor inscreveu alguém que não tem conta.
    public int? UsuarioCodigo { get; set; }

    public Campeonato Campeonato { get; set; } = null!;
    public Usuario? Usuario { get; set; }
}
