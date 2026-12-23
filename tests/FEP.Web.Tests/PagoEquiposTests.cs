using System.Net;

namespace FEP.Web.Tests;

/// <summary>
/// Pago de los torneos por equipos (<c>/pago-equipos</c>): preinscripción del club (antes Camp_Equipos_TPV.asp) y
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
        var api = new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente());
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative)));

        Assert.Contains("Pagar 120 € con tarjeta", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Id\" value=\"7\"", html, StringComparison.Ordinal);
        Assert.Contains("Por transferencia bancaria", html, StringComparison.Ordinal);
        Assert.Contains("ES00 0000 0000 0000 0000 0000", html, StringComparison.Ordinal);
        Assert.Contains("está sin finalizar hasta que se pague", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    private static string Pendiente(string estado = "pendiente", bool tarjeta = true) => $$"""
        {"id":7,"idTorneo":30153,"torneo":"CTO. EQUIPOS","nombre":"CLUB UNO","importe":120,"estado":"{{estado}}",
         "cuenta":"ES00 0000 0000 0000 0000 0000","conTarjeta":{{(tarjeta ? "true" : "false")}}}
        """;

    private static async Task<string> MandarJustificanteAsync(HttpClient cliente, string dni, byte[]? justificante)
    {
        using var form = new MultipartFormDataContent { { new StringContent("7"), "Id" }, { new StringContent(dni), "Dni" } };
        if (justificante is not null)
        {
            form.Add(new ByteArrayContent(justificante), "Justificante", "pago.pdf");
        }

        return await TextoAsync(await cliente.PostAsync(new Uri("/pago-equipos?handler=Transferencia", UriKind.Relative), form));
    }

    [Fact]
    public async Task Pasado_el_plazo_para_pagar_no_se_ofrece_ninguna_forma_de_pago()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente("fuera-de-plazo", tarjeta: false)));

        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative)));
        Assert.DoesNotContain("sin finalizar", html, StringComparison.Ordinal);

        Assert.Contains("5 minutos sin completar el pago", html, StringComparison.Ordinal);
        Assert.DoesNotContain("con tarjeta</button>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Justificante\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_preinscripcion_pendiente_se_termina_por_transferencia()
    {
        var api = new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente()).Responde(HttpMethod.Post, Base + "/preinscripciones/7/transferencia",
            """{"id":7,"idTorneo":30153,"torneo":"CTO. EQUIPOS","nombre":"CLUB UNO","importe":120,"emailEnviado":true}""", HttpStatusCode.Created);
        using var web = new FabricaWeb(api);

        Assert.Contains("Adjunta el justificante de la transferencia.", await MandarJustificanteAsync(web.CreateClient(), "12345678Z", null), StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");

        var html = await MandarJustificanteAsync(web.CreateClient(), "12345678Z", "%PDF-1.7 justificante"u8.ToArray());
        Assert.Contains("Justificante recibido", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("12345678Z", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("%PDF-1.7 justificante", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_cuota_de_un_equipo_se_paga_con_tarjeta_o_por_transferencia_con_su_codigo()
    {
        var api = new ApiFalsa().Responde(Base + "/equipos/10", """
            {"id":10,"idTorneo":30153,"torneo":"CTO. EQUIPOS","nombre":"LOS DE PRUEBA","importe":60,"estado":"pendiente","cuenta":"ES00 0000","conTarjeta":true}
            """).Responde(HttpMethod.Post, Base + "/equipos/10/transferencia",
            """{"id":10,"idTorneo":30153,"torneo":"CTO. EQUIPOS","nombre":"LOS DE PRUEBA","importe":60,"emailEnviado":false}""", HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var html = await TextoAsync(await cliente.GetAsync(new Uri("/pago-equipos?equipo=10", UriKind.Relative)));
        Assert.Contains("Cuota de LOS DE PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 60 € con tarjeta", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Dni\"", html, StringComparison.Ordinal);

        using var form = new MultipartFormDataContent { { new StringContent("equipo"), "Tipo" }, { new StringContent("10"), "Id" }, { new StringContent("COD-10"), "Codigo" } };
        form.Add(new ByteArrayContent("%PDF-1.7 justificante"u8.ToArray()), "Justificante", "pago.pdf");
        html = await TextoAsync(await cliente.PostAsync(new Uri("/pago-equipos?handler=Transferencia", UriKind.Relative), form));

        Assert.Contains("Justificante recibido", html, StringComparison.Ordinal);
        Assert.Contains("La cuota del equipo queda como pagada", html, StringComparison.Ordinal);
        Assert.Contains("COD-10", Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_un_dni_que_no_es_el_del_responsable_lo_dice_y_deja_reintentarlo()
    {
        var api = new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente()).Responde(HttpMethod.Post, Base + "/preinscripciones/7/transferencia",
            """{"detail":"El DNI o NIE no es el del responsable que hizo la preinscripción."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);

        var html = await MandarJustificanteAsync(web.CreateClient(), "00000000T", "%PDF-1.7"u8.ToArray());

        Assert.Contains("no es el del responsable", html, StringComparison.Ordinal);
        Assert.Contains("Mandar el justificante", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("pagada", "Esta preinscripción ya está pagada. No hace falta pagar otra vez.")]
    [InlineData("en-verificacion", "Ya tenemos el justificante de la transferencia.")]
    public async Task Lo_ya_terminado_no_ofrece_pagar(string estado, string texto)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente(estado, tarjeta: false)));
        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative)));

        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.DoesNotContain("Mandar el justificante", html, StringComparison.Ordinal);
        Assert.DoesNotContain("con tarjeta</button>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_preinscripcion_que_no_existe_da_404_y_si_la_api_falla_queda_el_pago_con_tarjeta()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "/preinscripciones/8", "{}", HttpStatusCode.InternalServerError));
        var cliente = web.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative))).StatusCode);
        Assert.Contains("Pagar la preinscripción del club con tarjeta",
            await TextoAsync(await cliente.GetAsync(new Uri("/pago-equipos?preinscripcion=8", UriKind.Relative))), StringComparison.Ordinal);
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
        Assert.Contains("<input type=\"checkbox\" required> <span>Acepto los términos y condiciones del pago</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("queda sin finalizar", html, StringComparison.Ordinal);   // es un equipo, no una preinscripción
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
            {"tipo":"preinscripcion","id":7,"idTorneo":30153,"torneo":"CTO. EQUIPOS","concepto":"Preinscripción de CLUB UNO","importe":120,"pagado":false,"motivo":"No hay saldo suficiente en la tarjeta. (Código 0116.)"}
            """);
        using var web = new FabricaWeb(api);
        var html = await TextoAsync(await web.CreateClient().PostAsync(new Uri("/pago-equipos", UriKind.Relative), new FormUrlEncodedContent(
            new Dictionary<string, string> { ["Ds_SignatureVersion"] = "HMAC_SHA256_V1", ["Ds_MerchantParameters"] = "eyJ9", ["Ds_Signature"] = "abc" })));

        Assert.Contains("El pago no se ha completado", html, StringComparison.Ordinal);
        Assert.Contains("<b>Motivo:</b> No hay saldo suficiente en la tarjeta. (Código 0116.)", html, StringComparison.Ordinal);
        Assert.Contains("queda sin finalizar", html, StringComparison.Ordinal);
        Assert.Contains("Volver a intentarlo", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tipo\" value=\"preinscripcion\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_cancelado_lo_dice_y_no_ofrece_ninguna_forma_de_pago()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "/preinscripciones/7", Pendiente("cancelado", tarjeta: false)));

        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/pago-equipos?preinscripcion=7", UriKind.Relative)));

        Assert.Contains("Este torneo se ha cancelado: no admite pagos.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("con tarjeta</button>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Justificante\"", html, StringComparison.Ordinal);
    }
}
