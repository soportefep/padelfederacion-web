using System.Globalization;
using FEP.Web.Buscadores;
using FEP.Web.Rankings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Estadísticas de un jugador o jugadora por su número de licencia (antes <c>Estadisticas.asp?id=</c> y, en silla de
/// ruedas, <c>Silla-Ruedas-Est?id=PS…</c>): sus rankings de la FEP con su puesto, los torneos que puntúan en cada uno y,
/// si la API los da, su ficha deportiva, sus partidos, su evolución en el ranking único y sus torneos por equipos.
/// La web actual también buscaba por DNI; aquí no, para no publicar a quién pertenece un DNI.
/// </summary>
public sealed class EstadisticasModel(ContenidoRankings contenido, LimiteBusquedas limite) : PageModel
{
    /// <summary>Licencia (admite el prefijo PS de los enlaces de silla de ruedas).</summary>
    [BindProperty(SupportsGet = true)] public string? Id { get; set; }

    public int? Licencia { get; private set; }

    public EstadisticasJugador? Datos { get; private set; }

    public string? Aviso { get; private set; }

    /// <summary>La API no responde.</summary>
    public bool SinApi { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var id = Id?.Trim() ?? "";
        if (id.StartsWith("PS", StringComparison.OrdinalIgnoreCase))
        {
            id = id[2..];
        }
        if (id.Length == 0)
        {
            return;
        }
        if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var licencia) || licencia < 1)
        {
            Aviso = "Escribe solo el número de licencia, sin letras.";
            return;
        }

        Licencia = licencia;
        if (!limite.Permitir(HttpContext))
        {
            Aviso = "Has consultado muchas estadísticas seguidas. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        Datos = await contenido.EstadisticasAsync(licencia, ct);
        SinApi = Datos is null;
        if (Datos is { Existe: false })
        {
            Aviso = "Este número de licencia no aparece en ningún ranking de la FEP. Revisa que esté bien escrito.";
        }
    }
}
