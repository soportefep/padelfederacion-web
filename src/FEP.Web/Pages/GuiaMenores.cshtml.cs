using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Guía del circuito de menores para las familias: categorías, cómo se entra en un nacional, inscripción, Campeonato de
/// España, Máster, ranking y día del partido. El texto es de la temporada <see cref="Norma"/>; al cambiar de temporada hay que revisarlo.
/// </summary>
public sealed class GuiaMenoresModel(ContenidoCompeticion contenido) : PageModel
{
    internal TemporadaMenores Norma { get; private set; } = TemporadaMenores.Todas[0];

    /// <summary>Año de nacimiento que sale elegido.</summary>
    public const int EdadDeEjemplo = 13;

    /// <summary>Los torneos nacionales de menores del calendario de la FEP; <c>null</c> si no ha llegado.</summary>
    public CalendarioPagina? Calendario { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora.DateTime;
        Norma = TemporadaMenores.Vigente(ahora.Year);
        var torneos = contenido.TorneosAsync(Norma.Anio, ct);
        if (await contenido.CalendarioAsync(Norma.Anio, ct) is not { } cal)
        {
            return;
        }
        var deMenores = cal with { Pruebas = [.. cal.Pruebas.Where(p => p.Grupos?.Contains("menores", StringComparer.OrdinalIgnoreCase) == true)] };
        var pagina = CalendarioPagina.Construir(deMenores, [Norma.Anio], DateOnly.FromDateTime(ahora), await torneos, ahora);
        var nacionales = PruebasMenores.Construir(Norma, cal, null, await torneos).Nacionales;
        Calendario = pagina with
        {
            Meses = [.. pagina.Meses.Select(m => m with { Pruebas = [.. m.Pruebas.Select(f => f with { Plazo = Plazo(f, nacionales, ahora) })] })],
        };
    }

    /// <summary>«Inscripción hasta el 27 de enero, 12:00», mientras no ha cerrado ni sale ya la cuenta atrás.</summary>
    private static string? Plazo(PruebaFila f, IReadOnlyList<PruebaMenores> nacionales, DateTime ahora) =>
        f.Cierre is null && f.Estado == "proxima" && PruebasMenores.Nacional(f.Nombre) is { } clase
        && nacionales.FirstOrDefault(n => n.Tipo == clase.Tipo && n.Nombre == clase.Nombre && n.Inicio is { } i && Formato.Iso(i) == f.Inicio)?.Cierre is { } cierre
        && cierre > ahora
            ? $"Inscripción hasta el {cierre.ToString("d 'de' MMMM, HH:mm", Formato.Es)}"
            : null;
}
