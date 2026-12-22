using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Pago de varios equipos de una federación en la Copa (<c>/pago-copa</c>, antes Copa_AbonoFed.asp). Si cada equipo está
/// pagado solo lo ve su federación, con su clave (norma de la FEP del 22/12/2026).
/// </summary>
public sealed partial class PagoCopaTests
{
    private const string Base = "/api/v1/competicion/equipos/pagos/copa/28854";

    private const string SinElegir = """
        {"idTorneo":28854,"torneo":"COPA DE ESPAÑA DE LIGAS AUTONÓMICAS","federaciones":[{"id":1,"nombre":"FEDERACIÓN MADRILEÑA"},{"id":2,"nombre":"FEDERACIÓN CATALANA"}],
         "federacion":null,"equipos":[],"disponible":true}
        """;

    /// <summary>La elegida sin la clave: la API no da sus equipos.</summary>
    private const string Publica = """
        {"idTorneo":28854,"torneo":"COPA DE ESPAÑA DE LIGAS AUTONÓMICAS","federaciones":[{"id":1,"nombre":"FEDERACIÓN MADRILEÑA"},{"id":2,"nombre":"FEDERACIÓN CATALANA"}],
         "federacion":{"id":1,"nombre":"FEDERACIÓN MADRILEÑA"},"equipos":[],"disponible":true}
        """;

    private const string Madrid = """
        {"idTorneo":28854,"torneo":"COPA DE ESPAÑA DE LIGAS AUTONÓMICAS","federaciones":[{"id":1,"nombre":"FEDERACIÓN MADRILEÑA"},{"id":2,"nombre":"FEDERACIÓN CATALANA"}],
         "federacion":{"id":1,"nombre":"FEDERACIÓN MADRILEÑA"},
         "equipos":[{"id":801,"nombre":"MADRID 1","genero":"Masculino","categoria":"Primera categoría","cuota":160,"pagado":false,"sePuedePagar":true},
                    {"id":802,"nombre":"MADRID 2","genero":"Femenino","categoria":"Segunda categoría","cuota":160,"pagado":true,"sePuedePagar":false}],
         "disponible":true}
        """;

    private const string Preparado = """
        {"tipo":"copa","id":1,"idTorneo":28854,"torneo":"COPA DE ESPAÑA DE LIGAS AUTONÓMICAS","concepto":"1 equipo de FEDERACIÓN MADRILEÑA en la Copa","importe":160,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJ9","firma":"FIRMA"}}
        """;

    private static async Task<string> TextoAsync(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    /// <summary>Entra con la clave de la federación 1 (con el token de la página).</summary>
    private static async Task<string> EntrarAsync(HttpClient cliente, string clave)
    {
        var pagina = await TextoAsync(await cliente.GetAsync(new Uri("/pago-copa?torneo=28854&federacion=1", UriKind.Relative)));
        var token = WebUtility.HtmlDecode(Token().Match(pagina).Groups[1].Value);
        return await TextoAsync(await cliente.PostAsync(new Uri("/pago-copa?torneo=28854&handler=entrar", UriKind.Relative), new FormUrlEncodedContent(
            [new("federacion", "1"), new("Clave", clave), new("__RequestVerificationToken", token)])));
    }

    [Fact]
    public async Task Sin_la_clave_de_la_federacion_no_se_ven_sus_equipos_ni_si_estan_pagados()
    {
        var api = new ApiFalsa().Responde(Base, SinElegir).Responde(Base + "?federacion=1", Publica)
            .Responde(HttpMethod.Post, Base + "/federacion", """{"status":400,"detail":"La clave no es la de esta federación en este torneo."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var sinElegir = await TextoAsync(await cliente.GetAsync(new Uri("/pago-copa?torneo=28854", UriKind.Relative)));
        Assert.Contains("<option value=\"1\">FEDERACIÓN MADRILEÑA</option>", sinElegir, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Equipos\"", sinElegir, StringComparison.Ordinal);

        // Con la dirección antigua (Copa_AbonoFed.asp?idtorneo=…&fed=…) se elige la federación, pero hay que entrar con su clave.
        var html = await TextoAsync(await cliente.GetAsync(new Uri("/Copa_AbonoFed.asp?idtorneo=28854&fed=1", UriKind.Relative)));
        Assert.Contains("<option value=\"1\" selected=\"selected\">FEDERACIÓN MADRILEÑA</option>", html, StringComparison.Ordinal);
        Assert.Contains("handler=entrar", html, StringComparison.Ordinal);
        Assert.Contains("Clave de la federación en este torneo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Equipos\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("✓ Pagado", html, StringComparison.Ordinal);

        var mal = await EntrarAsync(cliente, "OTRA");
        Assert.Contains("La clave no es la de esta federación en este torneo.", mal, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Equipos\"", mal, StringComparison.Ordinal);
        Assert.Contains("\"clave\":\"OTRA\"", Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_lista_sus_equipos_si_estan_pagados_y_los_eliminados()
    {
        var conEliminados = Madrid.Replace("\"disponible\":true", "\"disponible\":true,\"inscripcionAbierta\":true,\"eliminados\":[{\"id\":805,\"nombre\":\"MADRID 5\",\"genero\":\"Masculino\",\"categoria\":\"Primera categoría\",\"cuota\":null,\"pagado\":false,\"sePuedePagar\":false}]", StringComparison.Ordinal);
        var api = new ApiFalsa().Responde(Base + "?federacion=1", Publica).Responde(HttpMethod.Post, Base + "/federacion", conEliminados);
        using var web = new FabricaWeb(api);

        var html = await EntrarAsync(web.CreateClient(), "FED-1");

        Assert.Contains("Equipos de FEDERACIÓN MADRILEÑA", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Equipos\" value=\"801\" data-cuota=\"160\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("value=\"802\"", html, StringComparison.Ordinal);
        Assert.Contains("✓ Pagado", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"Clave\" value=\"FED-1\">", html, StringComparison.Ordinal);   // para pagar después
        Assert.Contains("Pagar los equipos marcados</button>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Justificante\"", html, StringComparison.Ordinal);   // sin cuenta, solo con tarjeta
        // Los eliminados porque el pago no se completó, con la opción de volver a inscribirlos hasta el cierre.
        Assert.Contains("Equipos eliminados", html, StringComparison.Ordinal);
        Assert.Contains("<b>MADRID 5</b>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"crear-equipo?torneo=28854\">Volver a inscribir un equipo</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Por_transferencia_manda_los_marcados_con_la_clave_de_la_federacion_y_el_justificante()
    {
        var conCuenta = Madrid.Replace("\"disponible\":true", "\"disponible\":true,\"conTarjeta\":true,\"cuenta\":\"ES00 0000\"", StringComparison.Ordinal);
        var api = new ApiFalsa().Responde(Base + "?federacion=1", Publica).Responde(HttpMethod.Post, Base + "/federacion", conCuenta)
            .Responde(HttpMethod.Post, Base + "/transferencia", """
                {"id":1,"idTorneo":28854,"torneo":"COPA","nombre":"1 equipo de FEDERACIÓN MADRILEÑA en la Copa","importe":160,"emailEnviado":true}
                """, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var pagina = await EntrarAsync(cliente, "FED-1");
        Assert.Contains("ES00 0000", pagina, StringComparison.Ordinal);
        var token = WebUtility.HtmlDecode(Token().Match(pagina).Groups[1].Value);
        async Task<string> Mandar(string clave)
        {
            using var form = new MultipartFormDataContent
            {
                { new StringContent(token), "__RequestVerificationToken" }, { new StringContent("801"), "Equipos" }, { new StringContent("T"), "FormaPago" },
                { new StringContent(clave), "Clave" }, { new ByteArrayContent("%PDF-1.7 justificante"u8.ToArray()), "Justificante", "pago.pdf" },
            };
            return await TextoAsync(await cliente.PostAsync(new Uri("/pago-copa?torneo=28854&federacion=1", UriKind.Relative), form));
        }

        Assert.Contains("Escribe la clave de la federación", await Mandar(""), StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.EndsWith("/transferencia", StringComparison.Ordinal));

        Assert.Contains("Justificante recibido", await Mandar("FED-1"), StringComparison.Ordinal);
        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta.EndsWith("/transferencia", StringComparison.Ordinal)).Cuerpo;
        Assert.Contains("FED-1", cuerpo, StringComparison.Ordinal);
        Assert.Contains("801", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Paga_los_marcados_con_la_clave_y_da_el_formulario_de_Redsys()
    {
        var api = new ApiFalsa().Responde(Base + "?federacion=1", Publica).Responde(HttpMethod.Post, Base + "/federacion", Madrid)
            .Responde(HttpMethod.Post, Base, Preparado, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var pagina = await EntrarAsync(cliente, "FED-1");
        var token = Token().Match(pagina);
        Assert.True(token.Success);

        var r = await cliente.PostAsync(new Uri("/pago-copa?torneo=28854&federacion=1", UriKind.Relative), new FormUrlEncodedContent(
            [new("Equipos", "801"), new("Clave", "FED-1"), new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value))]));
        var html = await TextoAsync(r);

        Assert.Contains("1 equipo de FEDERACIÓN MADRILEÑA en la Copa", html, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 160 € con tarjeta", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST" && p.Ruta.EndsWith("/28854", StringComparison.Ordinal));
        Assert.Contains("\"idFederacion\":1", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"equipos\":[801]", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"clave\":\"FED-1\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_que_no_es_de_la_Copa_lo_dice()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/competicion/equipos/pagos/copa/30153", """{"status":404}""", HttpStatusCode.NotFound));
        var r = await web.CreateClient().GetAsync(new Uri("/pago-copa?torneo=30153", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Contains("Este torneo no tiene pago por federación", await TextoAsync(r), StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_vuelta_de_Redsys_de_la_Copa_dice_que_estan_pagados()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/competicion/equipos/pagos/confirmacion", """
            {"tipo":"copa","id":801,"idTorneo":28854,"torneo":"COPA","concepto":"2 equipos de la Copa","importe":320,"pagado":true}
            """);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(
            new Uri("/pago-equipos?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc", UriKind.Relative)));

        Assert.Contains("Pago completado", html, StringComparison.Ordinal);
        Assert.Contains("Los equipos constan como pagados", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(",\"idFederacion\":1", "pago-copa?torneo=28854&amp;federacion=1")]
    [InlineData("", "pago-copa?torneo=28854\"")]
    public async Task Si_el_banco_rechaza_la_Copa_se_vuelve_a_intentar_con_la_federacion_elegida(string federacion, string enlace)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/competicion/equipos/pagos/confirmacion",
            "{\"tipo\":\"copa\",\"id\":801,\"idTorneo\":28854,\"torneo\":\"COPA\",\"concepto\":\"2 equipos de la Copa\",\"importe\":320,\"pagado\":false" + federacion + "}");
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(
            new Uri("/pago-equipos?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc", UriKind.Relative)));

        Assert.Contains("El pago no se ha completado", html, StringComparison.Ordinal);
        Assert.Contains("href=\"" + enlace, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_pago_de_la_Copa_no_se_completa_dice_que_equipos_se_han_eliminado()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/competicion/equipos/pagos/confirmacion", """
            {"tipo":"copa","id":801,"idTorneo":28854,"torneo":"COPA","concepto":"2 equipos de la Copa","importe":320,"pagado":false,"idFederacion":1,
             "motivo":"El banco ha denegado la operación.","eliminados":["MADRID 1","MADRID 2"]}
            """);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(
            new Uri("/pago-equipos?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc", UriKind.Relative)));

        Assert.Contains("El pago no se ha completado", html, StringComparison.Ordinal);
        Assert.Contains("han quedado eliminados estos equipos: <b>MADRID 1, MADRID 2</b>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"crear-equipo?torneo=28854\">Volver a inscribir un equipo</a>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-copa?torneo=28854&amp;federacion=1\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Puedes volver a intentarlo", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
