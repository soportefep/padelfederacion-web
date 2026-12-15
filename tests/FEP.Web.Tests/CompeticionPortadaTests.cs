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
}
