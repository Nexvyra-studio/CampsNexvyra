namespace Campeonatos.web.Services;

// Data e hora sempre no horário de Brasília, mesmo que o servidor
// (hospedagem) esteja em outro fuso horário.
public static class Relogio
{
    private static readonly TimeZoneInfo Brasilia =
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    public static DateTime Agora =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Brasilia);

    public static DateOnly Hoje => DateOnly.FromDateTime(Agora);
}
