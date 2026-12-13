namespace Campeonatos.web.Services;

public static class TextoLocal
{
    // Campo "Local" do campeonato: opcional, até 150 caracteres (tamanho da coluna)
    public static string? Limpar(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
            return null;

        var limpo = texto.Trim();
        return limpo.Length > 150 ? limpo[..150] : limpo;
    }
}
