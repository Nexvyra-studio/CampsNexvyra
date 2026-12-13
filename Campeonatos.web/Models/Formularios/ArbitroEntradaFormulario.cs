using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

public class ArbitroEntradaFormulario
{
    [Required(ErrorMessage = "Informe o código da quadra.")]
    [RegularExpression(@"^\d{6}$", ErrorMessage = "O código tem 6 números.")]
    public string Codigo { get; set; } = string.Empty;
}
