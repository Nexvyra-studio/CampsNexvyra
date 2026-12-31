using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models;

// Uma conta só para todo mundo. A mesma pessoa pode:
// - organizar campeonatos (Campeonato.OrganizadorCodigo aponta para ela)
// - jogar (as inscrições ficam em Jogador, ligadas por Jogador.UsuarioCodigo)
// - apitar (quando aceita o convite de juiz: tabela Arbitro)
public class Usuario
{
    public int Codigo { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;

    // Somente números, único no sistema
    public string Cpf { get; set; } = string.Empty;

    // Somente números, com DDD (10 ou 11 dígitos)
    public string Telefone { get; set; } = string.Empty;

    public DateOnly DataNascimento { get; set; }

    // Perfil (opcional; aparece para os outros: foto, nome, cidade, bio, Instagram)
    public string? Foto { get; set; }
    public string? Uf { get; set; }
    public string? Cidade { get; set; }
    public string? Bio { get; set; }
    public string? Instagram { get; set; }
    public string SenhaHash { get; set; } = string.Empty;
    public DateTime DataCadastro { get; set; } = DateTime.UtcNow;

    // Plano para organizar campeonatos
    public PlanoTipo PlanoAtivo { get; set; } = PlanoTipo.Gratuito;
    public DateTime? PlanoValidoAte { get; set; }

    // Preenchido somente no plano Avulso
    public int? CampeonatoPermitidoCodigo { get; set; }

    // Passo a passo de primeiro uso (desligado por enquanto)
    public SituacaoTutorial TutorialSituacao { get; set; } = SituacaoTutorial.Perguntar;
    public int? TutorialCampeonatoCodigo { get; set; }
    public int TutorialPasso { get; set; }

    public ICollection<Campeonato> Campeonatos { get; set; } = new List<Campeonato>();
    public ICollection<Jogador> Inscricoes { get; set; } = new List<Jogador>();

    // Idade numa data (usada para preencher Jogador.Idade na inscrição)
    public int IdadeEm(DateOnly data)
    {
        var idade = data.Year - DataNascimento.Year;
        if (DataNascimento > data.AddYears(-idade))
            idade--;
        return idade;
    }
}
