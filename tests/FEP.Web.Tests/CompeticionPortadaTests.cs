using FEP.Web.Portada;

namespace FEP.Web.Tests;

/// <summary>Calendario FEP e inscripciones abiertas de la portada, desde la API.</summary>
public sealed class CompeticionPortadaTests
{
    private static async Task<string> PortadaAsync(FabricaWeb web)
    {
        using var cliente = web.CreateClient();
        return await cliente.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    [Fact]
    public async Task Con_la_API_el_calendario_sale_de_la_API_con_su_grupo_y_el_cierre_de_la_inscripcion()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("window.FEP_CALENDARIO_API = [", html, StringComparison.Ordinal);
        Assert.Contains("\"cat\":\"sil\"", html, StringComparison.Ordinal);
        Assert.Contains("\"cierre\":\"2026-12-02T12:00:00\\u002B01:00\"", html, StringComparison.Ordinal);
        Assert.Contains("\"torneo?id=31320\"", html, StringComparison.Ordinal);   // la inscripción, a la ficha nueva
        // Varios grupos: sale con el primero. Sin grupo (Sub 23): no se pinta.
        Assert.Contains("Absoluta y Veteranos de prueba\",\"cat\":\"abs\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Prueba Sub 23", html, StringComparison.Ordinal);
        // Sin lista a mano de respaldo.
        Assert.DoesNotContain("assets/js/calendario.js", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_las_inscripciones_abiertas_salen_de_la_API()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("data-close=\"2026-12-02T12:00:00+01:00\"", html, StringComparison.Ordinal);
        Assert.Contains("<small>11–13 dic · Arroyomolinos · <span class=\"tag c-sil\">En silla</span></small><b>Cto. España en Silla de prueba</b>",
            html, StringComparison.Ordinal);
        // El campeonato escrito a mano en la maqueta no sale en el bloque (sí puede salir en Eventos, que sigue fijo).
        Assert.DoesNotContain("<small>11–13 dic · Arroyomolinos (Madrid)", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_API_el_calendario_queda_vacio_y_las_inscripciones_son_las_de_la_maqueta()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        var html = await PortadaAsync(web);

        Assert.DoesNotContain("window.FEP_CALENDARIO_API", html, StringComparison.Ordinal);
        Assert.DoesNotContain("calendario.js", html, StringComparison.Ordinal);
        Assert.Contains("<small>11–13 dic · Arroyomolinos (Madrid)", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(2026, 12, 2, 12, "2026-12-02T12:00:00+01:00")] // invierno
    [InlineData(2027, 7, 1, 9, "2027-07-01T09:00:00+02:00")]   // verano
    public void El_plazo_lleva_la_zona_de_Madrid_de_ese_dia(int a, int m, int d, int h, string esperado) =>
        Assert.Equal(esperado, CompeticionPortada.ConZona(new DateTime(a, m, d, h, 0, 0), ContenidoPortada.ZonaMadrid()));

    [Theory]
    [InlineData("2026-12-11", "2026-12-13", "11–13 dic")]
    [InlineData("2026-11-28", "2026-12-02", "28 nov – 2 dic")]
    [InlineData("2026-12-11", null, "11 dic")]
    public void Las_fechas_se_escriben_como_en_la_maqueta(string inicio, string? fin, string esperado) =>
        Assert.Equal(esperado, CompeticionPortada.Fechas(DateOnly.Parse(inicio), fin is null ? null : DateOnly.Parse(fin)));

    [Fact]
    public void Con_la_temporada_jugada_y_la_siguiente_publicada_solo_sale_la_siguiente()
    {
        static FEP.Web.Api.PruebaCalendarioDto P(int id, string ini, string fin) =>
            new(id, DateOnly.Parse(ini), DateOnly.Parse(fin), "Prueba", null, null, ["absoluto"]);
        FEP.Web.Api.PruebaCalendarioDto[] t2026 = [P(1, "2026-01-01", "2026-12-31"), P(2, "2026-12-11", "2026-12-13")];
        FEP.Web.Api.PruebaCalendarioDto[] t2027 = [P(3, "2027-01-15", "2027-01-17")];
        int[] Ids(string hoy, FEP.Web.Api.PruebaCalendarioDto[] siguiente) =>
            [.. CompeticionPortada.PruebasVigentes([t2026, siguiente], DateOnly.Parse(hoy)).Select(p => p.Id)];

        Assert.Equal([3], Ids("2026-12-14", t2027));        // la de todo el año sin fecha no cuenta
        Assert.Equal([1, 2, 3], Ids("2026-12-13", t2027));  // último día de la última prueba
        Assert.Equal([1, 2], Ids("2026-12-14", []));        // sin 2027 publicado, se queda 2026
    }

    [Theory]
    [InlineData("https://x.es/refs/docs/Calendario%20Tentativo%202027.pdf", 2027)]
    [InlineData("https://x.es/refs/docs/CALENDARIO%20NACIONAL%202026%20A%2013.10.26.pdf", 2026)]
    [InlineData("https://x.es/2025/calendario.pdf", 2026)]
    [InlineData(null, 2026)]
    public void El_pdf_del_calendario_es_del_anio_de_su_nombre(string? url, int esperado) =>
        Assert.Equal(esperado, FEP.Web.Competicion.CalendarioPagina.AnioDelPdf(url, 2026));
}
