using System.Text.Json;

namespace FEP.Web.BuscoPareja;

/// <summary>Sección «Busco pareja» de la ficha de un torneo: solo en los de menores con la inscripción abierta.</summary>
public static partial class SeccionBuscoPareja
{
    /// <summary>
    /// Lista de «Busco pareja» del torneo si es de menores (<paramref name="cat"/> = men) y está abierto
    /// (<paramref name="estado"/> = abierta) y la API lo confirma; si no, o si la API falla, <c>null</c> (la ficha sale
    /// sin la sección).
    /// </summary>
    public static async Task<BuscoParejaTorneoWeb?> CargarAsync(HttpContext http, string? cat, string? estado, int idTorneo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (cat != "men" || estado != "abierta")
        {
            return null;
        }

        try
        {
            var lista = await http.RequestServices.GetRequiredService<ClienteBuscoPareja>().ListaAsync(idTorneo, ct).ConfigureAwait(false);
            return lista is { Abierto: true } ? lista : null;
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            NoDisponible(http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(SeccionBuscoPareja)), ex);
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "FEP.Api no ha respondido a «Busco pareja» en la ficha del torneo")]
    private static partial void NoDisponible(ILogger logger, Exception ex);
}
