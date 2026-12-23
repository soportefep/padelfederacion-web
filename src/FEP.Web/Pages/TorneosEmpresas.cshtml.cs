using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Histórico de los torneos de empresas (antes <c>Empresas.asp</c>), por años. Ya no se organizan: solo se consultan, y cada
/// uno lleva a su ficha con los cuadros y resultados. No está visible (23/12/2026): no sale en el menú ni en Campeonatos y su
/// dirección lleva a Campeonatos, salvo que <c>Competicion:VerTorneosEmpresas</c> sea <c>true</c> en la configuración.
/// </summary>
public sealed class TorneosEmpresasModel(ContenidoCompeticion contenido, IConfiguration config) : PageModel
{
    /// <summary>Si el histórico está visible en la web.</summary>
    public static bool Visible(IConfiguration config) => config.GetValue("Competicion:VerTorneosEmpresas", false);

    /// <summary>Los torneos por año, del más reciente al más antiguo, o <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<IGrouping<int, TorneoTarjeta>>? Anios { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        if (!Visible(config)) { return Redirect("/campeonatos"); }
        if (await contenido.TorneosEmpresasAsync(ct) is { } torneos)
        {
            var ahora = contenido.Ahora;
            Anios = [.. CampeonatosPagina.Construir(ahora.Year, [], torneos, ahora.DateTime).Jugados.GroupBy(t => t.Inicio.Year).OrderByDescending(g => g.Key)];
        }
        return Page();
    }
}
