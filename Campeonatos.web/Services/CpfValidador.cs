namespace Campeonatos.web.Services;

public static class CpfValidador
{
    // "529.982.247-25" -> "52998224725"
    public static string SomenteNumeros(string? texto)
    {
        if (string.IsNullOrEmpty(texto))
            return string.Empty;

        return new string(texto.Where(char.IsDigit).ToArray());
    }

    public static bool Validar(string? cpf)
    {
        var numeros = SomenteNumeros(cpf);

        if (numeros.Length != 11)
            return false;

        // 000.000.000-00, 111.111.111-11... passam no cálculo, mas são inválidos
        if (numeros.Distinct().Count() == 1)
            return false;

        // 1º dígito: 9 primeiros números com pesos 10, 9, 8 ... 2
        var digito1 = CalcularDigito(numeros, 9);
        if (numeros[9] - '0' != digito1)
            return false;

        // 2º dígito: 10 primeiros números com pesos 11, 10, 9 ... 2
        var digito2 = CalcularDigito(numeros, 10);
        return numeros[10] - '0' == digito2;
    }

    // "123.456.789-09" para mostrar na tela
    public static string Formatar(string? cpf)
    {
        var n = SomenteNumeros(cpf);
        return n.Length == 11
            ? $"{n[..3]}.{n[3..6]}.{n[6..9]}-{n[9..]}"
            : cpf ?? string.Empty;
    }

    private static int CalcularDigito(string numeros, int quantidade)
    {
        var soma = 0;
        var peso = quantidade + 1;   // 10 para o 1º dígito, 11 para o 2º

        for (var i = 0; i < quantidade; i++)
        {
            soma += (numeros[i] - '0') * peso;
            peso--;
        }

        var resto = soma % 11;

        // Resto 0 ou 1 -> dígito 0. Resto 2 a 10 -> 11 - resto
        return resto < 2 ? 0 : 11 - resto;
    }
}
