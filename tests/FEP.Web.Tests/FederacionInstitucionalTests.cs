using System.Net;
using FEP.Web.Federacion;

namespace FEP.Web.Tests;

/// <summary>Páginas institucionales de «La Federación»: órganos de gobierno, equipo FEP y transparencia.</summary>
public sealed class FederacionInstitucionalTests
{
    private static async Task<(HttpStatusCode Estado, string Html)> PedirAsync(string ruta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/organos-de-gobierno", "Órganos de gobierno", "vicepresidente.competicion@padelfederacion.es")]
    [InlineData("/Organos_De_Gobierno", "Órganos de gobierno", "Comité Técnico de Árbitros de Pádel (CTAP)")]
    [InlineData("/Organos_Gobierno.asp", "Órganos de gobierno", "Estamento de jueces-árbitros")]
    [InlineData("/equipo-fep", "Equipo FEP", "Dirección deportiva federativa")]
    [InlineData("/Equipo_FEP", "Equipo FEP", "Equipo de menores")]
    [InlineData("/transparencia", "Transparencia", "inscrita en el Registro de Federaciones Deportivas Españolas con el número <strong>61</strong>")]
    [InlineData("/Ley_De_Transparencia", "Transparencia", "Retribución anual bruta: 51.000 €")]
    [InlineData("/Ley_De_Transparencia.asp", "Transparencia", "297.626,79 €")]
    public async Task Responden_en_la_ruta_nueva_y_en_la_de_la_web_actual(string ruta, string titulo, string texto)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains($"<title>{titulo} · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains($"<h1 class=\"tt\" id=\"h-fd\"><b>{titulo}</b></h1>", html, StringComparison.Ordinal);
        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"page\">" + titulo + "</a>", html, StringComparison.Ordinal);
        Assert.Contains("assets/css/federacion.css", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_actas_enlazan_al_pdf_de_la_web_actual_con_los_espacios_escapados()
    {
        var (_, html) = await PedirAsync("/organos-de-gobierno");

        Assert.Contains("href=\"https://www.padelfederacion.es/refs/docs/Acta-AG-EXT-14032026.pdf\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/refs/docs/2023%20Acta%20Asamblea%20General%20ORD%2021102023.pdf\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/refs/docs/Resolucion-JD-num7-2026-SG.pdf\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"mailto:presidente@padelfederacion.es\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_menu_lleva_a_las_paginas_nuevas()
    {
        var (_, html) = await PedirAsync("/");

        Assert.Contains("<a href=\"organos-de-gobierno\">Órganos de gobierno</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"equipo-fep\">Equipo FEP</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"transparencia\">Transparencia</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Organos_De_Gobierno", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Ley_De_Transparencia", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/contacto")]
    [InlineData("/Contacto")]   // la dirección de la web actual
    public async Task El_contacto_tiene_los_correos_de_la_web_actual(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Contacto · FEP</title>", html, StringComparison.Ordinal);
        foreach (var buzon in new[] { "info", "competicion", "formacion", "comunicacion", "contabilidad", "secretariageneral", "tics", "denuncias" })
        {
            Assert.Contains($"href=\"mailto:{buzon}@padelfederacion.es\"", html, StringComparison.Ordinal);
        }
        Assert.Contains("href=\"tel:+34915103400\"", html, StringComparison.Ordinal);
        Assert.Contains("C/ Francisco Silvela 36 · 28028 Madrid", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Fax", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/consultar-licencia")]
    public async Task Los_enlaces_de_contacto_llevan_a_la_pagina_nueva(string ruta)
    {
        var (_, html) = await PedirAsync(ruta);

        Assert.Contains("<a href=\"contacto\">Contacto</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Contacto", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Los_datos_estan_completos()
    {
        Assert.Equal(5, Institucional.JuntaDirectiva.Count);
        Assert.Equal(19, Institucional.Asamblea.Single(g => g.Titulo == "Representantes de federaciones").Miembros.Count);
        Assert.Equal(19, Institucional.Asamblea.Single(g => g.Titulo == "Estamento de clubes").Miembros.Count);
        Assert.Equal(12, Institucional.ActasAsamblea.Count);
        Assert.All(Institucional.Organigrama, a => Assert.NotEmpty(a.Personas));
        Assert.Equal(5, Institucional.Organigrama.Single(a => a.Nombre == "Equipo técnico").Personas.Count);
    }
}
