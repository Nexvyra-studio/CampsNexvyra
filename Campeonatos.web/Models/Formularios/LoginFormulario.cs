using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

public class LoginFormulario
{
    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a senha.")]
    public string Senha { get; set; } = string.Empty;

    public bool ManterConectado { get; set; } = true;
}
