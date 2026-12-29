using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Inscripción de una pareja con pago en Redsys (antes Camp_Parejas.asp, Camp_Parejas_intro.asp y Camp_Parejas_TPV*.asp).</summary>
public sealed partial class InscribirseTests
{
    private const string Base = "/api/v1/competicion/inscripciones/parejas/";

    private static string Formulario(bool abierta = true, string? motivo = null, bool solo = false) => $$"""
        {"idTorneo":31400,"torneo":"Open de prueba","finInscripcion":"2031-01-20T23:45:00","abierta":{{(abierta ? "true" : "false")}},
         "motivo":{{(motivo is null ? "null" : $"\"{motivo}\"")}},"soloUnJugador":{{(solo ? "true" : "false")}},"maxObservaciones":80,
         "anioMin":null,"anioMax":2012,"informacion":"<p>Trae la licencia</p>","condiciones":null,
         "cuotas":[{"genero":"M","nombre":"Absoluta masculina","cuota":25},{"genero":"X","nombre":"Absoluta mixta","cuota":20}]}
        """;

    private const string Creada = """
        {"idInscripcion":5001,"idTorneo":31400,"torneo":"Open de prueba","categoria":"Absoluta masculina",
         "jugadores":["ANA PRUEBA","BEA PRUEBA"],"importe":50,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJEU19NRVJDSEFOVF9PUkRFUiI6IjAwNDIifQ==","firma":"FIRMA+/="}}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<string> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
        return await r.Content.ReadAsStringAsync();
    }

    private static Dictionary<string, string> Pareja() => new()
    {
        ["Jugador1.Licencia"] = "1001", ["Jugador1.Dni"] = "12345678Z", ["Jugador1.FechaNacimiento"] = "1990-05-03",
        ["Jugador1.Movil"] = "600000000", ["Jugador1.Email"] = "ana@ejemplo.test",
        ["Jugador2.Licencia"] = "1002", ["Jugador2.Dni"] = "X1234567L", ["Jugador2.FechaNacimiento"] = "1992-01-09",
        ["Jugador2.Email"] = "bea@ejemplo.test", ["LicenciaCoach"] = "777", ["Observaciones"] = "Por la tarde", ["AceptaPrivacidad"] = "true",
    };

    [Fact]
    public async Task Pinta_el_formulario_y_tras_comprobar_lleva_al_pago_de_Redsys()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario())
            .Responde(HttpMethod.Post, Base + "torneos/31400", Creada, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Inscripción de la pareja", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Jugador2.Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("max=\"2012-12-31\"", html, StringComparison.Ordinal);
        Assert.Contains("<p>Trae la licencia</p>", html, StringComparison.Ordinal);
        Assert.Contains("Absoluta masculina 25 €", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Observaciones\" maxlength=\"80\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);

        var pago = await PostAsync(cliente, "/inscribirse?torneo=31400", Pareja());
        Assert.Contains("Falta el pago", pago, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", pago, StringComparison.Ordinal);
        Assert.Contains("name=\"Ds_Signature\" value=\"FIRMA&#x2B;/=\"", pago, StringComparison.Ordinal);
        Assert.Contains("Pagar 50 € con tarjeta", pago, StringComparison.Ordinal);
        Assert.Contains("Recibiréis el resguardo por email", pago, StringComparison.Ordinal);

        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"jugador1\":{\"licencia\":1001,\"dni\":\"12345678Z\",\"fechaNacimiento\":\"1990-05-03\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"licenciaCoach\":777", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task El_email_de_los_dos_es_obligatorio_y_el_movil_solo_en_menores()
    {
        async Task<string> Html(string formulario)
        {
            using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "torneos/31400/formulario", formulario));
            return (await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400")).Html;
        }

        static string Campo(string html, string nombre) => Regex.Match(html, $"<input name=\"{Regex.Escape(nombre)}\"[^>]*>").Value;

        var absoluto = await Html(Formulario());
        var menores = await Html(Menores);
        foreach (var html in new[] { absoluto, menores })
        {
            Assert.Contains("required", Campo(html, "Jugador1.Email"), StringComparison.Ordinal);
            Assert.Contains("required", Campo(html, "Jugador2.Email"), StringComparison.Ordinal);
        }
        Assert.NotEmpty(Campo(absoluto, "Jugador1.Movil"));
        Assert.DoesNotContain("required", Campo(absoluto, "Jugador1.Movil"), StringComparison.Ordinal);
        Assert.Contains("required", Campo(menores, "Jugador1.Movil"), StringComparison.Ordinal);
        Assert.Contains("required", Campo(absoluto, "Jugador1.Licencia"), StringComparison.Ordinal);
    }

    private static string Silla(int cuota) => $$"""
        {"idTorneo":31400,"torneo":"Open en silla","finInscripcion":"2031-01-20T23:45:00","abierta":true,"motivo":null,"soloUnJugador":false,
         "maxObservaciones":0,"anioMin":1920,"anioMax":2007,"informacion":null,"condiciones":null,"silla":true,
         "cuotas":[{"genero":"X","nombre":"Absoluta mixta","cuota":{{cuota}}}]}
        """;

    private static Dictionary<string, string> ParejaSilla()
    {
        var campos = Pareja();
        campos["Jugador1.Clasificacion"] = "2";
        campos["Jugador2.Clasificacion"] = "4";
        return campos;
    }

    [Fact]
    public async Task En_silla_pide_su_licencia_y_la_clasificacion()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Silla(25))
            .Responde(HttpMethod.Post, Base + "torneos/31400", CreadaSilla, HttpStatusCode.Created)
            .Responde(Base + "torneos/31400/licencias/9?tecnico=false", """{"renovada":false,"nombre":null}""");
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        Assert.Contains("Nº de licencia de silla", html, StringComparison.Ordinal);
        Assert.Contains("<select name=\"Jugador2.Clasificacion\" required", html, StringComparison.Ordinal);
        Assert.Contains("&amp;silla=true\"", html, StringComparison.Ordinal);
        Assert.Contains("licencia de silla renovada", (await GetAsync(cliente, "/inscribirse?handler=Nombre&torneo=31400&licencia=9&tecnico=false&silla=true")).Html, StringComparison.Ordinal);

        await PostAsync(cliente, "/inscribirse?torneo=31400", ParejaSilla());
        var cuerpo = Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo;
        Assert.Contains("\"clasificacionFuncional\":2", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"clasificacionFuncional\":4", cuerpo, StringComparison.Ordinal);
    }

    private const string CreadaSilla = """
        {"idInscripcion":5002,"idTorneo":31400,"torneo":"Open en silla","categoria":"Absoluta mixta","jugadores":["ANA PRUEBA","BEA PRUEBA"],
         "importe":0,"pago":null}
        """;

    /// <summary>Como en la web actual: en silla no se cobra, tenga cuota o no.</summary>
    [Theory]
    [InlineData(25, true)]
    [InlineData(0, false)]
    public async Task En_silla_queda_hecha_sin_pago_ni_codigo(int cuota, bool avisa)
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Silla(cuota))
            .Responde(HttpMethod.Post, Base + "torneos/31400", CreadaSilla, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        Assert.Equal(avisa, html.Contains("Absoluta mixta 25 €. No se paga en esta web", StringComparison.Ordinal));
        Assert.Contains("Comprobar e inscribir", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Redsys", html, StringComparison.Ordinal);

        var hecha = await PostAsync(cliente, "/inscribirse?torneo=31400", ParejaSilla());
        Assert.Contains("Inscripción hecha", hecha, StringComparison.Ordinal);
        Assert.DoesNotContain("ódigo", hecha[hecha.IndexOf("h-ins-hecha", StringComparison.Ordinal)..hecha.IndexOf("Volver al torneo", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("tel:+34915103400", hecha, StringComparison.Ordinal);
        Assert.Equal(avisa, hecha.Contains("La cuota no se paga en esta web", StringComparison.Ordinal));
        Assert.DoesNotContain("data-pago-redsys", hecha, StringComparison.Ordinal);
        Assert.DoesNotContain("Falta el pago", hecha, StringComparison.Ordinal);
    }

    /// <summary>Solo dice que ha mandado el resguardo si es verdad (<c>null</c>: una API que aún no lo dice).</summary>
    [Theory]
    [InlineData("", true)]
    [InlineData(",\"resguardo\":true", true)]
    [InlineData(",\"resguardo\":false", false)]
    public async Task Sin_pago_avisa_si_no_ha_podido_mandar_el_resguardo(string dato, bool mandado)
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Silla(0))
            .Responde(HttpMethod.Post, Base + "torneos/31400", CreadaSilla.Replace("\"pago\":null", "\"pago\":null" + dato, StringComparison.Ordinal), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        await GetAsync(cliente, "/inscribirse?torneo=31400");

        var hecha = await PostAsync(cliente, "/inscribirse?torneo=31400", ParejaSilla());
        Assert.Contains("La inscripción ya cuenta.", hecha, StringComparison.Ordinal);
        Assert.Equal(mandado, hecha.Contains("Os hemos mandado el resguardo por email.", StringComparison.Ordinal));
        Assert.Equal(!mandado, hecha.Contains("No hemos podido mandaros el resguardo por email.", StringComparison.Ordinal));
        Assert.DoesNotContain("os mandamos el resguardo", hecha, StringComparison.Ordinal);   // tampoco en los pasos de al lado
    }

    /// <summary>Torneo sin cuota: el mismo formulario que los de pago, sin pasar por el banco.</summary>
    [Fact]
    public async Task Con_cuota_0_queda_hecha_con_el_formulario_de_siempre()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Silla(0).Replace("\"silla\":true", "\"silla\":false", StringComparison.Ordinal))
            .Responde(HttpMethod.Post, Base + "torneos/31400", CreadaSilla, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        Assert.Contains("en vuestra licencia. La inscripción queda hecha al enviarla", html, StringComparison.Ordinal);
        Assert.Contains("Comprobar e inscribir", html, StringComparison.Ordinal);
        Assert.DoesNotContain("licencia de silla", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Jugador1.Clasificacion", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Redsys", html, StringComparison.Ordinal);

        var hecha = await PostAsync(cliente, "/inscribirse?torneo=31400", Pareja());
        Assert.Contains("Inscripción hecha", hecha, StringComparison.Ordinal);
        Assert.DoesNotContain("ódigo", hecha[hecha.IndexOf("h-ins-hecha", StringComparison.Ordinal)..hecha.IndexOf("Volver al torneo", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("tel:+34915103400", hecha, StringComparison.Ordinal);
        Assert.DoesNotContain("data-pago-redsys", hecha, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"renovada":true,"nombre":"ANA PRUEBA UNO"}""", false, "\"bien\":true", "Ana Prueba Uno")]
    [InlineData("""{"renovada":true,"nombre":"ANA PRUEBA UNO","genero":"F"}""", false, "\"genero\":\"F\"", "Ana Prueba Uno")]   // veteranos: filtra las categorías
    [InlineData("""{"renovada":false,"nombre":null}""", false, "\"bien\":false", "No encontramos esa licencia de jugador/a renovada")]
    [InlineData("""{"renovada":false,"nombre":null,"anio":2027}""", false, "\"bien\":false", "licencia de jugador/a renovada para 2027. Revisa")]   // el año del torneo
    [InlineData("""{"renovada":true,"nombre":null}""", true, "\"bien\":false", "Registro Nacional de T")]
    public async Task Al_escribir_la_licencia_dice_de_quien_es(string respuesta, bool tecnico, string bien, string texto)
    {
        var t = tecnico ? "true" : "false";
        var api = new ApiFalsa().Responde(Base + "torneos/31400/licencias/1001?tecnico=" + t, respuesta);
        using var web = new FabricaWeb(api);
        var (estado, json) = await GetAsync(web.CreateClient(), "/inscribirse?handler=Nombre&torneo=31400&licencia=1001&tecnico=" + t);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains(bien, json, StringComparison.Ordinal);
        Assert.Contains(texto, json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_no_se_puede_saber_de_quien_es_la_licencia_no_dice_nada()
    {
        using var web = new FabricaWeb(new ApiFalsa());
        var cliente = web.CreateClient();
        Assert.Equal(HttpStatusCode.NoContent, (await GetAsync(cliente, "/inscribirse?handler=Nombre&torneo=31400&licencia=1001")).Estado);
        Assert.Equal(HttpStatusCode.NoContent, (await GetAsync(cliente, "/inscribirse?handler=Nombre&torneo=31400")).Estado);
    }

    [Fact]
    public async Task Si_la_API_dice_que_no_se_explica_y_se_mantienen_los_datos()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario())
            .Responde(HttpMethod.Post, Base + "torneos/31400", """{"detail":"Jugador/a 2: el DNI no coincide con el de su licencia."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "/inscribirse?torneo=31400", Pareja());

        Assert.Contains("Jugador/a 2: el DNI no coincide con el de su licencia.", html, StringComparison.Ordinal);
        Assert.Contains("id=\"aviso\" role=\"alert\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"inscribirse?torneo=31400#aviso\"", html, StringComparison.Ordinal);   // la página se abre en el aviso
        Assert.Contains("href=\"tel:+34915103400\">915 103 400</a> o escribe a <a href=\"mailto:competicion@padelfederacion.es\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"X1234567L\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"1990-05-03\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dice_de_que_comunidad_tiene_que_ser_el_club_antes_de_rellenar_nada()
    {
        const string iguales = "\"comunidadClub\":\"Madrid\",\"provinciaResidencia\":\"Toledo\",\"cuota\"";
        async Task<string> Html(string json)
        {
            using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "torneos/31400/formulario", json));
            return WebUtility.HtmlDecode((await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400")).Html);
        }

        Assert.DoesNotContain("Quién puede inscribirse", await Html(Formulario()), StringComparison.Ordinal);
        Assert.Contains("<p>El club de la licencia tiene que ser de Madrid; hay que residir en la provincia de Toledo.</p>",
            await Html(Formulario().Replace("\"cuota\"", iguales, StringComparison.Ordinal)), StringComparison.Ordinal);

        // Si no todas las categorías piden lo mismo, se dice en cuál.
        var una = await Html(Formulario().Replace("\"cuota\":20", "\"comunidadClub\":\"Madrid\",\"cuota\":20", StringComparison.Ordinal));
        Assert.Contains("<p>Absoluta mixta: el club de la licencia tiene que ser de Madrid.</p>", una, StringComparison.Ordinal);
        Assert.DoesNotContain("Absoluta masculina: el club", una, StringComparison.Ordinal);
    }

    private const string Veteranos = """
        {"idTorneo":31400,"torneo":"Veteranos de prueba","finInscripcion":"2031-01-20T23:45:00","abierta":true,"motivo":null,
         "soloUnJugador":false,"maxObservaciones":0,"anioMin":1920,"anioMax":1991,"informacion":null,"condiciones":null,"veteranos":true,
         "cuotas":[{"genero":"M","nombre":"Categoría +35 años masculina","cuota":23,"categoria":"Cat35","anioMin":1920,"anioMax":1991},
                   {"genero":"F","nombre":"Categoría +35 años femenina","cuota":23,"categoria":"Cat35","anioMin":1920,"anioMax":1991},
                   {"genero":"M","nombre":"Categoría +40 años masculina","cuota":23,"categoria":"Cat40","anioMin":1920,"anioMax":1986}]}
        """;

    [Fact]
    public async Task En_veteranos_se_elige_la_categoria_y_si_se_acepta_la_reubicacion()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Veteranos)
            .Responde(HttpMethod.Post, Base + "torneos/31400", Creada, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        html = WebUtility.HtmlDecode(html);

        Assert.Contains("Cuota por jugador/a: 23 €, en todas las categorías.", html, StringComparison.Ordinal);
        Assert.Equal(1, html.Split("value=\"Cat35\"").Length - 1);   // una vez, aunque haya masculina y femenina
        Assert.Contains("data-rangos=\"M:1920:1986\">+40 · nacidos/as hasta 1986</option>", html, StringComparison.Ordinal);
        Assert.Contains("value=\"Cat35\" data-rangos=\"M:1920:1991 F:1920:1991\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Reubicar\"", html, StringComparison.Ordinal);

        var campos = Pareja();
        campos["Categoria"] = "Cat40";
        campos["Reubicar"] = "false";
        await PostAsync(cliente, "/inscribirse?torneo=31400", campos);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"categoria\":\"Cat40\",\"aceptaReubicacion\":false", post.Cuerpo, StringComparison.Ordinal);
    }

    private const string Menores = """
        {"idTorneo":31400,"torneo":"TyC de prueba","finInscripcion":"2031-01-20T23:45:00","abierta":true,"motivo":null,
         "soloUnJugador":false,"maxObservaciones":0,"anioMin":2012,"anioMax":2024,"informacion":null,"condiciones":null,"veteranos":false,"menores":true,
         "cuotas":[{"genero":"M","nombre":"Infantil masculina","cuota":19,"categoria":"INFANTIL","anioMin":2012,"anioMax":2024},
                   {"genero":"M","nombre":"Alevín masculina","cuota":19,"categoria":"ALEVIN","anioMin":2014,"anioMax":2024},
                   {"genero":"F","nombre":"Alevín femenina","cuota":19,"categoria":"ALEVIN","anioMin":2014,"anioMax":2024}]}
        """;

    [Fact]
    public async Task En_menores_se_elige_la_categoria_y_no_se_pide_DNI_ni_reubicacion()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Menores)
            .Responde(HttpMethod.Post, Base + "torneos/31400", Creada, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        html = WebUtility.HtmlDecode(html);

        Assert.Contains("Cuota por jugador/a: 19 €, en todas las categorías.", html, StringComparison.Ordinal);
        Assert.Contains("value=\"ALEVIN\" data-rangos=\"M:2014:2024 F:2014:2024\">Alevín · nacidos/as desde 2014</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(".Dni\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Reubicar\"", html, StringComparison.Ordinal);

        var campos = Pareja();
        campos.Remove("Jugador1.Dni");
        campos.Remove("Jugador2.Dni");
        campos["Categoria"] = "ALEVIN";
        var pago = WebUtility.HtmlDecode(await PostAsync(cliente, "/inscribirse?torneo=31400", campos));
        Assert.Contains("Las licencias y las fechas de nacimiento coinciden", pago, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"categoria\":\"ALEVIN\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_menores_sin_pasarela_lleva_a_la_web_del_circuito()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario",
            Menores.Replace("\"abierta\":true,\"motivo\":null", "\"abierta\":false,\"motivo\":\"sin-pago\"", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400");
        Assert.Contains("href=\"http://circuitomenores.padelfederacion.es/Campeonato?IdTorneo=31400\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task El_nombre_del_torneo_no_ensena_entidades_HTML(bool abierta)
    {
        const string guardado = "&#128226;CANCELADO  &#10060; CIRCUITO & CIA (cÓRDOBA)";
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario",
            Formulario(abierta, abierta ? null : "cerrada").Replace("Open de prueba", guardado, StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400");

        Assert.DoesNotContain("&amp;#", html, StringComparison.Ordinal);
        Assert.Contains("📢CANCELADO  ❌ CIRCUITO & CIA (cÓRDOBA)", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_absoluto_no_se_pide_categoria_ni_reubicacion()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario());
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400");
        Assert.DoesNotContain("name=\"Categoria\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Reubicar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_aceptar_la_privacidad_no_llama_a_la_api()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario());
        using var web = new FabricaWeb(api);
        var campos = Pareja();
        campos.Remove("AceptaPrivacidad");
        var html = await PostAsync(web.CreateClient(), "/inscribirse?torneo=31400", campos);

        Assert.Contains("aceptar la política de privacidad", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Theory]
    [InlineData("cancelado", "Este torneo se ha cancelado")]
    [InlineData("cerrada", "La inscripción cerró el 20 de enero")]
    [InlineData("liga", "mailto:competicion@padelfederacion.es")]
    [InlineData("web-actual", "Inscribirme en la web actual")]
    [InlineData("sin-pago", "Inscribirme en la web actual")]
    public async Task Si_no_esta_abierta_aqui_no_hay_formulario(string motivo, string texto)
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario(abierta: false, motivo: motivo));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400");

        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Jugador1.Licencia\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Rellena los datos de la pareja tal y como", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
    }

    /// <summary>En la web actual, enviando los datos directamente, se podía inscribir y pagar con el plazo cerrado.</summary>
    [Fact]
    public async Task Con_el_plazo_cerrado_enviar_los_datos_no_inscribe()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario());
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, abierto) = await GetAsync(cliente, "/inscribirse?torneo=31400");
        Assert.Contains("Rellena los datos de la pareja tal y como", WebUtility.HtmlDecode(abierto), StringComparison.Ordinal);

        api.Responde(Base + "torneos/31400/formulario", Formulario(abierta: false, motivo: "cerrada"));   // cierra con el formulario abierto
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>(Pareja())
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(Token().Match(abierto).Groups[1].Value),
        });
        var html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/inscribirse?torneo=31400", UriKind.Relative), cuerpo)).Content.ReadAsStringAsync());
        Assert.Contains("La inscripción cerró el 20 de enero", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task En_la_inscripcion_individual_no_hay_jugador_2()
    {
        var api = new ApiFalsa().Responde(Base + "torneos/31400/formulario", Formulario(solo: true));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscribirse?torneo=31400");

        Assert.Contains("Inscripción individual", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Jugador2.Licencia\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_vuelta_de_Redsys_confirma_el_pago_con_su_firma()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "pago/confirmacion", """
            {"idInscripcion":5001,"idTorneo":31400,"torneo":"Open de prueba","pagada":true,"codigo":"31400-5001-1234",
             "jugadores":["ANA PRUEBA","BEA PRUEBA"],"categoria":"Absoluta masculina","importe":50}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscripcion-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc-_");

        Assert.Contains("Inscripción hecha", html, StringComparison.Ordinal);
        Assert.Contains("31400-5001-1234", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"parametros\":\"eyJ9\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"firma\":\"abc-_\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_pago_denegado_o_sin_firma_no_da_la_inscripcion()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "pago/confirmacion", """
            {"idInscripcion":5001,"idTorneo":31400,"torneo":"Open de prueba","pagada":false,"codigo":null,"jugadores":[],"categoria":null,"importe":null}
            """);
        using var web = new FabricaWeb(api);
        var (_, denegado) = await GetAsync(web.CreateClient(), "/inscripcion-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc");
        Assert.Contains("El pago no se ha completado", denegado, StringComparison.Ordinal);
        Assert.Contains("href=\"inscribirse?torneo=31400\"", denegado, StringComparison.Ordinal);

        var (_, sinNada) = await GetAsync(web.CreateClient(), "/inscripcion-pago");
        Assert.Contains("No reconocemos este pago", sinNada, StringComparison.Ordinal);
        Assert.Single(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Si_el_banco_cobra_otro_importe_no_dice_que_no_se_ha_cobrado_ni_ofrece_volver_a_pagar()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "pago/confirmacion", """
            {"idInscripcion":5001,"idTorneo":31400,"torneo":"Open de prueba","pagada":false,"codigo":null,"jugadores":[],"categoria":null,"importe":50,"cobradaSinContar":true}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscripcion-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc");

        Assert.Contains("No volváis a pagar", html, StringComparison.Ordinal);
        Assert.Contains("tel:+34915103400", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No se os ha cobrado nada", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"inscribirse?torneo=31400\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_pareja_sigue_en_la_lista_sin_pagar_se_vuelve_a_su_pago_y_no_al_formulario()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "pago/confirmacion", """
            {"idInscripcion":5001,"idTorneo":31400,"torneo":"Open de prueba","pagada":false,"codigo":null,"jugadores":[],"categoria":null,"importe":50,"porPagar":true}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/inscripcion-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc");

        Assert.Contains("El pago no se ha completado", html, StringComparison.Ordinal);
        Assert.Contains("No se os ha cobrado nada", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pagar-inscripcion?torneo=31400&amp;pareja=5001\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"inscribirse?torneo=", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
