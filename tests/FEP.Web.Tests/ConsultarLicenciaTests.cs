using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Web.Licencias;

namespace FEP.Web.Tests;

/// <summary>«Consultar tu licencia» (consultar-licencia): acceso, ficha, cambios y carné. Datos inventados.</summary>
public sealed partial class ConsultarLicenciaTests
{
    private const string Ruta = "/api/v1/licencias/consulta";
    private const string RutaFoto = "/gESTION/Fotos/990201.jpg";

    private const string Ficha = """
        {"nombre":"ROSA PRUEBA EJEMPLO","anio":2026,"fotoUrl":"https://www.padelfederacion.es/gESTION/Fotos/990201.jpg",
         "datos":{"dni":"00000001R","nombre":"ROSA","apellido1":"PRUEBA","apellido2":"EJEMPLO","genero":"F","fechaNacimiento":"1985-01-01",
           "domicilio":"C/ Inventada 1","codigoPostal":"26000","localidad":"Logroño","provincia":"La Rioja","comunidad":"La Rioja","telefono":null,
           "movil":"600000001","email":"rosa@example.test","formaPago":"Domiciliación","cuenta":"•••• 4567"},
         "licencias":[{"tipo":"J","numero":990201,"ultimoAnio":2026,"tramitada":true,"federacion":"Federación de Prueba","categoria":"Absoluta","clubAutonomico":"CLUB UNO"},
           {"tipo":"T","numero":5001,"ultimoAnio":2025,"tramitada":false,"federacion":"Federación de Prueba","tipoTecnico":"Monitor","prelicencia":false}],
         "recibeComunicaciones":true,
         "clubNacional":{"nombre":"CLUB DOS","sePuedeCambiar":true,"motivo":null,"clubes":[{"idClub":"0500003","nombre":"CLUB TRES","localidad":"Haro"}]},
         "carne":{"disponible":true,"motivo":null,"licencia":990201,"validoHasta":"2026-12-31","expide":"PRUEBA"},
         "sanciones":[{"fecha":"2025-03-02","torneo":"TORNEO UNO","sancion":"No presentado","inhabilitaNacional":true,"inhabilitaProvincial":false}],
         "inscripciones":[{"idTorneo":31320,"torneo":"TORNEO ABIERTO","categoria":"Absoluta","fechaInicio":"2026-12-11","fechaFin":"2026-12-13","finInscripcion":null,"estado":"abierta"}],
         "historico":[{"idTorneo":31292,"torneo":"TORNEO JUGADO","fechaFin":"2026-11-22","categoria":"Absoluta","nivel":"Primera","ronda":"Semifinalista"}]}
        """;

    private static ApiFalsa Api() => new ApiFalsa().Responde(HttpMethod.Post, Ruta, Ficha).Responde(HttpMethod.Post, Ruta + "/cambios", Ficha);

    private static async Task<HttpResponseMessage> EnviarAsync(ApiFalsa api, string? accion = null, params (string Campo, string Valor)[] campos)
    {
        var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var html = await (await cliente.GetAsync(new Uri("/consultar-licencia", UriKind.Relative))).Content.ReadAsStringAsync();
        var datos = new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(Token().Match(html).Groups[1].Value), ["Licencia"] = "990201", ["Clave"] = "ClaveR1x",
        };
        foreach (var (campo, valor) in campos)
        {
            datos[campo] = valor;
        }

        using var cuerpo = new FormUrlEncodedContent(datos);
        return await cliente.PostAsync(new Uri("/consultar-licencia" + (accion is null ? "" : "?handler=" + accion), UriKind.Relative), cuerpo);
    }

    private static async Task<string> HtmlAsync(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Pide_la_licencia_y_la_clave_sin_llamar_a_la_api()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var r = await web.CreateClient().GetAsync(new Uri("/consultar-licencia", UriKind.Relative));
        var html = await HtmlAsync(r);

        Assert.Contains("name=\"Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"password\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.StartsWith(Ruta, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Ensena_la_ficha_completa_y_no_se_guarda_en_cache_ni_en_una_cookie()
    {
        var api = Api();
        var r = await EnviarAsync(api);
        var html = await HtmlAsync(r);

        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.False(r.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.Contains("990201", StringComparison.Ordinal)));
        foreach (var texto in new[]
        {
            "ROSA PRUEBA EJEMPLO", "990201", "00000001R", "Domiciliación •••• 4567", "CLUB UNO", "CLUB DOS", "Monitor", "Sin tramitar en 2026", "No presentado",
            "TORNEO ABIERTO", "Inscripción abierta", "TORNEO JUGADO", "Semifinalista", "href=\"estadisticas?id=990201\"", "Descargar el carné de 2026", "CLUB TRES (Haro)",
        })
        {
            Assert.Contains(texto, html, StringComparison.Ordinal);
        }

        var peticion = Assert.Single(api.Peticiones, p => p.Ruta == Ruta);
        Assert.False(string.IsNullOrEmpty(peticion.Ip));
    }

    [Fact]
    public async Task Con_la_clave_mal_lo_dice_y_no_devuelve_la_clave_escrita()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta,
            """{"status":401,"detail":"El número de licencia o la clave personal no son correctos."}""", HttpStatusCode.Unauthorized);
        var html = await HtmlAsync(await EnviarAsync(api));

        Assert.Contains("no son correctos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ClaveR1x", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_api_no_responde_lo_dice()
    {
        Assert.Contains("Ahora mismo no se puede consultar", await HtmlAsync(await EnviarAsync(new ApiFalsa { Caida = true })), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Comunicaciones", "", "", "recibeComunicaciones", "false", "Ya no recibirás")]
    [InlineData("Comunicaciones", "Comunicaciones", "true", "recibeComunicaciones", "true", "Recibirás")]
    [InlineData("Club", "IdClub", "0500003", "idClubNacional", "0500003", "Tu club de competición nacional se ha cambiado")]
    public async Task Cada_cambio_manda_solo_lo_suyo(string accion, string campo, string valor, string propiedad, string esperado, string mensaje)
    {
        var api = Api();
        var html = await HtmlAsync(await EnviarAsync(api, accion, campo.Length == 0 ? [] : [(campo, valor)]));

        Assert.Contains(mensaje, html, StringComparison.Ordinal);
        var cuerpo = JsonDocument.Parse(Assert.Single(api.Peticiones, p => p.Ruta == Ruta + "/cambios").Cuerpo!).RootElement;
        Assert.Equal(esperado, cuerpo.GetProperty(propiedad).ToString(), ignoreCase: true);
        Assert.Equal(2, cuerpo.EnumerateObject().Count(p => p.Name is not ("licencia" or "clave") && p.Value.ValueKind == JsonValueKind.Null));
    }

    [Fact]
    public async Task El_cambio_de_club_avisa_de_que_es_uno_al_ano()
    {
        var html = await HtmlAsync(await EnviarAsync(Api()));
        Assert.Contains("una vez al año", html, StringComparison.Ordinal);
        Assert.Contains("este año no podré volver a cambiarlo", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"nombre\":null,\"sePuedeCambiar\":true,\"motivo\":null", "Elegir el club")]   // el primero no gasta el cambio
    [InlineData("\"nombre\":\"CLUB DOS\",\"sePuedeCambiar\":false,\"motivo\":\"Ya cambiaste de club\"", "Ya cambiaste de club")]
    public async Task Sin_club_o_sin_poder_cambiarlo_no_pide_aceptar_el_aviso(string club, string esperado)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta, Ficha.Replace(
            "\"nombre\":\"CLUB DOS\",\"sePuedeCambiar\":true,\"motivo\":null", club, StringComparison.Ordinal));
        var html = await HtmlAsync(await EnviarAsync(api));
        Assert.Contains(esperado, html, StringComparison.Ordinal);
        Assert.DoesNotContain("no podré volver a cambiarlo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Al_cambiar_la_clave_la_pagina_sigue_con_la_nueva()
    {
        var html = await HtmlAsync(await EnviarAsync(Api(), "Clave", ("ClaveNueva", "Nueva2026"), ("ClaveRepetida", "Nueva2026")));

        Assert.Contains("Tu clave personal se ha cambiado", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\" value=\"Nueva2026\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ClaveR1x", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_las_claves_nuevas_no_son_iguales_no_cambia_nada()
    {
        var api = Api();
        var html = await HtmlAsync(await EnviarAsync(api, "Clave", ("ClaveNueva", "Nueva2026"), ("ClaveRepetida", "Nueva2027")));

        Assert.Contains("no son iguales", html, StringComparison.Ordinal);
        Assert.Contains("ROSA PRUEBA EJEMPLO", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta == Ruta + "/cambios");
    }

    [Fact]
    public async Task Si_la_api_rechaza_el_cambio_ensena_el_motivo_con_la_ficha_y_la_clave_de_siempre()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta, Ficha)
            .Responde(HttpMethod.Post, Ruta + "/cambios", """{"status":400,"detail":"La clave nueva no vale."}""", HttpStatusCode.BadRequest);
        var html = await HtmlAsync(await EnviarAsync(api, "Clave", ("ClaveNueva", "corta"), ("ClaveRepetida", "corta")));

        Assert.Contains("La clave nueva no vale.", html, StringComparison.Ordinal);
        Assert.Contains("ROSA PRUEBA EJEMPLO", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\" value=\"ClaveR1x\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_carne_se_descarga_en_pdf_aunque_la_foto_no_se_pueda_usar()
    {
        var api = Api();   // la foto responde 404
        var r = await EnviarAsync(api, "Carne");
        var pdf = await r.Content.ReadAsByteArrayAsync();

        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
        Assert.Equal("carne-fep-2026-990201.pdf", r.Content.Headers.ContentDisposition?.FileName);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdf, 0, 8), StringComparison.Ordinal);
        Assert.Contains(api.Peticiones, p => p.Ruta == RutaFoto);
    }

    [Fact]
    public void El_carne_lleva_los_datos_de_la_tarjeta_de_la_app()
    {
        var pdf = PdfCarne.Crear(
            new FichaLicenciaWeb("", 2026, null,
                new DatosFichaWeb("", "ROSA", "PRUEBA-UNO", "DE LA O", "F", null, null, null, null, null, null, null, null, null, null, null),
                [new LicenciaFichaWeb("J", 990201, 2026, true, "FEDERACION DE PADEL DE LA RIOJA", "SENIOR", "C.D. CLUB UNO", null, null)], false, null,
                new CarneLicenciaWeb(true, null, 990201, new DateOnly(2026, 12, 31), "ESPAÑOLA"), [], [], []), null);

        var texto = Encoding.Latin1.GetString(pdf);
        var inicio = texto.IndexOf("stream\n", texto.IndexOf("\n10 0 obj", StringComparison.Ordinal), StringComparison.Ordinal) + 7;
        using var z = new ZLibStream(new MemoryStream(pdf, inicio, pdf.Length - inicio), CompressionMode.Decompress);
        using var lector = new StreamReader(z, Encoding.ASCII);
        var contenido = lector.ReadToEnd();

        foreach (var t in new[]
                 {
                     "(LICENCIA 2026)", "(990 201)", "(Rosa Prueba-Uno de la O)", "SENIOR", "C.D. Club Uno", "(31 dic 2026)", "(Activa)", "La Rioja)",
                     "(Espa\\361ola)", "/I2 Do",
                 })
        {
            Assert.Contains(t, contenido, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Sin_carne_disponible_dice_por_que()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta, Ficha.Replace(
            """{"disponible":true,"motivo":null,"licencia":990201,"validoHasta":"2026-12-31","expide":"PRUEBA"}""",
            """{"disponible":false,"motivo":"El carné solo se puede descargar con una licencia anual."}""", StringComparison.Ordinal));
        var html = await HtmlAsync(await EnviarAsync(api, "Carne"));

        Assert.Contains("con una licencia anual", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Descargar el carné", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Limita_las_peticiones_de_un_mismo_visitante()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var html = await (await cliente.GetAsync(new Uri("/consultar-licencia", UriKind.Relative))).Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Token().Match(html).Groups[1].Value);
        for (var i = 0; i <= LimiteConsultaLicencia.PorMinuto; i++)
        {
            using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Licencia"] = "990201", ["Clave"] = "x" });
            html = await HtmlAsync(await cliente.PostAsync(new Uri("/consultar-licencia", UriKind.Relative), cuerpo));
        }

        Assert.Contains("muchos intentos seguidos", html, StringComparison.Ordinal);
        Assert.Equal(LimiteConsultaLicencia.PorMinuto, api.Peticiones.Count(p => p.Ruta == Ruta));
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
