using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

// Dados de um participante. Usado na página pública e no painel do professor.
public class InscricaoFormulario
{
    [Required(ErrorMessage = "Informe o nome completo.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    public string Nome { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a idade.")]
    [Range(5, 100, ErrorMessage = "Idade inválida.")]
    public int? Idade { get; set; }

    [Required(ErrorMessage = "Informe o CPF.")]
    [CpfValido]
    public string Cpf { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o telefone.")]
    [TelefoneValido]
    public string Telefone { get; set; } = string.Empty;
}
