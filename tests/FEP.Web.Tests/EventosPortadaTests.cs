using FEP.Web.Api;
using FEP.Web.Portada;

namespace FEP.Web.Tests;

/// <summary>Agenda FEP · Eventos de la portada, desde la API.</summary>
public sealed class EventosPortadaTests
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    private static async Task<string> PortadaAsync(FabricaWeb web)
    {
        using var cliente = web.CreateClient();
        return await cliente.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    /// <summary>Solo el bloque de eventos (la maqueta repite campeonatos en otros bloques).</summary>
    private static string Bloque(string html)
    {
        var inicio = html.IndexOf("id=\"evList\"", StringComparison.Ordinal);
        var fin = html.IndexOf("id=\"evEmpty\"", inicio, StringComparison.Ordinal);
        return html[inicio..fin];
    }

    [Fact]
    public async Task Con_la_API_los_carteles_son_los_torneos_de_la_FEP()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var bloque = Bloque(await PortadaAsync(web));

        Assert.Contains("<a class=\"evc c-sil\" data-cat=\"sil\" data-start=\"2026-12-11T09:00:00+01:00\" data-end=\"2026-12-13T21:00:00+01:00\" data-insc-fin=\"2026-12-02T12:00:00+01:00\" href=\"torneo?id=31320\">",
            bloque, StringComparison.Ordinal);
        Assert.Contains("src=\"https://www.padelfederacion.es/Paginas/Torneos/2026/cartel%20silla.jpg\"", bloque, StringComparison.Ordinal);
        Assert.Contains("<b>11–13</b><small>Dic</small>", bloque, StringComparison.Ordinal);
        Assert.Contains("<span class=\"tag\">En silla</span><b>Cto. España en Silla de prueba</b><small>Arroyomolinos · Club de prueba</small>",
            bloque, StringComparison.Ordinal);
        // Liga por equipos: también su ficha en la web nueva; sin cartel, el logo; sin grupo, sin etiqueta (solo en «Todos»).
        Assert.Contains("data-cat=\"\"", bloque, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=28677\"", bloque, StringComparison.Ordinal);
        Assert.DoesNotContain("Camp_Equipos.asp", bloque, StringComparison.Ordinal);
        Assert.Contains(EventoWeb.CartelPorDefecto, bloque, StringComparison.Ordinal);
        // Los carteles escritos a mano en la maqueta no salen.
        Assert.DoesNotContain("Fekoor", bloque, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_API_los_carteles_son_los_de_la_maqueta()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        var bloque = Bloque(await PortadaAsync(web));

        Assert.Contains("X Open Nacional PSR Fekoor Bizkaia", bloque, StringComparison.Ordinal);
    }

    [Fact]
    public void Salen_todos_los_proximos_y_los_ultimos_terminados()
    {
        var hoy = new DateOnly(2026, 12, 2);
        var torneos = Enumerable.Range(1, 6)
            .Select(i => new TorneoResumenDto(i, $"Terminado {i}", hoy.AddDays(-10 * i), hoy.AddDays(-10 * i + 2), null, null))
            .Append(new TorneoResumenDto(10, "En juego", hoy.AddDays(-1), hoy.AddDays(1), null, null))
            .Append(new TorneoResumenDto(11, "Próximo", hoy.AddDays(5), null, null, null))
            .Append(new TorneoResumenDto(12, "Sin fecha", null, null, null, null));

        var eventos = EventoWeb.Construir(torneos, hoy, Madrid);

        Assert.Equal(["En juego", "Próximo", "Terminado 1", "Terminado 2", "Terminado 3", "Terminado 4"], eventos.Select(e => e.Nombre));
    }

    [Fact]
    public void Los_codigos_HTML_del_nombre_se_convierten_y_sin_cartel_se_marca_para_el_logo()
    {
        var evento = EventoWeb.Construir(
            [new TorneoResumenDto(1, "EN SILLA &#128104;&#8205;&#129469; ", new DateOnly(2026, 12, 11), null, null, null)],
            new DateOnly(2026, 12, 1), Madrid)[0];

        Assert.Equal("EN SILLA 👨‍🦽", evento.Nombre);
        Assert.True(evento.SinCartel);
    }

    [Theory]
    [InlineData("2026-12-11", "2026-12-13", "11–13", "Dic")]
    [InlineData("2026-11-28", "2026-12-02", "28–2", "Nov–Dic")]
    [InlineData("2026-12-11", "2026-12-11", "11", "Dic")]
    public void Las_fechas_del_cartel_se_escriben_como_en_la_maqueta(string inicio, string fin, string dias, string mes)
    {
        var evento = EventoWeb.Construir(
            [new TorneoResumenDto(1, "T", DateOnly.Parse(inicio), DateOnly.Parse(fin), null, null)], new DateOnly(2026, 1, 1), Madrid)[0];

        Assert.Equal((dias, mes), (evento.Dias, evento.Mes));
    }

    [Fact]
    public void La_cuenta_atras_va_al_primer_partido_solo_con_los_horarios_visibles()
    {
        static PartidoDto Partido(DateTimeOffset? h) => new(1, 1, null, null, null, null, h, null, null, null, null);
        static CuadroDto Cuadro(params PartidoDto[] p) => new("ABS", "M", 1, null, "Cuadro", null, [new RondaDto(1, "Final", p)], null, null);

        Assert.Null(EventoWeb.PrimerPartidoDe(null, Madrid));
        Assert.Null(EventoWeb.PrimerPartidoDe([], Madrid));
        Assert.Null(EventoWeb.PrimerPartidoDe([Cuadro(Partido(null))], Madrid));   // sorteo hecho, horarios aún no visibles
        Assert.Equal("2026-12-11T16:45:00+01:00", EventoWeb.PrimerPartidoDe(
            [Cuadro(Partido(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(1)))),
             Cuadro(Partido(new DateTimeOffset(2026, 12, 11, 15, 45, 0, TimeSpan.Zero)), Partido(null))], Madrid));
    }
}
