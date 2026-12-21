using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Caching.Memory;

namespace FEP.Web.Pages;

/// <summary>
/// Clubes (o federaciones) preinscritos en un torneo por equipos, por comunidad. Sustituye a
/// Camp_Equipos_Clubes.asp?IdTorneo=… (que sigue funcionando como dirección). Solo nombre, fecha, número de equipos y si la
/// FEP ya les ha mandado el código para crear los equipos. Cinco minutos en caché.
/// </summary>
public sealed class ClubesPreinscritosModel(ClienteCertificados api, Competicion.ContenidoCompeticion contenido, IMemoryCache cache, ILogger<ClubesPreinscritosModel> log) : PageModel
{
    private static readonly TimeSpan Duracion = TimeSpan.FromMinutes(5);

    /// <summary>Clave en la caché de la lista de un torneo (al preinscribirse un club se borra, para que salga ya).</summary>
    internal static string ClaveCache(int torneo) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"comp-preinsc-{torneo}");

    /// <summary>El torneo (<c>IdPrueba</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Torneo { get; set; }

    /// <summary>El torneo en la dirección antigua (<c>?IdTorneo=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? IdTorneo { get; set; }

    public ClubesPreinscritosWeb? Datos { get; private set; }

    public bool ApiCaida { get; private set; }

    /// <summary>Cómo se llama dar de alta un club en este torneo (con o sin preinscripción).</summary>
    public Competicion.AltaClub Alta { get; private set; } = Competicion.AltaClub.ConPreinscripcion;

    /// <summary>
    /// Se puede hacer otra preinscripción del club (en plazo, como la ficha del torneo): una solicitud «Proceso no finalizado»
    /// no vale y el club tiene que hacer una nueva.
    /// </summary>
    public bool PuedePreinscribir { get; private set; }

    /// <summary>Torneo de menores: tercera columna con los equipos mixtos, como el ASP.</summary>
    public bool ConMixtos => string.Equals(Datos?.Modalidad, "MENORES", StringComparison.OrdinalIgnoreCase);

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        Torneo ??= IdTorneo;
        if (Torneo is not > 0)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return Page();
        }

        var clave = ClaveCache(Torneo.Value);
        if (cache.TryGetValue(clave, out ClubesPreinscritosWeb? guardado))
        {
            Datos = guardado;
        }
        else
        {
            try
            {
                Datos = await api.ClubesPreinscritosAsync(Torneo.Value, ct);
                cache.Set(clave, Datos, Duracion);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha respondido a los clubes preinscritos.");
                ApiCaida = true;
            }
        }

        if (Datos is not null)
        {
            var (torneo, _) = await contenido.TorneoAsync(Torneo.Value, ct);
            (PuedePreinscribir, _, Alta) = TorneoModel.PreinscripcionDe(torneo, contenido.Ahora.DateTime);
            PuedePreinscribir = PuedePreinscribir && torneo is not null && !Datos.PorFederacion && !Alta.DeFederaciones;
            if (!Datos.PorFederacion && Alta.DeFederaciones)
            {
                // La Copa: los equipos son de clubes (los da de alta su federación) y la lista es de clubes, no de federaciones.
                Alta = FEP.Web.Competicion.AltaClub.ConPreinscripcion;
            }
        }
        if (Datos is null && !ApiCaida)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
        }
        return Page();
    }
}
