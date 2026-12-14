using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Services;

namespace Campeonatos.web.Models.Formularios;

// Nome e sobrenome: pelo menos 2 nomes (regra em NomeCurto.Completo)
public class NomeCompletoAttribute : ValidationAttribute
{
    public NomeCompletoAttribute()
    {
        ErrorMessage = "Informe nome e sobrenome. Ex.: Gabriel da Silva";
    }

    public override bool IsValid(object? value)
    {
        // Campo vazio é responsabilidade do [Required]
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
            return true;

        return NomeCurto.Completo(texto);
    }
}
