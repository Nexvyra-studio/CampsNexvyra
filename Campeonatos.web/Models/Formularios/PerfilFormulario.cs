using System.ComponentModel.DataAnnotations;

namespace Campeonatos.web.Models.Formularios;

// O que a pessoa edita no próprio perfil. E-mail, CPF e nascimento NÃO entram (segurança).
public class PerfilFormulario
{
    [Required(ErrorMessage = "Informe seu nome completo.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "O nome deve ter entre 3 e 150 caracteres.")]
    [NomeCompleto]
    public string Nome { get; set; } = string.Empty;

    [Required(ErrorMessage = "Informe o telefone.")]
    [StringLength(20, ErrorMessage = "Telefone inválido.")]
    public string Telefone { get; set; } = string.Empty;

    public string? Uf { get; set; }
    public string? Cidade { get; set; }

    [StringLength(150, ErrorMessage = "A frase deve ter até 150 caracteres.")]
    public string? Bio { get; set; }

    [StringLength(60, ErrorMessage = "Instagram inválido.")]
    public string? Instagram { get; set; }

    // Foto nova (nome na pasta temp) e a que já está publicada
    public string? FotoNova { get; set; }
    public string? FotoAtual { get; set; }
    public bool RemoverFoto { get; set; }
}
