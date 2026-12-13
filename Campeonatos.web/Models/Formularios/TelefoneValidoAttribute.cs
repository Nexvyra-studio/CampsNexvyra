using System.ComponentModel.DataAnnotations;
using Campeonatos.web.Services;

namespace Campeonatos.web.Models.Formularios;

// Telefone brasileiro com DDD: 10 dígitos (fixo) ou 11 (celular)
// Ex: (11) 98765-4321 ou 11987654321
public class TelefoneValidoAttribute : ValidationAttribute
{
    public TelefoneValidoAttribute()
    {
        ErrorMessage = "Telefone inválido. Informe com DDD, ex: (11) 98765-4321.";
    }

    public override bool IsValid(object? value)
    {
        // Campo vazio é responsabilidade do [Required]
        if (value is not string texto || string.IsNullOrWhiteSpace(texto))
            return true;

        var numeros = CpfValidador.SomenteNumeros(texto);

        if (numeros.Length is not (10 or 11))
            return false;

        // DDD não começa com 0
        if (numeros[0] == '0')
            return false;

        // Celular (11 dígitos) começa com 9 depois do DDD
        if (numeros.Length == 11 && numeros[2] != '9')
            return false;

        // Fixo (10 dígitos) começa com 2, 3, 4 ou 5 depois do DDD
        if (numeros.Length == 10 && numeros[2] is < '2' or > '5')
            return false;

        return true;
    }
}
