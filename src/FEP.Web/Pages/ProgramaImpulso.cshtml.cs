using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Programa Impulso (antes <c>Impulso.asp</c>): los documentos del circuito y sus torneos por años. Solo se consulta: casi todos
/// los gestiona su federación autonómica u organizador, y la tarjeta lleva a su página.
/// </summary>
public sealed class ProgramaImpulsoModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Año de los documentos. Al publicar los de otro año se cambian este número y las dos direcciones de abajo.</summary>
    public const int AnioDocumentos = 2026;

    public const string Informacion = "https://www.padelfederacion.es/refs/docs/Programa-Impulso-2026%2015-01-26.pdf";

    public const string Calendario = "https://www.padelfederacion.es/refs/docs/CALENDARIO-IMPULSO-2026.pdf";

    /// <summary>Los torneos por año, del más reciente al más antiguo, o <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<IGrouping<int, TorneoTarjeta>>? Anios { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (await contenido.TorneosImpulsoAsync(ct) is { } torneos)
        {
            var ahora = contenido.Ahora;
            var p = CampeonatosPagina.Construir(ahora.Year, [], torneos, ahora.DateTime);
            Anios = [.. p.Abiertos.Concat(p.Proximos).Concat(p.Jugados).OrderByDescending(t => t.Inicio)
                .GroupBy(t => t.Inicio.Year).OrderByDescending(g => g.Key)];
        }
    }
}
