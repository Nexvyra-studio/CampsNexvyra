using System.Globalization;

namespace Campeonatos.web.Services;

// "agora", "5 min", "2 h", "3 d", "12 dez", "12 dez 2025" (datas do banco estão em UTC)
public static class TempoRelativo
{
    private static readonly CultureInfo Brasil = new("pt-BR");
    private static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static string De(DateTime utc)
    {
        var diferenca = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (diferenca.TotalMinutes < 1) return "agora";
        if (diferenca.TotalHours < 1) return $"{(int)diferenca.TotalMinutes} min";
        if (diferenca.TotalDays < 1) return $"{(int)diferenca.TotalHours} h";
        if (diferenca.TotalDays < 7) return $"{(int)diferenca.TotalDays} d";

        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Brasilia);
        var mes = local.ToString("MMM", Brasil).TrimEnd('.');
        return local.Year == Relogio.Agora.Year ? $"{local.Day} {mes}" : $"{local.Day} {mes} {local.Year}";
    }

    // 1284 -> "1.284" | 12500 -> "12,5 mil"
    public static string Numero(int n) => n switch
    {
        >= 1_000_000 => $"{n / 1_000_000.0:0.#} mi".Replace('.', ','),
        >= 10_000 => $"{n / 1_000.0:0.#} mil".Replace('.', ','),
        _ => n.ToString("N0", Brasil)
    };
}
