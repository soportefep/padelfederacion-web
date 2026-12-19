using System.Net;

namespace FEP.Web.Tests;

/// <summary>Federaciones autonómicas: el listado y la ficha de cada una (datos inventados).</summary>
public sealed class FederacionesTests
{
    private const string Ficha = """
        {"id":1,"nombre":"FEDERACION MADRILEÑA DE PADEL","abreviatura":"MAD","idComunidad":13,"presidente":"ANA DE LA FUENTE RUIZ",
         "direccion":"C/ EJEMPLO Nº 1","codigoPostal":"28000","localidad":"MADRID","telefonos":["910000000","600000000"],
         "email":"info@ejemplo.test","web":"https://www.ejemplo.test","banderaUrl":"https://www.padelfederacion.es/refs/images/1.jpg"}
        """;

    private const string Estadisticas = """
        {"anio":2026,"licenciasJugador":12345,"puesto":2,"licenciasTecnico":210,"licenciasArbitro":45,"clubes":300,
         "genero":{"masculino":8000,"femenino":4345},"edades":{"menores":2000,"sub23":1000,"senior":4000,"veteranos":5345},
         "evolucion":[{"anio":2024,"licencias":11000},{"anio":2025,"licencias":13000},{"anio":2026,"licencias":12345}]}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> PedirAsync(string ruta, ApiFalsa? api = null)
    {
        using var web = new FabricaWeb(api ?? ApiFalsa.ConDatos()
            .Responde("/api/v1/federacion/federaciones/1", Ficha)
            .Responde("/api/v1/federacion/federaciones/1/estadisticas", Estadisticas));
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/federaciones")]
    [InlineData("/Federaciones.asp")]
    public async Task El_listado_enlaza_la_ficha_de_cada_federacion_y_la_de_toda_espana(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Federaciones autonómicas · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("aria-current=\"page\">Federaciones autonómicas</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"federacion?id=1\">", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"federacion?id=2\">", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"federacion?id=0\">", html, StringComparison.Ordinal);
        Assert.Contains("<b>Madrid</b><small>Federación Madrileña de Pádel</small>", html, StringComparison.Ordinal);
        Assert.Contains("mailto:zoom@padelfederacion.es", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_api_el_listado_avisa_y_lleva_a_la_web_actual()
    {
        var (estado, html) = await PedirAsync("/federaciones", new ApiFalsa { Caida = true });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Ahora mismo no podemos cargar las federaciones", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/Federaciones\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/federacion?id=1")]
    [InlineData("/Datos_Federacion.asp?Id=1")]
    [InlineData("/Datos_Federacion?id=1")]
    public async Task La_ficha_da_contacto_y_licencias_en_la_ruta_nueva_y_la_antigua(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Federación Madrileña de Pádel · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("<dd>Ana de la Fuente Ruiz</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<dd>C/ Ejemplo Nº 1 · 28000 Madrid</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"tel:600000000\">600000000</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"mailto:info@ejemplo.test\">", html, StringComparison.Ordinal);
        Assert.Contains("<h2 id=\"h-licencias\">Licencias de 2026</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<b>12.345</b><span>2.ª federación en licencias</span>", html, StringComparison.Ordinal);
        Assert.Contains("<title>2025: 13.000 licencias</title>", html, StringComparison.Ordinal);
        Assert.Contains("<tr><th scope=\"row\">2024</th><td>11.000</td></tr>", html, StringComparison.Ordinal);
        Assert.Contains("<b>4.345</b> <small>35,2 %</small>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_federacion_que_no_existe_da_404()
    {
        var (estado, _) = await PedirAsync("/federacion?id=55");

        Assert.Equal(HttpStatusCode.NotFound, estado);
    }

    [Fact]
    public async Task Sin_estadisticas_la_ficha_se_ve_con_un_aviso()
    {
        var api = ApiFalsa.ConDatos().Responde("/api/v1/federacion/federaciones/1", Ficha)
            .Responde("/api/v1/federacion/federaciones/1/estadisticas", "{}", HttpStatusCode.InternalServerError);
        var (estado, html) = await PedirAsync("/federacion?id=1", api);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<dd>Ana de la Fuente Ruiz</dd>", html, StringComparison.Ordinal);
        Assert.Contains("Ahora mismo no podemos cargar las licencias", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_menu_lleva_al_listado_nuevo()
    {
        var (_, html) = await PedirAsync("/");

        Assert.Contains("<a class=\"ffaa-all\" href=\"federaciones\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Federaciones\"", html, StringComparison.Ordinal);
    }
}
