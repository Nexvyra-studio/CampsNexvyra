using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

public class CadastroFormulario
{
    [Required(ErrorMessage = "Informe seu nome completo.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    [NomeCompleto]
    public string Nome { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o e-mail.")]
    [EmailAddress(ErrorMessage = "E-mail inválido.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o CPF.")]
    [CpfValido]
    public string Cpf { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o telefone.")]
    [TelefoneValido]
    public string Telefone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe a data de nascimento.")]
    public DateOnly? DataNascimento { get; set; }

    [Required(ErrorMessage = "Crie uma senha.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "A senha deve ter pelo menos 8 caracteres.")]
    public string Senha { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repita a senha.")]
    [Compare(nameof(Senha), ErrorMessage = "As senhas não são iguais.")]
    public string ConfirmarSenha { get; set; } = string.Empty;
}
