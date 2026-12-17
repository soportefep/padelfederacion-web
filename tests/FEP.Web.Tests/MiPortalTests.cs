using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>
/// Mi Portal: acceso con licencia y clave, el token de FEP.Api solo en la cookie (HttpOnly) y en las llamadas del
/// servidor, la zona privada, el carné y los cambios.
/// </summary>
public sealed partial class MiPortalTests
{
    private const string Token = "token-de-prueba.firmado.xyz";

    private const string Perfil = """
        {"nombre":"Ana","apellido1":"Prueba","apellido2":null,"dni":"00000000T","fechaNacimiento":"1990-05-01","genero":"F","fotoUrl":null,
         "contacto":{"domicilio":"CALLE 1","localidad":"MADRID","codigoPostal":"28001","idProvincia":28,"provincia":"MADRID","comunidad":"MADRID",
                     "telefono":null,"movil":"600000000","email":"ana@ejemplo.es","recibirComunicaciones":true},
         "contactoEditable":true,"federacionGestora":null,
         "licencias":[{"tipo":"J","tipoNombre":"Jugador","numero":990001,"temporada":2026,"tramitada":true,"vigente":true,
                       "federacion":"Federación Madrileña","categoria":"ANUAL","clubLicencia":"Club Uno","clubNacional":null,"idClubNacional":null,
                       "puedeCambiarClubNacional":true,"prelicencia":false,"carnet":true}],
         "sanciones":[]}
        """;

    private const string Competicion = """
        {"inscripciones":[{"idPrueba":10,"torneo":"Open de prueba","club":"Club Dos","fechaInicio":"2026-12-20T00:00:00","fechaFin":"2026-12-22T00:00:00",
                           "finInscripcion":"2026-12-10T14:00:00","categoria":"ABSOLUTO","genero":"F","pareja":"Eva Otra","codigo":"AB12"}],
         "enJuego":[],"abiertos":[{"idPrueba":11,"torneo":"Cto. España de prueba","club":null,"provincia":"MÁLAGA","fechaInicio":"2027-01-20T00:00:00",
                                   "fechaFin":"2027-01-22T00:00:00","finInscripcion":"2027-01-10T14:00:00"}],
         "historial":[{"torneo":"Cto. España 2025 de prueba","fechaFin":"2025-06-01T00:00:00","nacional":true,"categoria":"ABSOLUTO","cuadro":"Primera","resultado":"Semifinales"}]}
        """;

    private static ApiFalsa Api() => ApiFalsa.ConDatos()
        .Responde(HttpMethod.Post, "/api/v1/sesion", "{\"token\":\"" + Token + "\",\"caduca\":\"2099-01-01T00:00:00Z\",\"nombre\":\"Ana\",\"licencia\":990001,\"tipo\":\"J\"}")
        .Responde("/api/v1/me/perfil", Perfil)
        .Responde("/api/v1/me/competicion", Competicion)
        .Responde("/api/v1/territorios/provincias", """[{"id":28,"nombre":"Madrid","idComunidad":13}]""");

    private static HttpClient Cliente(WebApplicationFactory<Program> web, bool seguir = true) =>
        web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = seguir, BaseAddress = new Uri("https://localhost") });   // la cookie es Secure

    private static async Task<string> HtmlAsync(HttpClient c, string ruta) => await (await c.GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient c, string handler, Dictionary<string, string> campos, string pagina = "/mi-portal")
    {
        var html = await HtmlAsync(c, pagina);
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(Antifalsificacion().Match(html).Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        return await c.PostAsync(new Uri("/mi-portal?handler=" + handler, UriKind.Relative), cuerpo);
    }

    private static async Task<HttpClient> ConSesionAsync(FabricaWeb web)
    {
        var c = Cliente(web);
        var r = await PostAsync(c, "Entrar", new() { ["Licencia"] = "990001", ["Clave"] = "Clave1234" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return c;
    }

    // Las direcciones antiguas de «Consulta tu licencia» van a consultar-licencia (DireccionesAntiguasTests).
    [Theory]
    [InlineData("/mi-portal")]
    public async Task Sin_sesion_pide_licencia_y_clave_sin_llamar_a_me(string ruta)
    {
        using var web = new FabricaWeb(Api());

        var html = await HtmlAsync(Cliente(web), ruta);

        Assert.Contains("Entra con tu licencia", html, StringComparison.Ordinal);
        Assert.Contains("action=\"mi-portal?handler=Entrar\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Api.Peticiones, p => p.Ruta.StartsWith("/api/v1/me", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Al_entrar_la_cookie_es_httponly_y_el_token_solo_viaja_del_servidor_a_la_api()
    {
        using var web = new FabricaWeb(Api());
        var c = Cliente(web, seguir: false);

        var r = await PostAsync(c, "Entrar", new() { ["Licencia"] = "990001", ["Clave"] = "Clave1234" });
        var cookie = r.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("fep_mi_portal=", StringComparison.Ordinal));
        var html = await HtmlAsync(c, "/mi-portal");

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Token, cookie, StringComparison.Ordinal);
        Assert.Contains("Ana Prueba", html, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, html, StringComparison.Ordinal);
        Assert.Contains(web.Api.Autorizaciones, a => a.Ruta == "/api/v1/me/perfil" && a.Valor == "Bearer " + Token);
        Assert.Contains("\"clave\":\"Clave1234\"", web.Api.Peticiones.Single(p => p.Ruta == "/api/v1/sesion").Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_mal_da_el_mensaje_de_la_api()
    {
        var api = Api().Responde(HttpMethod.Post, "/api/v1/sesion", """{"title":"No coincide","status":401,"detail":"El número de licencia o la clave no son correctos."}""", HttpStatusCode.Unauthorized);
        using var web = new FabricaWeb(api);

        var r = await PostAsync(Cliente(web), "Entrar", new() { ["Licencia"] = "990001", ["Clave"] = "mal" });
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("El número de licencia o la clave no son correctos.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Cerrar sesión", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_resumen_trae_licencias_con_carne_inscripciones_y_pruebas_abiertas()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-portal");

        Assert.Contains("Descargar carné", html, StringComparison.Ordinal);
        Assert.Contains("mi-portal?handler=Carnet&amp;tipo=J", html, StringComparison.Ordinal);
        Assert.Contains("Open de prueba", html, StringComparison.Ordinal);
        Assert.Contains("con Eva Otra", html, StringComparison.Ordinal);
        Assert.Contains("Cto. España de prueba", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_competicion_trae_el_codigo_y_el_historial()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-portal?s=competicion");

        Assert.Contains("AB12", html, StringComparison.Ordinal);
        Assert.Contains("Cto. España 2025 de prueba", html, StringComparison.Ordinal);
        Assert.Contains("Semifinales", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_token_caduca_cierra_la_sesion_y_lo_avisa()
    {
        var api = Api().Responde("/api/v1/me/perfil", "{}", HttpStatusCode.Unauthorized);
        using var web = new FabricaWeb(api);
        var c = Cliente(web, seguir: false);
        await PostAsync(c, "Entrar", new() { ["Licencia"] = "990001", ["Clave"] = "Clave1234" });

        var r = await c.GetAsync(new Uri("/mi-portal", UriKind.Relative));
        var aviso = await HtmlAsync(c, r.Headers.Location!.OriginalString);
        var despues = await HtmlAsync(c, "/mi-portal");

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("Tu sesión ha caducado", aviso, StringComparison.Ordinal);
        Assert.Contains("Entra con tu licencia", despues, StringComparison.Ordinal);
        Assert.Single(api.Peticiones, p => p.Ruta == "/api/v1/me/perfil");   // la sesión ya no se usa
    }

    [Fact]
    public async Task Los_cambios_mandan_el_formulario_y_enseñan_el_error_de_la_api()
    {
        var api = Api().Responde(HttpMethod.Put, "/api/v1/me/contacto",
            """{"title":"Datos","status":400,"errors":{"codigoPostal":["El código postal tiene 5 cifras."]}}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var c = await ConSesionAsync(web);

        var r = await PostAsync(c, "Contacto", new()
        {
            ["Contacto.Domicilio"] = "Calle 2", ["Contacto.Localidad"] = "Madrid", ["Contacto.CodigoPostal"] = "123", ["Contacto.IdProvincia"] = "28",
            ["Contacto.Movil"] = "600000000", ["Contacto.Email"] = "ana@ejemplo.es",
        }, "/mi-portal?s=datos");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("El código postal tiene 5 cifras.", html, StringComparison.Ordinal);
        Assert.Contains("value=\"123\"", html, StringComparison.Ordinal);   // conserva lo escrito
        var put = web.Api.Peticiones.Single(p => p.Metodo == "PUT");
        Assert.Contains("\"recibirComunicaciones\":false", put.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_claves_nuevas_distintas_no_llegan_a_la_api_ni_se_vuelven_a_pintar()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        var r = await PostAsync(c, "Clave", new() { ["CambioClave.Actual"] = "Clave1234", ["CambioClave.Nueva"] = "Nueva1234", ["CambioClave.Repetir"] = "Otra12345" }, "/mi-portal?s=datos");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("Las dos claves nuevas no coinciden.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Nueva1234", html, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Api.Peticiones, p => p.Ruta == "/api/v1/me/clave");
    }

    [Fact]
    public async Task Salir_borra_la_sesion()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        await PostAsync(c, "Salir", []);
        var html = await HtmlAsync(c, "/mi-portal");

        Assert.Contains("Entra con tu licencia", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Antifalsificacion();
}
