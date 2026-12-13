namespace Campeonatos.web.Services;

public static class TelefoneFormatador
{
    // "11987654321" -> "(11) 98765-4321" | "1133334444" -> "(11) 3333-4444"
    public static string Formatar(string? telefone)
    {
        var n = CpfValidador.SomenteNumeros(telefone);
        return n.Length switch
        {
            11 => $"({n[..2]}) {n[2..7]}-{n[7..]}",
            10 => $"({n[..2]}) {n[2..6]}-{n[6..]}",
            _ => telefone ?? string.Empty
        };
    }

    // Link que abre a conversa no WhatsApp (código do Brasil = 55)
    public static string LinkWhatsApp(string? telefone) =>
        $"https://wa.me/55{CpfValidador.SomenteNumeros(telefone)}";
}
