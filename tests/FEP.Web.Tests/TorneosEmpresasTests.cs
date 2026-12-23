using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>Histórico de los torneos de empresas (<c>/torneos-empresas</c>, antes Empresas.asp): oculto si no se activa.</summary>
public sealed class TorneosEmpresasTests
{
    private const string Ruta = "/api/v1/competicion/torneos/empresas";

    private static async Task<string> PaginaAsync(ApiFalsa api)
    {
        using var web = new FabricaWeb(api);
        using var visible = web.WithWebHostBuilder(b => b.UseSetting("Competicion:VerTorneosEmpresas", "true"));
        using var r = await visible.CreateClient().GetAsync(new Uri("/torneos-empresas", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task No_estan_visibles_ni_en_el_menu_ni_en_campeonatos_y_su_direccion_lleva_a_campeonatos()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, "[]").Responde("/api/v1/competicion/torneos", """{"anio":2026,"torneos":[]}"""));
        using var cliente = web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var ruta in new[] { "/", "/campeonatos", "/buscar?q=empresas" })
        {
            var html = await cliente.GetStringAsync(new Uri(ruta, UriKind.Relative));
            Assert.DoesNotContain("torneos-empresas", html, StringComparison.Ordinal);
            Assert.DoesNotContain("Torneos de empresas", html, StringComparison.OrdinalIgnoreCase);
        }

        using var r = await cliente.GetAsync(new Uri("/torneos-empresas", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/campeonatos", r.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Salen_por_anios_del_mas_reciente_al_mas_antiguo_y_llevan_a_su_ficha_sin_inscripcion()
    {
        var html = await PaginaAsync(new ApiFalsa().Responde(Ruta, """
            [{"id":14412,"nombre":"MÁSTER FINAL 2018","fechaInicio":"2018-11-30","fechaFin":"2018-12-02","finInscripcion":"2018-11-20T20:00:00","ciudad":"Fuengirola","tipo":"EQUIPOS","modalidad":"ABSOLUTO"},
             {"id":13988,"nombre":"FASE NACIONAL MURCIA","fechaInicio":"2018-11-09","fechaFin":"2018-11-11","ciudad":"Murcia","tipo":"EQUIPOS","modalidad":"ABSOLUTO"},
             {"id":9806,"nombre":"FASE FINAL","fechaInicio":"2015-11-27","fechaFin":"2015-11-29","ciudad":"MALAGA","tipo":"EQUIPOS","modalidad":"ABSOLUTO"}]
            """));

        Assert.Contains("<h2 id=\"h-2018\">2018 <small>2</small></h2>", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("id=\"a2018\"", StringComparison.Ordinal) < html.IndexOf("id=\"a2015\"", StringComparison.Ordinal));
        Assert.Contains("href=\"torneo?id=14412\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=9806#cuadros\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Inscribirme", html, StringComparison.Ordinal);
        Assert.DoesNotContain("inscribir-empresa", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_formulario_de_inscribir_empresas_y_su_pago_ya_no_existen()
    {
        using var web = new FabricaWeb(new ApiFalsa());
        using var formulario = await web.CreateClient().GetAsync(new Uri("/inscribir-empresa?torneo=14412", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, formulario.StatusCode);

        using var pago = await web.CreateClient().GetAsync(new Uri("/pago-equipos?empresa=7", UriKind.Relative));
        var html = await pago.Content.ReadAsStringAsync();
        Assert.DoesNotContain("la empresa", html, StringComparison.Ordinal);
        Assert.DoesNotContain("n.º <b>7</b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_no_responde_lo_dice() =>
        Assert.Contains("El histórico no está disponible", await PaginaAsync(new ApiFalsa()), StringComparison.Ordinal);
}
