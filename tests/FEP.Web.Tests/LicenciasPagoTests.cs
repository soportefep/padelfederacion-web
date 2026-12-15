using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Renovación de la licencia de jugador, licencia de silla y vuelta del pago (renovar-licencia, licencia-silla, licencia-pago).</summary>
public sealed partial class LicenciasPagoTests
{
    private const string Renovable = """
        {"licencia":12345,"nombre":"ANA PÉREZ RUIZ","anio":2026,"ultimoAnio":2025,"federacion":"FEDERACIÓN X","categoria":"SENIOR",
         "precio":60,"estado":"renovable","pagoConTarjeta":true,"cuenta":null}
        """;

    private const string Pedida = """
        {"tipo":"jugador","licencia":12345,"anio":2026,"nombre":"ANA PÉREZ RUIZ","concepto":"Licencia de jugador 2026","importe":60,
         "formaPago":"P","pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJ9","firma":"abc"}}
        """;

    private static async Task<(HttpClient Cliente, string Token)> AbrirAsync(FabricaWeb web, string ruta)
    {
        var cliente = web.CreateClient();
        var html = await (await cliente.GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync();
        return (cliente, WebUtility.HtmlDecode(Token().Match(html).Groups[1].Value));
    }

    [Fact]
    public async Task Con_licencia_y_clave_ensena_la_tarifa_y_con_tarjeta_el_boton_de_Redsys()
    {
        var api = new ApiFalsa()
            .Responde(HttpMethod.Post, "/api/v1/licencias/renovacion/consulta", Renovable)
            .Responde(HttpMethod.Post, "/api/v1/licencias/renovacion", Pedida, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var (cliente, token) = await AbrirAsync(web, "/renovar-licencia");

        using var paso1 = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Licencia"] = "12345", ["Clave"] = "buena" });
        var html = await (await cliente.PostAsync(new Uri("/renovar-licencia", UriKind.Relative), paso1)).Content.ReadAsStringAsync();
        Assert.Contains("ANA PÉREZ RUIZ", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.Contains("name=\"FormaPago\" value=\"P\"", html, StringComparison.Ordinal);

        using var paso2 = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("12345"), "Licencia" },
            { new StringContent("buena"), "Clave" },
            { new StringContent("P"), "FormaPago" },
        };
        html = await (await cliente.PostAsync(new Uri("/renovar-licencia?handler=Renovar", UriKind.Relative), paso2)).Content.ReadAsStringAsync();
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 60 € con tarjeta", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_mal_lo_dice_sin_ensenar_nada()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/licencias/renovacion/consulta",
            """{"status":401,"detail":"El número de licencia o la clave personal no son correctos."}""", HttpStatusCode.Unauthorized);
        using var web = new FabricaWeb(api);
        var (cliente, token) = await AbrirAsync(web, "/renovar-licencia");

        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Licencia"] = "1", ["Clave"] = "mala" });
        var html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/renovar-licencia", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains("no son correctos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("FormaPago", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_formulario_de_silla_trae_las_tarifas_y_las_provincias()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/licencias/silla/formulario", """{"anio":2026,"disponible":true,"tarifas":[{"texto":"SILLA","anoInicial":1900,"anoFinal":2100,"precio":30}]}""")
            .Responde("/api/v1/territorios/paises", """[{"id":71,"nombre":"España"},{"id":4,"nombre":"Alemania"}]""")
            .Responde("/api/v1/territorios/comunidades", """[{"id":13,"nombre":"Madrid"}]""")
            .Responde("/api/v1/territorios/provincias", """[{"id":28,"nombre":"Madrid","idComunidad":13}]""");
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await (await web.CreateClient().GetAsync(new Uri("/licencia-silla", UriKind.Relative))).Content.ReadAsStringAsync());

        Assert.Contains("SILLA: 30 €", html, StringComparison.Ordinal);
        Assert.Contains("data-comunidad=\"13\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"71\" selected=\"selected\">España</option>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_vuelta_del_pago_confirma_con_la_API()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/licencias/pagos/confirmacion",
            """{"tipo":"silla","licencia":1200,"anio":2026,"concepto":"Licencia de pádel en silla 2026 · SR1200","importe":30,"pagado":true}""");
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await (await web.CreateClient().GetAsync(
            new Uri("/licencia-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc", UriKind.Relative))).Content.ReadAsStringAsync());

        Assert.Contains("Licencia pagada", html, StringComparison.Ordinal);
        Assert.Contains("SR1200", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
