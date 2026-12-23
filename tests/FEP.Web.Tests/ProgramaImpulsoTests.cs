using System.Net;

namespace FEP.Web.Tests;

/// <summary>Programa Impulso (<c>/programa-impulso</c>, antes Impulso.asp): documentos y torneos por años, cada uno con su enlace.</summary>
public sealed class ProgramaImpulsoTests
{
    private const string Ruta = "/api/v1/competicion/torneos/impulso";

    private static async Task<string> PaginaAsync(ApiFalsa api, string ruta = "/programa-impulso")
    {
        using var web = new FabricaWeb(api);
        using var r = await web.CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Salen_por_anios_y_cada_torneo_lleva_a_su_web_o_a_su_ficha()
    {
        var html = await PaginaAsync(new ApiFalsa().Responde(Ruta, """
            [{"id":28714,"nombre":"FIP BRONZE PRUEBA","fechaInicio":"2023-05-25","fechaFin":"2023-05-31","ciudad":"Castellón","tipo":"PAREJAS","modalidad":"ABSOLUTO","enlace":"https://ejemplo.test/torneos/impulso"},
             {"id":11657,"nombre":"IMPULSO SANTANDER","fechaInicio":"2017-06-05","fechaFin":"2017-06-07","ciudad":"Santander","tipo":"PAREJAS","modalidad":"ABSOLUTO","enlace":null}]
            """));

        Assert.True(html.IndexOf("id=\"a2023\"", StringComparison.Ordinal) < html.IndexOf("id=\"a2017\"", StringComparison.Ordinal));
        Assert.Contains("<h3><a href=\"https://ejemplo.test/torneos/impulso\" target=\"_blank\" rel=\"noopener\">FIP BRONZE PRUEBA</a></h3>", html, StringComparison.Ordinal);
        Assert.Contains("Abre ejemplo.test en otra pestaña", html, StringComparison.Ordinal);
        Assert.DoesNotContain("torneo?id=28714", html, StringComparison.Ordinal);
        Assert.Contains("<h3><a href=\"torneo?id=11657\">IMPULSO SANTANDER</a></h3>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_inscripcion_abierta_el_boton_lleva_a_la_web_del_torneo()
    {
        var html = await PaginaAsync(new ApiFalsa().Responde(Ruta, """
            [{"id":29921,"nombre":"IMPULSO FUTURO","fechaInicio":"2099-05-25","fechaFin":"2099-05-31","finInscripcion":"2099-05-20T20:00:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","enlace":"https://ejemplo.test/apuntarse"}]
            """));

        Assert.Contains("href=\"https://ejemplo.test/apuntarse\" target=\"_blank\" rel=\"noopener\">Inscribirme</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ver la ficha", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_documentos_salen_con_su_anio_aunque_la_API_no_responda()
    {
        var html = await PaginaAsync(new ApiFalsa());

        Assert.Contains("Información Circuito Impulso 2026", html, StringComparison.Ordinal);
        Assert.Contains("refs/docs/CALENDARIO-IMPULSO-2026.pdf", html, StringComparison.Ordinal);
        Assert.Contains("Los torneos no están disponibles", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_menu_lleva_a_la_pagina_nueva()
    {
        var html = await PaginaAsync(new ApiFalsa());

        Assert.Contains("<a href=\"programa-impulso\">Programa Impulso</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Programa_Impulso", html, StringComparison.Ordinal);
    }
}
