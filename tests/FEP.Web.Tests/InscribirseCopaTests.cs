using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Copa por parejas: inscribe la federación con su clave y los jugadores pagan con el código (antes Camp_Parejas_Copa.asp).</summary>
public sealed partial class InscribirseCopaTests
{
    private const string Base = "/api/v1/competicion/inscripciones/parejas/torneos/31400";

    private const string Formulario = """
        {"idTorneo":31400,"torneo":"Copa de prueba","finInscripcion":"2031-01-20T23:45:00","abierta":true,"motivo":null,"soloUnJugador":false,
         "maxObservaciones":0,"anioMin":null,"anioMax":null,"informacion":null,"condiciones":null,
         "cuotas":[{"genero":"M","nombre":"Absoluta masculina","cuota":22}],
         "federaciones":[{"id":1,"nombre":"Federación Andaluza"},{"id":13,"nombre":"Federación Madrileña"}]}
        """;

    private static string Creada(bool aviso) => $$"""
        {"idInscripcion":5001,"idTorneo":31400,"torneo":"Copa de prueba","categoria":"Absoluta masculina","jugadores":["ANA PRUEBA","BEA PRUEBA"],"importe":44,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"abc","firma":"def"},"avisoPago":{{(aviso ? "true" : "false")}}}
        """;

    private static async Task<string> PostAsync(HttpClient cliente, Dictionary<string, string> campos)
    {
        var ruta = new Uri("/inscribirse?torneo=31400", UriKind.Relative);
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(Token().Match(await cliente.GetStringAsync(ruta)).Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(ruta, cuerpo);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    private static Dictionary<string, string> Pareja() => new()
    {
        ["Federacion"] = "13", ["ClaveFederacion"] = " CLAVE-INVENTADA ",
        ["Jugador1.Licencia"] = "1001", ["Jugador1.Dni"] = "12345678Z", ["Jugador1.FechaNacimiento"] = "1990-05-03",
        ["Jugador1.Movil"] = "600000000", ["Jugador1.Email"] = "ana@ejemplo.test",
        ["Jugador2.Licencia"] = "1002", ["Jugador2.Dni"] = "X1234567L", ["Jugador2.FechaNacimiento"] = "1992-01-09", ["AceptaPrivacidad"] = "true",
        ["Jugador2.Email"] = "bea@ejemplo.test",
    };

    [Fact]
    public async Task Sin_claves_todavia_no_se_puede_inscribir_ni_se_manda_a_la_web_actual()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario.Replace("\"abierta\":true,\"motivo\":null", "\"abierta\":false,\"motivo\":\"sin-claves\"", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync(new Uri("/inscribirse?torneo=31400", UriKind.Relative)));
        Assert.Contains("la inscripción aún no está preparada", html, StringComparison.Ordinal);
        Assert.DoesNotContain("web actual", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Jugador1.Licencia\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_federacion_inscribe_con_su_clave_y_se_dice_que_la_pareja_tiene_el_enlace()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario).Responde(HttpMethod.Post, Base, Creada(true), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var html = WebUtility.HtmlDecode(await cliente.GetStringAsync(new Uri("/inscribirse?torneo=31400", UriKind.Relative)));
        Assert.Contains("inscribe la federación autonómica", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"13\">Federación Madrileña</option>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"ClaveFederacion\" type=\"password\"", html, StringComparison.Ordinal);

        var pago = await PostAsync(cliente, Pareja());
        Assert.Contains("Email enviado a la pareja", pago, StringComparison.Ordinal);
        Assert.Contains("Pagar 44 € con tarjeta", pago, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"idFederacion\":13,\"claveFederacion\":\"CLAVE-INVENTADA\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_mal_se_dice_y_no_se_vuelve_a_pintar()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario)
            .Responde(HttpMethod.Post, Base, """{"detail":"La clave no es la de esta federación en este torneo."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), Pareja());
        Assert.Contains("La clave no es la de esta federación en este torneo.", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"13\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("CLAVE-INVENTADA", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_el_codigo_del_email_los_jugadores_pagan()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario).Responde(HttpMethod.Post, Base + "/pago", Creada(false), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync(new Uri("/inscribirse?torneo=31400&codigo=31400-5001-1234", UriKind.Relative)));
        Assert.Contains("Vuestra federación os ha inscrito", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 44 € con tarjeta", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"ClaveFederacion\"", html, StringComparison.Ordinal);
        Assert.Contains("\"codigo\":\"31400-5001-1234\"", Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_ya_esta_pagada_se_dice_sin_boton_de_pago()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario)
            .Responde(HttpMethod.Post, Base + "/pago", """{"detail":"Esta inscripción ya está pagada.","motivo":"pagada"}""", HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync(new Uri("/inscribirse?torneo=31400&codigo=31400-5001-1234", UriKind.Relative)));
        Assert.Contains("Esta inscripción ya está pagada.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ds_Signature", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Jugador1.Licencia\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_ficha_dice_que_inscribe_la_federacion()
    {
        var api = ApiFalsa.ConDatos().Responde("/api/v1/competicion/torneos/29912", """
            {"id":29912,"federacion":0,"nombre":"Copa de prueba","fechaInicio":"2026-12-20","fechaFin":"2026-12-22","finInscripcion":"2026-12-12T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":true,"inscripcionWeb":true,"copaParejas":true,
             "categorias":[{"id":"ABSOLUTO","nombre":"ABSOLUTO","genero":"M","cuota":22}]}
            """);
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync(new Uri("/torneo?id=29912", UriKind.Relative)));
        Assert.Contains("href=\"inscribirse?torneo=29912\">Inscribir una pareja</a>", html, StringComparison.Ordinal);
        Assert.Contains("inscribe la federación autonómica, con su clave", html, StringComparison.Ordinal);
        Assert.Contains("cuando la inscribe su federación", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
