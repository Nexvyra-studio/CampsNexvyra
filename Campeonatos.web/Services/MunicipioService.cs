using System.Globalization;

namespace Campeonatos.web.Services;

public record Municipio(string Uf, string Nome, double Latitude, double Longitude);

// Lista de cidades do Brasil (IBGE) com a coordenada do centro de cada uma.
// Fica embutida no programa (Dados/municipios.csv), então não depende de internet nem de API paga.
// Fonte: github.com/kelvins/municipios-brasileiros (licença MIT).
public class MunicipioService
{
    private readonly Dictionary<string, List<Municipio>> _porUf;

    public MunicipioService()
    {
        var assembly = typeof(MunicipioService).Assembly;
        var recurso = assembly.GetManifestResourceNames().Single(n => n.EndsWith("municipios.csv"));

        using var stream = assembly.GetManifestResourceStream(recurso)!;
        using var leitor = new StreamReader(stream);

        var lista = new List<Municipio>();
        leitor.ReadLine(); // cabeçalho
        while (leitor.ReadLine() is { } linha)
        {
            var partes = linha.Split(';');
            if (partes.Length < 4)
                continue;

            lista.Add(new Municipio(
                partes[0],
                partes[1],
                double.Parse(partes[2], CultureInfo.InvariantCulture),
                double.Parse(partes[3], CultureInfo.InvariantCulture)));
        }

        _porUf = lista
            .GroupBy(m => m.Uf)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.Nome, StringComparer.Create(new CultureInfo("pt-BR"), true)).ToList());

        Ufs = _porUf.Keys.OrderBy(u => u).ToList();
    }

    public IReadOnlyList<string> Ufs { get; }

    public IReadOnlyList<Municipio> DaUf(string? uf) =>
        uf is not null && _porUf.TryGetValue(uf, out var lista) ? lista : Array.Empty<Municipio>();

    // Acha a cidade ignorando maiúsculas e acentos ("sao paulo" acha "São Paulo")
    public Municipio? Encontrar(string? uf, string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            return null;

        var procurado = SlugGerador.Gerar(nome);
        return DaUf(uf).FirstOrDefault(m => SlugGerador.Gerar(m.Nome) == procurado);
    }

    // Distância em km entre dois pontos (fórmula de Haversine)
    public static double DistanciaKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double raioTerra = 6371;
        double Rad(double graus) => graus * Math.PI / 180;

        var dLat = Rad(lat2 - lat1);
        var dLon = Rad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
              + Math.Cos(Rad(lat1)) * Math.Cos(Rad(lat2)) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return raioTerra * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
    }
}
