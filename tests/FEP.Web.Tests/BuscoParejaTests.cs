using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>«Busco pareja» de menores: sección en la ficha del torneo y página con alta, contacto, cambios y baja.</summary>
public sealed partial class BuscoParejaTests
{
    private const string RutaApi = "/api/v1/competicion/torneos/40001/busco-pareja";

    private const string Lista = """
        {"idTorneo":40001,"torneo":"Máster Menores de prueba","abierto":true,
         "jugadores":[
           {"id":9931,"genero":"M","categoria":"INFANTIL","licencia":347003,"jugador":"CESAR PRUEBA","lado":"DRIVE","provincia":"TOLEDO",
            "observaciones":"Juego <b>los sábados</b>","fecha":"2026-11-30T10:00:00"},
           {"id":9932,"genero":"F","categoria":"ALEVIN","licencia":347005,"jugador":"LUCIA ENSAYO","lado":"REVES","provincia":"MADRID",
            "observaciones":null,"fecha":"2026-12-01T10:00:00"}],
         "categorias":["BENJAMIN","ALEVIN","INFANTIL","CADETE","JUNIOR"],"lados":["DRIVE","REVES","AMBOS"],
         "provincias":["MADRID","TOLEDO","A CORUÑA"]}
        """;

    /// <summary>Datos de la portada, un torneo de menores abierto (40001) y su lista de «Busco pareja».</summary>
    private static ApiFalsa ConBuscoPareja(string modalidad = "MENORES", string finInscripcion = "2026-12-10T20:00:00") => ApiFalsa.ConDatos()
        .Responde("/api/v1/competicion/torneos/40001", $$"""
            {"id":40001,"federacion":0,"nombre":"Máster Menores de prueba","fechaInicio":"2026-12-18","fechaFin":"2026-12-20",
             "finInscripcion":"{{finInscripcion}}","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"{{modalidad}}",
             "ciudad":"Mérida","club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":1,
             "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"categorias":[],"jueces":[],"documentos":[]}
            """)
        .Responde(RutaApi, Lista);

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    /// <summary>Abre la página (para la cookie y el token antifalsificación) y envía el formulario.</summary>
    private static async Task<(HttpStatusCode Estado, string Html)> PostAsync(HttpClient cliente, string paginaGet, string accion, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, paginaGet);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(accion, UriKind.Relative), cuerpo);
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static JsonElement CuerpoDe(ApiFalsa api, string metodo, string ruta)
    {
        var p = Assert.Single(api.Peticiones, x => x.Metodo == metodo && x.Ruta == ruta);
        return JsonDocument.Parse(p.Cuerpo!).RootElement;
    }

    [Fact]
    public async Task La_ficha_de_un_torneo_de_menores_abierto_lleva_la_seccion_con_la_lista()
    {
        using var web = new FabricaWeb(ConBuscoPareja());
        var (estado, html) = await GetAsync(web.CreateClient(), "/torneo?id=40001");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("id=\"busco-pareja\"", html, StringComparison.Ordinal);
        Assert.Contains("CESAR PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("<td>347003</td>", html, StringComparison.Ordinal);
        // Las observaciones son texto: el HTML que escriban sale escapado.
        Assert.Contains("Juego &lt;b&gt;los sábados&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("href=\"busco-pareja?id=40001&amp;jugador=9931&amp;accion=contactar\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"busco-pareja?id=40001#alta\"", html, StringComparison.Ordinal);
        Assert.Contains("assets/css/busco-pareja.css", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ABSOLUTO", "2026-12-10T20:00:00")]   // no es de menores
    [InlineData("MENORES", "2026-12-01T20:00:00")]    // inscripción cerrada
    public async Task Sin_menores_o_con_la_inscripcion_cerrada_la_ficha_no_la_lleva_ni_la_pide(string modalidad, string fin)
    {
        var api = ConBuscoPareja(modalidad, fin);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/torneo?id=40001");

        Assert.DoesNotContain("id=\"busco-pareja\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.Contains("busco-pareja", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Si_la_API_falla_la_ficha_sale_sin_la_seccion()
    {
        using var web = new FabricaWeb(ConBuscoPareja().Responde(RutaApi, "{}", HttpStatusCode.InternalServerError));
        var (estado, html) = await GetAsync(web.CreateClient(), "/torneo?id=40001");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.DoesNotContain("id=\"busco-pareja\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_pagina_lleva_la_lista_el_formulario_de_alta_con_las_opciones_y_el_texto_legal()
    {
        using var web = new FabricaWeb(ConBuscoPareja());
        var (estado, html) = await GetAsync(web.CreateClient(), "/busco-pareja?id=40001");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Apúntate a Busco pareja", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"A CORUÑA\">A CORUÑA</option>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Alta.Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("cedidos a las empresas patrocinadoras", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);
        Assert.Contains("LUCIA ENSAYO", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("&jugador=9931&accion=contactar")]
    public async Task Sin_estar_abierto_no_habla_de_menores_ni_ensena_lista_ni_formulario(string mas)
    {
        using var web = new FabricaWeb(ConBuscoPareja().Responde(RutaApi, """
            {"idTorneo":40001,"torneo":"Open de prueba","abierto":false,"jugadores":[],"categorias":[],"lados":[],"provincias":[]}
            """));
        var (estado, html) = await GetAsync(web.CreateClient(), "/busco-pareja?id=40001" + mas);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("solo está disponible en los torneos de menores", html, StringComparison.Ordinal);
        Assert.Contains("Para quienes quieren participar", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"robots\" content=\"noindex\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Competición · Menores", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Jugadores disponibles", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ya no está en", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"alta\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_direccion_de_la_web_de_menores_tambien_vale()
    {
        using var web = new FabricaWeb(ConBuscoPareja());
        var (estado, html) = await GetAsync(web.CreateClient(), "/Busco-Pareja?IdTorneo=40001");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("CESAR PRUEBA", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_que_no_existe_da_404()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var (estado, _) = await GetAsync(web.CreateClient(), "/busco-pareja?id=123");
        Assert.Equal(HttpStatusCode.NotFound, estado);
    }

    [Fact]
    public async Task El_alta_manda_los_datos_a_la_API_con_la_ip_del_visitante()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi, """{"id":9999}""", HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var (estado, html) = await PostAsync(web.CreateClient(), "/busco-pareja?id=40001", "/busco-pareja?handler=alta&id=40001", new()
        {
            ["Alta.Licencia"] = "347009", ["Alta.Clave"] = "Clave9", ["Alta.Categoria"] = "INFANTIL", ["Alta.Lado"] = "REVES",
            ["Alta.Provincia"] = "MADRID", ["Alta.Email"] = "lucia@ejemplo.test", ["Alta.Observaciones"] = "Nivel medio",
        });

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Ya estás en la lista", html, StringComparison.Ordinal);
        var cuerpo = CuerpoDe(api, "POST", RutaApi);
        Assert.Equal((347009, "Clave9", "INFANTIL", "lucia@ejemplo.test"),
            (cuerpo.GetProperty("licencia").GetInt32(), cuerpo.GetProperty("clave").GetString(), cuerpo.GetProperty("categoria").GetString(),
             cuerpo.GetProperty("email").GetString()));
        Assert.False(string.IsNullOrEmpty(Assert.Single(api.Peticiones, p => p.Metodo == "POST").Ip));
    }

    [Fact]
    public async Task Si_la_API_rechaza_el_alta_se_ensena_su_mensaje_y_se_conserva_lo_escrito()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi,
            """{"status":403,"title":"Clave incorrecta","detail":"La clave personal no es correcta."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/busco-pareja?id=40001", "/busco-pareja?handler=alta&id=40001", new()
        {
            ["Alta.Licencia"] = "347009", ["Alta.Clave"] = "mal", ["Alta.Categoria"] = "CADETE", ["Alta.Lado"] = "REVES",
            ["Alta.Provincia"] = "MADRID", ["Alta.Email"] = "lucia@ejemplo.test",
        });

        Assert.Contains("La clave personal no es correcta.", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"CADETE\" selected=\"selected\">CADETE</option>", html, StringComparison.Ordinal);
        Assert.Contains("value=\"lucia@ejemplo.test\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_el_token_antifalsificacion_no_se_acepta_el_envio()
    {
        var api = ConBuscoPareja();
        using var web = new FabricaWeb(api);
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["Alta.Licencia"] = "347009" });
        var r = await web.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false })
            .PostAsync(new Uri("/busco-pareja?handler=alta&id=40001", UriKind.Relative), cuerpo);

        // Vuelve a la misma página del torneo con el aviso de formulario caducado, sin enviar nada.
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/busco-pareja?id=40001&formulario=caducado", r.Headers.Location!.OriginalString);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Contactar_ensena_al_jugador_y_manda_el_mensaje_a_la_API()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi + "/9931/contacto", "", HttpStatusCode.Accepted);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, pagina) = await GetAsync(cliente, "/busco-pareja?id=40001&jugador=9931&accion=contactar");
        Assert.Contains("Contactar con CESAR PRUEBA", pagina, StringComparison.Ordinal);
        Assert.Contains("name=\"Contacto.Web\"", pagina, StringComparison.Ordinal);   // campo trampa
        Assert.Contains("type=\"password\" name=\"Contacto.Clave\"", pagina, StringComparison.Ordinal);

        var (_, html) = await PostAsync(cliente, "/busco-pareja?id=40001&jugador=9931&accion=contactar",
            "/busco-pareja?handler=contactar&id=40001&jugador=9931", new()
            {
                ["Contacto.Licencia"] = "347009", ["Contacto.Clave"] = "Clave9", ["Contacto.Email"] = "lucia@ejemplo.test", ["Contacto.Mensaje"] = "Hola, ¿jugamos juntos?",
            });

        Assert.Contains("Hemos enviado tu mensaje a CESAR PRUEBA", html, StringComparison.Ordinal);
        var cuerpo = CuerpoDe(api, "POST", RutaApi + "/9931/contacto");
        Assert.Equal((347009, "Hola, ¿jugamos juntos?"), (cuerpo.GetProperty("licencia").GetInt32(), cuerpo.GetProperty("mensaje").GetString()));
        Assert.Equal("Clave9", cuerpo.GetProperty("clave").GetString());
    }

    [Fact]
    public async Task Contactar_con_la_clave_equivocada_lo_dice_y_no_la_devuelve()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi + "/9931/contacto",
            """{"status":403,"detail":"La clave personal no es correcta."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/busco-pareja?id=40001&jugador=9931&accion=contactar",
            "/busco-pareja?handler=contactar&id=40001&jugador=9931", new()
            {
                ["Contacto.Licencia"] = "347009", ["Contacto.Clave"] = "equivocada", ["Contacto.Email"] = "lucia@ejemplo.test", ["Contacto.Mensaje"] = "Hola, ¿jugamos juntos?",
            });

        Assert.Contains("La clave personal no es correcta.", html, StringComparison.Ordinal);
        Assert.Contains("Hola, ¿jugamos juntos?", html, StringComparison.Ordinal);   // el mensaje no hay que volver a escribirlo
        Assert.DoesNotContain("equivocada", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_el_campo_trampa_relleno_no_llega_nada_a_la_API()
    {
        var api = ConBuscoPareja();
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/busco-pareja?id=40001&jugador=9931&accion=contactar",
            "/busco-pareja?handler=contactar&id=40001&jugador=9931", new()
            {
                ["Contacto.Licencia"] = "347009", ["Contacto.Email"] = "robot@ejemplo.test", ["Contacto.Mensaje"] = "Oferta increíble", ["Contacto.Web"] = "x",
            });

        Assert.Contains("Mensaje enviado.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Despues_de_10_envios_seguidos_el_visitante_tiene_que_esperar()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi + "/9931/contacto",
            """{"status":429,"detail":"Ya has contactado con este jugador hoy."}""", HttpStatusCode.TooManyRequests);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        string html = "";
        for (var i = 0; i < 11; i++)
        {
            (_, html) = await PostAsync(cliente, "/busco-pareja?id=40001&jugador=9931&accion=contactar",
                "/busco-pareja?handler=contactar&id=40001&jugador=9931", new()
                {
                    ["Contacto.Licencia"] = "347009", ["Contacto.Email"] = "lucia@ejemplo.test", ["Contacto.Mensaje"] = "Hola, ¿jugamos juntos?",
                });
            if (i == 0)
            {
                Assert.Contains("Ya has contactado con este jugador hoy.", html, StringComparison.Ordinal);
            }
        }

        Assert.Contains("Has hecho muchos envíos seguidos", html, StringComparison.Ordinal);
        Assert.Equal(10, api.Peticiones.Count(p => p.Metodo == "POST"));
    }

    [Fact]
    public async Task Modificar_pide_la_clave_ensena_los_datos_guarda_los_cambios_y_da_de_baja()
    {
        var api = ConBuscoPareja()
            .Responde(HttpMethod.Post, RutaApi + "/9931/acceso", """
                {"id":9931,"idTorneo":40001,"licencia":347003,"jugador":"CESAR PRUEBA","categoria":"INFANTIL","lado":"DRIVE",
                 "provincia":"TOLEDO","email":"cesar@ejemplo.test","observaciones":"Juego los sábados"}
                """)
            .Responde(HttpMethod.Put, RutaApi + "/9931", "{}")
            .Responde(HttpMethod.Post, RutaApi + "/9931/baja", "", HttpStatusCode.NoContent);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        const string pagina = "/busco-pareja?id=40001&jugador=9931&accion=modificar";

        var (_, clave) = await GetAsync(cliente, pagina);
        Assert.Contains("type=\"password\" name=\"Clave\"", clave, StringComparison.Ordinal);

        var (_, datos) = await PostAsync(cliente, pagina, "/busco-pareja?handler=acceso&id=40001&jugador=9931", new() { ["Clave"] = "Clave1" });
        Assert.Contains("value=\"cesar@ejemplo.test\"", datos, StringComparison.Ordinal);
        Assert.Contains("<option value=\"TOLEDO\" selected=\"selected\">TOLEDO</option>", datos, StringComparison.Ordinal);
        Assert.Contains("Darme de baja", datos, StringComparison.Ordinal);

        var (_, cambio) = await PostAsync(cliente, pagina, "/busco-pareja?handler=modificar&id=40001&jugador=9931", new()
        {
            ["Clave"] = "Clave1", ["Alta.Categoria"] = "CADETE", ["Alta.Lado"] = "AMBOS", ["Alta.Provincia"] = "MADRID", ["Alta.Email"] = "nuevo@ejemplo.test",
        });
        Assert.Contains("Hemos guardado los cambios.", cambio, StringComparison.Ordinal);
        var cuerpo = CuerpoDe(api, "PUT", RutaApi + "/9931");
        Assert.Equal(("Clave1", "CADETE", "nuevo@ejemplo.test"),
            (cuerpo.GetProperty("clave").GetString(), cuerpo.GetProperty("categoria").GetString(), cuerpo.GetProperty("email").GetString()));

        var (_, baja) = await PostAsync(cliente, pagina, "/busco-pareja?handler=baja&id=40001&jugador=9931", new() { ["Clave"] = "Clave1" });
        Assert.Contains("Te has dado de baja", baja, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_mal_se_ensena_el_aviso_y_no_los_datos()
    {
        var api = ConBuscoPareja().Responde(HttpMethod.Post, RutaApi + "/9931/acceso",
            """{"status":403,"detail":"La clave personal no es correcta. Si no la recuerdas, pídela en «Solicita tu clave»."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/busco-pareja?id=40001&jugador=9931&accion=modificar",
            "/busco-pareja?handler=acceso&id=40001&jugador=9931", new() { ["Clave"] = "otra" });

        Assert.Contains("La clave personal no es correcta.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("cesar@ejemplo.test", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_API_caida_la_pagina_avisa_sin_romperse()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        var (estado, html) = await GetAsync(web.CreateClient(), "/busco-pareja?id=40001");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("no está disponible ahora mismo", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
