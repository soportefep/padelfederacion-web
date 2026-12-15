using System.Globalization;
using System.Text.Json;
using FEP.Web.Api;

namespace FEP.Web.Buscadores;

/// <summary>Jugadores encontrados en un ranking, con su puesto.</summary>
public sealed record ResultadoRanking(RankingDto Ranking, IReadOnlyList<PuestoRankingDto> Puestos);

/// <summary>
/// «Buscar jugador/a» del bloque Rankings de la portada: busca en todos los rankings de la FEP a la vez (la web actual
/// obligaba a elegir antes el ranking). Un número busca por licencia; un texto, por nombre (todas las palabras).
/// Es UNA llamada a la API (<c>rankings/0/buscar</c>), que lee todas las clasificaciones en una consulta; antes eran 34
/// llamadas a la vez, que saturaban la BD y pasaban del tiempo máximo. Va por el cliente con más tiempo de espera,
/// porque recorre todos los rankings. Las búsquedas no se guardan en caché.
/// </summary>
public sealed class BuscadorRanking(IHttpClientFactory clientes, ILogger<BuscadorRanking> log)
{
    /// <summary>Rankings con algún resultado, en el orden de la API; <c>null</c> si la API no responde.</summary>
    public async Task<IReadOnlyList<ResultadoRanking>?> BuscarAsync(string consulta, CancellationToken ct)
    {
        var q = consulta.Trim();
        int? licencia = int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l > 0 ? l : null;
        try
        {
            var api = new ClienteFepApi(clientes.CreateClient(ClienteFepApi.Lento));
            var encontrados = await api.BuscarEnRankingsAsync(0, licencia is null ? q : null, licencia, ct).ConfigureAwait(false);
            return [.. encontrados.Where(e => e.Puestos.Count > 0).Select(e => new ResultadoRanking(e.Ranking, e.Puestos))];
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido a la búsqueda en el ranking.");
            return null;
        }
    }
}
