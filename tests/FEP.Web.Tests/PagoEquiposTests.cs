using System.Net;

namespace FEP.Web.Tests;

/// <summary>
/// Pago con tarjeta de los torneos por equipos (<c>/pago-equipos</c>): preinscripción del club (antes Camp_Equipos_TPV.asp) y
/// cuota de cada equipo (antes Camp_Liga_TPV.asp).
/// </summary>
public sealed class PagoEquiposTests
{
    private const string Base = "/api/v1/competicion/equipos/pagos";

    private const string Preparado = """
        {"tipo":"equipo","id":10,"idTorneo":30153,"torneo":"CTO. EQUIPOS","concepto":"Cuota del equipo LOS DE PRUEBA","importe":60,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJEU19NRVJDSEFOVF9PUkRFUiI6IjQxMDEifQ==","firma":"FIRMA+/="}}
        """;

    private static async Task<string> TextoAsync(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private static Task<HttpResponseMessage> PagarAsync(HttpClient cliente, string tipo, string id) =>
        cliente.PostAsync(new Uri("/pago-equipos", UriKind.Relative), new FormUrlEncodedContent(new Dictionary<string, string> { ["Tipo"] = tipo, ["Id"] = id }));

    [Fact]
    public async Task El_enlace_no_crea_el_pedido_hasta_pulsar_el_boton()
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative)));

        Assert.Contains("Pagar la preinscripción del club con tarjeta", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Id\" value=\"7\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Al_pulsar_da_el_formulario_de_Redsys_con_el_importe()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/equipos/10", Preparado, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await PagarAsync(web.CreateClient(), "equipo", "10"));

        Assert.Contains("Cuota del equipo LOS DE PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Ds_Signature\" value=\"FIRMA&#x2B;/=\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 60 € con tarjeta", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lo_ya_pagado_no_se_vuelve_a_cobrar()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/preinscripciones/7",
            """{"title":"No se puede pagar","status":409,"detail":"Esta preinscripción ya está pagada.","motivo":"ya-pagado"}""", HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await PagarAsync(web.CreateClient(), "preinscripcion", "7"));

        Assert.Contains("Esta preinscripción ya está pagada. No hace falta pagar otra vez.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ds_Signature", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_vuelta_de_Redsys_se_confirma_con_su_firma()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/confirmacion", """
            {"tipo":"equipo","id":10,"idTorneo":30153,"torneo":"CTO. EQUIPOS","concepto":"Cuota del equipo LOS DE PRUEBA","importe":60,"pagado":true}
            """);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(
            new Uri("/pago-equipos?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc-_", UriKind.Relative)));

        Assert.Contains("Pago completado", html, StringComparison.Ordinal);
        Assert.Contains("La cuota del equipo consta como pagada", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"firma\":\"abc-_\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_pago_denegado_deja_volver_a_intentarlo()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/confirmacion", """
            {"tipo":"preinscripcion","id":7,"idTorneo":30153,"torneo":"CTO. EQUIPOS","concepto":"Preinscripción de CLUB UNO","importe":120,"pagado":false}
            """);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().PostAsync(new Uri("/pago-equipos", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["Ds_SignatureVersion"] = "HMAC_SHA256_V1", ["Ds_MerchantParameters"] = "eyJ9", ["Ds_Signature"] = "abc" })));

        Assert.Contains("El pago no se ha completado", html, StringComparison.Ordinal);
        Assert.Contains("Volver a intentarlo", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"", html, StringComparison.Ordinal);
    }
}
