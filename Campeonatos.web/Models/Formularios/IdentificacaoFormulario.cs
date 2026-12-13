using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

// Como o participante se identifica na página de duplas
public class IdentificacaoFormulario
{
    [Required(ErrorMessage = "Informe o CPF.")]
    [CpfValido]
    public string Cpf { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe os 4 últimos dígitos.")]
    [RegularExpression(@"^\d{4}$", ErrorMessage = "Digite só os 4 últimos números do telefone.")]
    public string FinalTelefone { get; set; } = string.Empty;
}
