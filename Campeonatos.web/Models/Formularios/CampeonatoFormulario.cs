using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Models.Enums;

namespace Campeonatos.web.Models.Formularios;

// Dados que o professor preenche na tela. Separado da classe Campeonato
// para a tela não conseguir mexer em campos como Status ou OrganizadorCodigo.
public class CampeonatoFormulario
{
    [Required(ErrorMessage = "Informe o nome do campeonato.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    public Modalidade Modalidade { get; set; } = Modalidade.Areia;

    [Required(ErrorMessage = "Escolha o estado.")]
    public string? Uf { get; set; }

    [Required(ErrorMessage = "Escolha a cidade.")]
    public string? Cidade { get; set; }

    [StringLength(150, ErrorMessage = "O local deve ter até 150 caracteres.")]
    public string? Local { get; set; }

    // Arena onde acontece (opcional; tem que ser da mesma cidade)
    public int? ArenaCodigo { get; set; }

    [Range(3, 10, ErrorMessage = "Cada chave deve ter entre 3 e 10 duplas.")]
    public int DuplasPorChave { get; set; } = 4;

    [Range(1, 10, ErrorMessage = "Informe quantas duplas se classificam por chave.")]
    public int ClassificadosPorChave { get; set; } = 2;

    [Required(ErrorMessage = "Informe a data do campeonato.")]
    public DateOnly? DataCampeonato { get; set; }

    [Required(ErrorMessage = "Informe até quando vão as inscrições.")]
    public DateOnly? DataLimiteInscricao { get; set; }

    // 1 = só o campeão, 2 = 1º e 2º, 3 = 1º, 2º e 3º
    [Range(1, 3, ErrorMessage = "Escolha a premiação.")]
    public int LugaresPremiados { get; set; } = 3;

    // 3º lugar: jogo entre os perdedores da semifinal (true) ou os dois em 3º (false)
    public bool DisputaTerceiro { get; set; } = true;

    // Pódios: 1 = um só (como sempre foi) | 2 = Ouro e Prata | 3 = Ouro, Prata e Bronze
    [Range(1, 3, ErrorMessage = "Escolha quantos pódios.")]
    public int Divisoes { get; set; } = 1;
}
