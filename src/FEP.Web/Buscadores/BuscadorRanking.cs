using System.Globalization;
using System.Text.Json;
using FEP.Web.Api;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Buscadores;

/// <summary>Jugadores encontrados en un ranking, con su puesto.</summary>
public sealed record ResultadoRanking(RankingDto Ranking, IReadOnlyList<PuestoRankingDto> Puestos);

/// <summary>
/// «Buscar jugador/a» del bloque Rankings de la portada: busca en todos los rankings de la FEP a la vez (la web actual
/// obligaba a elegir antes el ranking). Un número busca por licencia; un texto, por nombre (todas las palabras).
/// La lista de rankings se guarda 5 minutos; las búsquedas no se guardan.
/// </summary>
public sealed class BuscadorRanking(ClienteFepApi api, IMemoryCache cache, ILogger<BuscadorRanking> log)
{
    private static readonly TimeSpan DuracionRankings = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Rankings con algún resultado, en el orden de la API; <c>null</c> si la API no responde.
    /// </summary>
    public async Task<IReadOnlyList<ResultadoRanking>?> BuscarAsync(string consulta, CancellationToken ct)
    {
        var q = consulta.Trim();
        int? licencia = int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l > 0 ? l : null;
        try
        {
            var rankings = await cache.GetOrCreateAsync("rankings-fep", e =>
            {
                e.AbsoluteExpirationRelativeToNow = DuracionRankings;
                return api.RankingsAsync(0, ct);
            }).ConfigureAwait(false) ?? [];

            var paginas = await Task.WhenAll(rankings.Select(r => api.BuscarEnRankingAsync(0, r.Tipo, licencia is null ? q : null, licencia, ct)))
                .ConfigureAwait(false);
            return [.. rankings.Zip(paginas)
                .Where(x => x.Second.Items.Count > 0)
                .Select(x => new ResultadoRanking(x.First, x.Second.Items))];
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la búsqueda en el ranking.");
            cache.Remove("rankings-fep");
            return null;
        }
    }
}
