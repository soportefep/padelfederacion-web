using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FEP.Web.Tests;

/// <summary>
/// Mi Club: buscador de clubes, acceso con código y clave, el token del club solo en su cookie (HttpOnly) y en las
/// llamadas del servidor, los torneos con la clave de cada equipo, los datos del club y su clave.
/// </summary>
public sealed partial class MiClubTests
{
    private const string Token = "token-de-club.firmado.xyz";

    private const string Ficha = """
        {"idClub":"0129026","nombre":"CLUB PADEL EJEMPLO","provincia":"MADRID","comunidad":"MADRID","baja":false,"renovadoEsteAnio":true,"asamblea":true,
         "datos":{"nombre":"CLUB PADEL EJEMPLO","direccion":"CALLE 1","localidad":"MADRID","codigoPostal":"28001","telefono":"910000000","telefono2":null,
                  "fax":null,"email":"info@ejemplo.es","web":"www.ejemplo.es","contacto":"Ana","presidente":"Luis","cif":"G00000000","numRegistro":"123",
                  "pistasCubiertasCristal":2,"pistasCubiertasMuro":0,"pistasDescubiertasCristal":1,"pistasDescubiertasMuro":0,"pistasIndividuales":0,
                  "reservaWeb":true,"reservaSms":false,"reservaTelefono":true,"clases":true,"organizaPartidos":false,"latitud":"40.4","longitud":"-3.7"}}
        """;

    private const string Torneos = """
        [{"idPrueba":7001,"torneo":"Cto. España Equipos de prueba","sede":"Club Sede","provincia":"MÁLAGA","fechaInicio":"2027-03-01T00:00:00",
          "fechaFin":"2027-03-03T00:00:00","finInscripcion":"2027-02-01T00:00:00",
          "equipos":[{"idEquipo":501,"nombre":"EJEMPLO A","numero":1,"categoria":"+45","genero":"M","clave":"501-M-1234","aceptado":true,
                      "capitan":{"nombre":"Juan Capitán","licencia":900001,"telefono":"600000000","email":"juan@ejemplo.es"},"responsable":null,
                      "entrenadores":[{"licencia":700001,"nombre":"Marta Entrenadora"}],
                      "jugadores":[{"licencia":900001,"nombre":"Juan Capitán Uno","categoria":"+45","genero":"M"}]}]},
         {"idPrueba":6001,"torneo":"Liga 2025 de prueba","sede":null,"provincia":null,"fechaInicio":"2025-05-01T00:00:00","fechaFin":"2025-05-03T00:00:00",
          "finInscripcion":null,"equipos":[{"idEquipo":400,"nombre":"EJEMPLO","numero":null,"categoria":null,"genero":"X","clave":"400-X-1111","aceptado":null,
          "capitan":null,"responsable":null,"entrenadores":[],"jugadores":[]}]}]
        """;

    private static ApiFalsa Api() => ApiFalsa.ConDatos()
        .Responde(HttpMethod.Post, "/api/v1/sesion-club", "{\"token\":\"" + Token + "\",\"caduca\":\"2099-01-01T00:00:00Z\",\"nombre\":\"CLUB PADEL EJEMPLO\",\"idClub\":\"0129026\"}")
        .Responde("/api/v1/me/club", Ficha)
        .Responde("/api/v1/me/club/torneos", Torneos)
        .Responde("/api/v1/clubes?limite=30&texto=ejemplo", """
            {"total":1,"pagina":1,"limite":30,"items":[{"idClub":"0129026","nombre":"CLUB PADEL EJEMPLO","provincia":"MADRID","localidad":"MADRID"}]}
            """);

    private static HttpClient Cliente(WebApplicationFactory<Program> web, bool seguir = true) =>
        web.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = seguir, BaseAddress = new Uri("https://localhost") });   // la cookie es Secure

    private static async Task<string> HtmlAsync(HttpClient c, string ruta) => await (await c.GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync();

    private static async Task<HttpResponseMessage> PostAsync(HttpClient c, string handler, Dictionary<string, string> campos, string pagina = "/mi-club")
    {
        var html = await HtmlAsync(c, pagina);
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(Antifalsificacion().Match(html).Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        return await c.PostAsync(new Uri("/mi-club?handler=" + handler, UriKind.Relative), cuerpo);
    }

    private static async Task<HttpClient> ConSesionAsync(FabricaWeb web)
    {
        var c = Cliente(web);
        var r = await PostAsync(c, "Entrar", new() { ["club"] = "129026", ["Clave"] = "1328_472" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return c;
    }

    [Fact]
    public async Task Sin_sesion_busca_clubes_y_el_elegido_rellena_el_codigo()
    {
        using var web = new FabricaWeb(Api());
        var c = Cliente(web);

        var busqueda = await HtmlAsync(c, "/mi-club?buscar=ejemplo");
        var elegido = await HtmlAsync(c, "/mi-club?club=0129026");

        Assert.Contains("href=\"mi-club?club=0129026#h-entrar\"", busqueda, StringComparison.Ordinal);
        Assert.Contains("CLUB PADEL EJEMPLO", busqueda, StringComparison.Ordinal);
        Assert.Contains("name=\"club\" value=\"0129026\"", elegido, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Api.Peticiones, p => p.Ruta.StartsWith("/api/v1/me", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Al_entrar_la_cookie_del_club_es_httponly_y_distinta_de_la_de_mi_portal()
    {
        using var web = new FabricaWeb(Api());
        var c = Cliente(web, seguir: false);

        var r = await PostAsync(c, "Entrar", new() { ["club"] = "129026", ["Clave"] = "1328_472" });
        var cookie = r.Headers.GetValues("Set-Cookie").Single(v => v.StartsWith("fep_mi_club=", StringComparison.Ordinal));
        var html = await HtmlAsync(c, "/mi-club");
        var portal = await HtmlAsync(c, "/mi-portal");

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(Token, cookie, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, html, StringComparison.Ordinal);
        Assert.Contains(web.Api.Autorizaciones, a => a.Ruta == "/api/v1/me/club" && a.Valor == "Bearer " + Token);
        Assert.Contains("\"club\":\"129026\"", web.Api.Peticiones.Single(p => p.Ruta == "/api/v1/sesion-club").Cuerpo, StringComparison.Ordinal);
        Assert.Contains("Entra con tu licencia", portal, StringComparison.Ordinal);   // la sesión del club no abre Mi Portal
    }

    [Fact]
    public async Task Con_la_clave_mal_da_el_mensaje_de_la_api()
    {
        var api = Api().Responde(HttpMethod.Post, "/api/v1/sesion-club", """{"title":"No coincide","status":401,"detail":"El código del club o la clave no son correctos."}""", HttpStatusCode.Unauthorized);
        using var web = new FabricaWeb(api);

        var r = await PostAsync(Cliente(web), "Entrar", new() { ["club"] = "129026", ["Clave"] = "mal" });
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("El código del club o la clave no son correctos.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Cerrar sesión", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_torneos_traen_cada_equipo_con_su_clave_capitan_y_jugadores()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-club");

        Assert.Contains("<code>501-M-1234</code>", html, StringComparison.Ordinal);
        Assert.Contains("<code>400-X-1111</code>", html, StringComparison.Ordinal);
        Assert.Contains("Juan Capitán", html, StringComparison.Ordinal);
        Assert.Contains("mailto:juan@ejemplo.es", html, StringComparison.Ordinal);
        Assert.Contains("Marta Entrenadora (lic. 700001)", html, StringComparison.Ordinal);
        Assert.Contains("Juan Capitán Uno", html, StringComparison.Ordinal);
        Assert.Contains("Torneos anteriores", html, StringComparison.Ordinal);
        // Se gestiona en la web actual; la clave del equipo nunca va en el enlace.
        Assert.Contains("Camp_Equipos_ModificarEquipo.asp?Idequipo=501&amp;IdTorneo=7001", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Idequipo=400", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_datos_mandan_el_formulario_y_ensenan_el_error_de_la_api()
    {
        var api = Api().Responde(HttpMethod.Put, "/api/v1/me/club/datos",
            """{"title":"Datos","status":400,"errors":{"codigoPostal":["El código postal tiene 5 cifras."]}}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var c = await ConSesionAsync(web);

        var r = await PostAsync(c, "Datos", new()
        {
            ["Datos.Nombre"] = "Club Nuevo", ["Datos.CodigoPostal"] = "123", ["Datos.Telefono"] = "910000000", ["Datos.Email"] = "info@ejemplo.es",
            ["Datos.PistasCubiertasCristal"] = "4", ["Datos.ReservaWeb"] = "true",
        }, "/mi-club?s=datos");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("El código postal tiene 5 cifras.", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Club Nuevo\"", html, StringComparison.Ordinal);   // conserva lo escrito
        var put = web.Api.Peticiones.Single(p => p.Metodo == "PUT");
        Assert.Contains("\"pistasCubiertasCristal\":4", put.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"reservaWeb\":true", put.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"clases\":false", put.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_claves_distintas_no_llegan_a_la_api_y_salir_cierra_la_sesion()
    {
        using var web = new FabricaWeb(Api());
        var c = await ConSesionAsync(web);

        var r = await PostAsync(c, "Clave", new() { ["CambioClave.Actual"] = "1328_472", ["CambioClave.Nueva"] = "Nueva1234", ["CambioClave.Repetir"] = "Otra12345" }, "/mi-club?s=datos");
        var html = await r.Content.ReadAsStringAsync();
        await PostAsync(c, "Salir", []);
        var despues = await HtmlAsync(c, "/mi-club");

        Assert.Contains("Las dos claves nuevas no coinciden.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Nueva1234", html, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Api.Peticiones, p => p.Ruta == "/api/v1/me/club/clave");
        Assert.Contains("Entra con la clave del club", despues, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_token_caduca_cierra_la_sesion_y_lo_avisa()
    {
        var api = Api().Responde("/api/v1/me/club", "{}", HttpStatusCode.Unauthorized);
        using var web = new FabricaWeb(api);
        var c = Cliente(web, seguir: false);
        await PostAsync(c, "Entrar", new() { ["club"] = "129026", ["Clave"] = "1328_472" });

        var r = await c.GetAsync(new Uri("/mi-club", UriKind.Relative));
        var aviso = await HtmlAsync(c, r.Headers.Location!.OriginalString);

        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Contains("La sesión ha caducado", aviso, StringComparison.Ordinal);
    }

    private const string Responsable = """
        ,"responsable":{"nombre":"Ana","apellidos":"Gomez Ruiz","dni":"12345678Z","telefono":"611111111","email":"ana@ejemplo.es"},"responsableDisponible":true}
        """;

    private static string FichaCon(string? responsable = Responsable, string idClub = "0129026") =>
        Ficha.Replace("\"0129026\"", "\"" + idClub + "\"", StringComparison.Ordinal).TrimEnd()[..^1] + (responsable ?? ",\"responsable\":null,\"responsableDisponible\":false}");

    private const string Pruebas = """
        [{"idPrueba":8003,"torneo":"Cto. Equipos Veteranos de prueba","sede":null,"provincia":null,"fechaInicio":"2099-03-01T00:00:00","fechaFin":"2099-03-03T00:00:00",
          "finPreinscripcion":"2099-01-01T00:00:00","finInscripcion":"2099-02-01T14:00:00","sePuedePreinscribir":false,"sePuedenCrearEquipos":true,
          "preinscripciones":[{"idAcceso":91,"estado":"validada","codigo":"CLUB-01022099-111","equiposMasculinos":2,"equiposFemeninos":1,"equiposMixtos":0,"equiposCreados":1}]},
         {"idPrueba":8001,"torneo":"Liga Clubes de prueba","sede":"Club Sede","provincia":"MADRID","fechaInicio":"2099-04-01T00:00:00","fechaFin":"2099-04-03T00:00:00",
          "finPreinscripcion":"2099-03-01T00:00:00","finInscripcion":"2099-03-20T00:00:00","sePuedePreinscribir":true,"sePuedenCrearEquipos":true,
          "preinscripciones":[{"idAcceso":92,"estado":"pendiente-pago","codigo":null,"equiposMasculinos":1,"equiposFemeninos":0,"equiposMixtos":0,"equiposCreados":0},
                              {"idAcceso":93,"estado":"en-revision","codigo":null,"equiposMasculinos":0,"equiposFemeninos":1,"equiposMixtos":0,"equiposCreados":0}]},
         {"idPrueba":8002,"torneo":"Cto. Equipos Menores de prueba","sede":null,"provincia":null,"fechaInicio":"2099-05-01T00:00:00","fechaFin":null,
          "finPreinscripcion":"2099-04-01T00:00:00","finInscripcion":"2099-04-01T00:00:00","sePuedePreinscribir":true,"sePuedenCrearEquipos":true,"preinscripciones":[]}]
        """;

    private static ApiFalsa ApiCompleta(string? responsable = Responsable) =>
        Api().Responde("/api/v1/me/club", FichaCon(responsable)).Responde("/api/v1/me/club/pruebas", Pruebas);

    [Fact]
    public async Task La_pestana_principal_trae_el_boton_para_crear_equipos_y_el_responsable()
    {
        using var web = new FabricaWeb(ApiCompleta());
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-club");

        Assert.Contains("Clave para crear equipos", html, StringComparison.Ordinal);
        // Solo la preinscripción validada: el botón entra en crear-equipo con su código, que va en el formulario (no en la dirección).
        Assert.Contains("action=\"crear-equipo?torneo=8003&amp;handler=acceder\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\" value=\"CLUB-01022099-111\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("crear-equipo?torneo=8001", html, StringComparison.Ordinal);
        Assert.Contains("1 de 3 equipos creados", html, StringComparison.Ordinal);
        Assert.Contains("Gomez Ruiz", html, StringComparison.Ordinal);
        Assert.Contains("12345678Z", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Responsable.Email\" value=\"ana@ejemplo.es\"", html, StringComparison.Ordinal);
        Assert.Contains(web.Api.Autorizaciones, a => a.Ruta == "/api/v1/me/club/pruebas" && a.Valor == "Bearer " + Token);
    }

    [Fact]
    public async Task Si_la_bd_aun_no_tiene_el_responsable_lo_avisa_sin_formulario()
    {
        using var web = new FabricaWeb(ApiCompleta(responsable: null));
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-club");

        Assert.Contains("la federación está activando este apartado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("handler=Responsable", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_responsable_se_manda_a_la_api_y_si_falla_conserva_lo_escrito()
    {
        var api = ApiCompleta().Responde(HttpMethod.Put, "/api/v1/me/club/responsable",
            """{"title":"Datos","status":400,"errors":{"dni":["Escribe un DNI o NIE válido, con su letra (p. ej. 12345678Z)."]}}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var c = await ConSesionAsync(web);

        var r = await PostAsync(c, "Responsable", new()
        {
            ["Responsable.Nombre"] = "Luis", ["Responsable.Apellidos"] = "Sanz", ["Responsable.Dni"] = "11111111A",
            ["Responsable.Telefono"] = "622222222", ["Responsable.Email"] = "luis@ejemplo.es",
        });
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("Escribe un DNI o NIE v", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Responsable.Dni\" value=\"11111111A\"", html, StringComparison.Ordinal);
        var put = web.Api.Peticiones.Single(p => p.Metodo == "PUT");
        Assert.Equal("/api/v1/me/club/responsable", put.Ruta);
        Assert.Contains("\"dni\":\"11111111A\"", put.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"apellidos\":\"Sanz\"", put.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Inscribir_equipos_lista_las_pruebas_abiertas_con_lo_que_falta_en_cada_una()
    {
        using var web = new FabricaWeb(ApiCompleta());
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/mi-club?s=pruebas");

        Assert.Contains("Pruebas abiertas", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-equipos?preinscripcion=92\"", html, StringComparison.Ordinal);
        Assert.Contains("Pendiente de que la federación la revise", html, StringComparison.Ordinal);
        Assert.Contains("href=\"preinscribir-club?torneo=8002\">Preinscribir el club", html, StringComparison.Ordinal);
        Assert.Contains("href=\"preinscribir-club?torneo=8001\">Hacer otra preinscripción", html, StringComparison.Ordinal);
        Assert.DoesNotContain("preinscribir-club?torneo=8003", html, StringComparison.Ordinal);   // su preinscripción ya cerró
        Assert.Contains("action=\"crear-equipo?torneo=8003&amp;handler=acceder\"", html, StringComparison.Ordinal);
        Assert.Contains("hasta el 1 feb 2099 a las 14:00", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_sesion_de_mi_club_la_preinscripcion_sale_con_el_club_y_el_responsable()
    {
        var api = Api().Responde("/api/v1/me/club", FichaCon(idClub: "0012345"))
            .Responde("/api/v1/competicion/torneos/30153/preinscripcion", """
                {"idTorneo":30153,"torneo":"CTO. EQUIPOS VETERANOS","finPreinscripcion":"2099-11-30T14:00:00","abierta":true,"motivo":null,"clubLibre":true,
                 "clubes":[{"id":"0012345","nombre":"CLUB DE PRUEBA"},{"id":"0011111","nombre":"OTRO CLUB"}],
                 "categorias":[{"clave":"M-CAT40","genero":"M","nombre":"Masculino +40","cuota":185,"maxEquipos":3}],"cuenta":null}
                """);
        using var web = new FabricaWeb(api);
        var anonimo = await HtmlAsync(Cliente(web), "/preinscribir-club?torneo=30153");
        var c = await ConSesionAsync(web);

        var html = await HtmlAsync(c, "/preinscribir-club?torneo=30153");

        Assert.DoesNotContain("con los datos de", anonimo, StringComparison.Ordinal);
        Assert.Contains("con los datos de <a href=\"mi-club\">Mi Club</a>", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"0012345\" selected", html);
        Assert.Contains("name=\"Apellidos\" value=\"Gomez Ruiz\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Dni\" value=\"12345678Z\"", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Antifalsificacion();
}
