using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Circuito de menores (antes circuitomenores.padelfederacion.es): qué es, los torneos de cada temporada (en su ficha están
/// los inscritos, los cuadros y los campeones, que sustituyen al «Historial deportivo»), las galerías y los documentos.
/// </summary>
public sealed class CircuitoMenoresModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Primera temporada que tenía la web del circuito.</summary>
    public const int PrimerAnio = 2013;

    /// <summary>Temporada pedida (<c>?anio=</c>; la web del circuito usaba <c>?ano=</c>).</summary>
    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true, Name = "ano")] public int? Ano { get; set; }

    public int AnioMostrado { get; private set; }

    public IReadOnlyList<int> Anios { get; private set; } = [];

    /// <summary>Los torneos de menores de la temporada, primero los abiertos; <c>null</c> si la API no responde.</summary>
    public IReadOnlyList<TorneoTarjeta>? Torneos { get; private set; }

    /// <summary>Las pruebas nacionales de la temporada, si tiene normas propias (desde 2027); <c>null</c> en las anteriores.</summary>
    internal PruebasMenores? Datos { get; private set; }

    /// <summary>El siguiente cierre de inscripción de un nacional.</summary>
    internal PruebaMenores? ProximoCierre { get; private set; }

    /// <summary>Últimas galerías de menores; vacía si no hay o la API no responde.</summary>
    public IReadOnlyList<GaleriaDto> Galerias { get; private set; } = [];

    /// <summary>Últimas noticias del circuito; vacía si no hay o la API no responde.</summary>
    public IReadOnlyList<TarjetaListado> Noticias { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        var ahora = contenido.Ahora;
        // Como la web del circuito, la temporada más alta que tenga torneos de menores.
        // Basta con que estén en el calendario: las fichas se publican más tarde.
        var ultimo = await DeMenoresAsync(ahora.Year + 1, ahora.DateTime, ct) is { Count: > 0 } || await NacionalesAsync(ahora.Year + 1, ct) is { Nacionales.Count: > 0 }
            ? ahora.Year + 1 : ahora.Year;
        Anios = [.. Enumerable.Range(PrimerAnio, ultimo - PrimerAnio + 1).Reverse()];
        AnioMostrado = (Anio ?? Ano) is { } p && Anios.Contains(p) ? p : ultimo;
        Torneos = await DeMenoresAsync(AnioMostrado, ahora.DateTime, ct);
        Datos = await NacionalesAsync(AnioMostrado, ct);
        if ((Anio ?? Ano) is null && ultimo == ahora.Year && Torneos is { Count: 0 } && Datos is not { Nacionales.Count: > 0 })
        {
            // En enero, hasta que se publiquen los primeros, la temporada anterior.
            AnioMostrado = ultimo - 1;
            Torneos = await DeMenoresAsync(AnioMostrado, ahora.DateTime, ct);
            Datos = null;
        }
        ProximoCierre = Datos?.ProximoCierre(ahora.DateTime);
        Galerias = (await contenido.GaleriasAsync(null, "menores", 1, 6, ct))?.Items ?? [];
        Noticias = [.. ((await contenido.NoticiasCircuitoAsync(3, ct))?.Items ?? []).Select(n => TarjetaListado.De(n, true))];
    }

    private async Task<PruebasMenores?> NacionalesAsync(int anio, CancellationToken ct) =>
        TemporadaMenores.De(anio) is { } norma ? await contenido.PruebasMenoresAsync(norma, territoriales: false, ct) : null;

    private async Task<IReadOnlyList<TorneoTarjeta>?> DeMenoresAsync(int anio, DateTime ahora, CancellationToken ct)
    {
        if (await contenido.TorneosAsync(anio, ct) is not { } torneos)
        {
            return null;
        }
        var p = CampeonatosPagina.Construir(anio, [], torneos, ahora);
        return [.. p.Abiertos.Concat(p.Proximos).Concat(p.Jugados).Where(t => t.Cat == "men")];
    }
}
