using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Calculadora de puntos del ranking de menores: los torneos de la temporada, de los calendarios de la API, y las cuentas en
/// el navegador (menores.js). Lo que añade cada familia se guarda solo en su dispositivo.
/// </summary>
public sealed class CalculadoraMenoresModel(ContenidoCompeticion contenido) : PageModel
{
    internal PruebasMenores Datos { get; private set; } = null!;

    public async Task OnGetAsync(CancellationToken ct) =>
        Datos = await contenido.PruebasMenoresAsync(TemporadaMenores.Vigente(contenido.Ahora.Year), territoriales: true, ct);
}
