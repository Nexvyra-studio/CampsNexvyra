using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

public class CompletarNomeFormulario
{
    [Required(ErrorMessage = "Informe seu nome completo.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    [NomeCompleto]
    public string Nome { get; set; } = string.Empty;
}
