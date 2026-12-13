using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Services;

namespace Campeonatos.web.Models.Formularios;

// Uso: [CpfValido] em cima de uma propriedade string
public class CpfValidoAttribute : ValidationAttribute
{
    public CpfValidoAttribute()
    {
        ErrorMessage = "CPF inválido.";
    }

    public override bool IsValid(object? value)
    {
        // Campo vazio é responsabilidade do [Required]
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
            return true;

        return CpfValidador.Validar(texto);
    }
}
