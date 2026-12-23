using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Histórico de los torneos de empresas (antes <c>Empresas.asp</c>), por años. Ya no se organizan: solo se consultan, y cada
/// uno lleva a su ficha con los cuadros y resultados.
/// </summary>
public sealed class TorneosEmpresasModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Los torneos por año, del más reciente al más antiguo, o <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<IGrouping<int, TorneoTarjeta>>? Anios { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        if (await contenido.TorneosEmpresasAsync(ct) is { } torneos)
        {
            var ahora = contenido.Ahora;
            Anios = [.. CampeonatosPagina.Construir(ahora.Year, [], torneos, ahora.DateTime).Jugados.GroupBy(t => t.Inicio.Year).OrderByDescending(g => g.Key)];
        }
    }
}
