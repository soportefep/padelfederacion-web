using System.Globalization;
using FEP.Web.Buscadores;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Buscar jugador/a» en los rankings de la FEP (formulario del bloque Rankings de la portada): por nombre o por número
/// de licencia, en todos los rankings a la vez.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BuscarRankingModel(BuscadorRanking buscador, LimiteBusquedas limite) : PageModel
{
    /// <summary>Letras mínimas para buscar por nombre (las mismas que pide la API).</summary>
    internal const int MinimoLetras = 3;

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    public IReadOnlyList<ResultadoRanking>? Resultados { get; private set; }

    public string? Aviso { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var q = Q?.Trim() ?? "";
        if (q.Length == 0)
        {
            return;
        }

        var esLicencia = int.TryParse(q, NumberStyles.None, CultureInfo.InvariantCulture, out var l) && l > 0;
        var palabras = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (!esLicencia && (palabras.Sum(p => p.Length) < MinimoLetras || palabras.Length > 5))
        {
            Aviso = $"Escribe al menos {MinimoLetras} letras del nombre (hasta 5 palabras) o el número de licencia.";
            return;
        }

        if (!limite.Permitir(HttpContext))
        {
            Aviso = "Has hecho muchas búsquedas seguidas. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        Resultados = await buscador.BuscarAsync(q, ct);
        if (Resultados is null)
        {
            Aviso = "Los rankings no están disponibles ahora mismo. Prueba en unos minutos.";
        }
    }
}
