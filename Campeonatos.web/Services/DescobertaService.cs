using Campeonatos.web.Data;
using Campeonatos.web.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace Campeonatos.web.Services;

// Um cartão da página "Campeonatos por perto"
public record CampeonatoProximo(
    string Nome,
    string Slug,
    Modalidade Modalidade,
    DateOnly? Data,
    DateOnly? LimiteInscricao,
    string Cidade,
    string Uf,
    string? Local,
    string Organizador,
    int Inscritos,
    double? DistanciaKm);

// O que a pessoa pediu na busca
public class FiltroDescoberta
{
    public string? Uf { get; set; }
    public string? Cidade { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    // 0 = sem limite
    public int RaioKm { get; set; }

    public bool PorLocalizacao => Latitude is not null && Longitude is not null;
}

public class DescobertaService
{
    private const int MaximoResultados = 100;

    private readonly IDbContextFactory<CampeonatoContext> _dbFactory;

    public DescobertaService(IDbContextFactory<CampeonatoContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    // Aparecem todos os campeonatos com inscrição aberta (mesma regra do link público)
    // que já têm cidade definida.
    public async Task<List<CampeonatoProximo>> BuscarAsync(FiltroDescoberta filtro)
    {
        var hoje = Relogio.Hoje;

        await using var db = await _dbFactory.CreateDbContextAsync();
        var abertos = await db.Campeonatos
            .AsNoTracking()
            .Where(c => c.Status == StatusCampeonato.Inscricoes
                        && (c.DataLimiteInscricao == null || c.DataLimiteInscricao >= hoje)
                        && c.Cidade != null && c.Uf != null)
            .Select(c => new
            {
                c.Nome,
                c.Slug,
                c.Modalidade,
                c.DataCampeonato,
                c.DataLimiteInscricao,
                Cidade = c.Cidade!,
                Uf = c.Uf!,
                c.Local,
                c.Latitude,
                c.Longitude,
                Organizador = c.Organizador.Nome,
                Inscritos = c.Jogadores.Count()
            })
            .ToListAsync();

        // Poucos campeonatos abertos ao mesmo tempo: dá para filtrar e calcular a distância aqui
        var resultado = abertos.Select(c => new CampeonatoProximo(
            c.Nome, c.Slug, c.Modalidade, c.DataCampeonato, c.DataLimiteInscricao,
            c.Cidade, c.Uf, c.Local, c.Organizador, c.Inscritos,
            filtro.PorLocalizacao && c.Latitude is not null && c.Longitude is not null
                ? MunicipioService.DistanciaKm(filtro.Latitude!.Value, filtro.Longitude!.Value, (double)c.Latitude, (double)c.Longitude)
                : null));

        if (filtro.PorLocalizacao)
        {
            resultado = resultado
                .Where(c => c.DistanciaKm is not null && (filtro.RaioKm <= 0 || c.DistanciaKm <= filtro.RaioKm))
                .OrderBy(c => c.DistanciaKm)
                .ThenBy(c => c.Data);
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(filtro.Uf))
                resultado = resultado.Where(c => c.Uf == filtro.Uf);

            if (!string.IsNullOrWhiteSpace(filtro.Cidade))
            {
                // "sao jose" acha "São José dos Campos"
                var procurado = SlugGerador.Gerar(filtro.Cidade);
                resultado = resultado.Where(c => SlugGerador.Gerar(c.Cidade).Contains(procurado));
            }

            resultado = resultado.OrderBy(c => c.Data).ThenBy(c => c.Nome);
        }

        return resultado.Take(MaximoResultados).ToList();
    }
}
