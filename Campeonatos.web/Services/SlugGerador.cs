using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Campeonatos.web.Services;

public static class SlugGerador
{
    // "Torneio de Verão 2026!" -> "torneio-de-verao-2026"
    public static string Gerar(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return string.Empty;

        // Remove acentos: "ã" vira "a" + "~", e o "~" é descartado
        var normalizado = texto.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var semAcento = new StringBuilder();
        foreach (var c in normalizado)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                semAcento.Append(c);
        }

        var slug = semAcento.ToString().Normalize(NormalizationForm.FormC);
        slug = Regex.Replace(slug, @"[^a-z0-9\s-]", "");  // tira símbolos
        slug = Regex.Replace(slug, @"[\s-]+", "-");       // espaços viram hífen
        return slug.Trim('-');
    }
}
