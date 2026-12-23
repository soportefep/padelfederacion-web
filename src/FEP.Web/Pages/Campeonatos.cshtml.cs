using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Campeonatos de una temporada (antes <c>Campeonatos.asp</c>): inscripción abierta, próximos y en juego, y ya jugados
/// (ver <see cref="CampeonatosPagina"/>). Los filtros de tipo y categoría van en el navegador.
/// </summary>
public sealed class CampeonatosModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Temporada pedida (<c>?anio=</c>; la web antigua usaba <c>?ano=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true, Name = "ano")] public int? Ano { get; set; }

    /// <summary>Los campeonatos, o <c>null</c> si la API no responde.</summary>
    public CampeonatosPagina? Pagina { get; private set; }

    public int AnioMostrado { get; private set; }

    public int AnioEnCurso { get; private set; }

    /// <summary>Sin pedir temporada, se ha abierto una posterior a la del año porque es la que tiene la inscripción abierta.</summary>
    public bool Adelantada { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora;
        // Las temporadas son las del calendario (la API no da los años de los torneos), más la actual.
        // La siguiente también, si ya tiene torneos aunque su calendario no esté publicado.
        AnioEnCurso = ahora.Year;
        var siguiente = await contenido.TorneosAsync(ahora.Year + 1, ct) is { Count: > 0 } ? new[] { ahora.Year + 1 } : [];
        var anios = (await contenido.AniosAsync(ct) ?? []).Append(ahora.Year).Concat(siguiente).Distinct().OrderDescending().ToList();
        var pedido = Anio ?? Ano;
        AnioMostrado = pedido is { } p && anios.Contains(p) ? p : await PorDefectoAsync(ahora, siguiente, ct);
        Adelantada = AnioMostrado > ahora.Year && AnioMostrado != pedido;

        if (await contenido.TorneosAsync(AnioMostrado, ct) is { } torneos)
        {
            var pagina = CampeonatosPagina.Construir(AnioMostrado, anios, torneos, ahora.DateTime);
            Pagina = pagina with { Proximos = await Task.WhenAll(pagina.Proximos.Select(t => ConPrimerPartidoAsync(t, ahora, ct))) };
        }
    }

    /// <summary>
    /// La temporada que se abre sin pedir ninguna: la del año, salvo que no le quede ninguna inscripción abierta y la siguiente
    /// sí tenga (a final de año, los torneos a los que apuntarse ya son del que viene).
    /// </summary>
    private async Task<int> PorDefectoAsync(DateTimeOffset ahora, int[] siguiente, CancellationToken ct)
    {
        foreach (var anio in siguiente.Prepend(ahora.Year))
        {
            if (await contenido.TorneosAsync(anio, ct) is { } torneos
                && CampeonatosPagina.Construir(anio, [], torneos, ahora.DateTime).Abiertos.Count > 0)
            {
                return anio;
            }
        }
        return ahora.Year;
    }

    /// <summary>
    /// Los que están en juego por fechas: la hora del primer partido, de sus horarios visibles. «En juego» solo sale desde
    /// esa hora; si la API no da los cuadros o aún no hay horarios, no sale.
    /// </summary>
    private async Task<TorneoTarjeta> ConPrimerPartidoAsync(TorneoTarjeta t, DateTimeOffset ahora, CancellationToken ct)
    {
        if (t.Estado != "en-juego")
        {
            return t;
        }
        var (cuadros, _) = await contenido.CuadrosAsync(t.Id, ct);
        if (FEP.Web.Portada.EventoWeb.PrimerPartidoDe(cuadros, ContenidoCompeticion.Madrid) is not { } primero)
        {
            return t;
        }
        var desde = DateTimeOffset.Parse(primero, System.Globalization.CultureInfo.InvariantCulture);
        return t with { PrimerPartido = primero, Empezado = desde <= ahora };
    }
}
