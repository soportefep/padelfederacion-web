using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Web.Tests;

/// <summary>Renovación de la licencia de jugador y vuelta del pago (renovar-licencia, licencia-pago).</summary>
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

    /// <summary>En enero de 2027, cuando la FEP ya tramita las licencias de La Rioja.</summary>
    private sealed class Enero : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 1, 14, 10, 0, 0, TimeSpan.Zero);
    }

    private static WebApplicationFactory<Program> EnEnero(FabricaWeb web) =>
        web.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<TimeProvider>(new Enero())));

    private static async Task<(HttpClient Cliente, string Token)> AbrirAsync(WebApplicationFactory<Program> web, string ruta)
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
        var (cliente, token) = await AbrirAsync(EnEnero(web), "/renovar-licencia");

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
        var (cliente, token) = await AbrirAsync(EnEnero(web), "/renovar-licencia");

        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Licencia"] = "1", ["Clave"] = "mala" });
        var html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/renovar-licencia", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains("no son correctos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("FormaPago", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_direccion_de_la_licencia_de_silla_lleva_a_las_federaciones()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var r = await EnEnero(web).CreateClient(new() { AllowAutoRedirect = false }).GetAsync(new Uri("/licencia-silla", UriKind.Relative));
        Assert.Equal(HttpStatusCode.MovedPermanently, r.StatusCode);
        Assert.Equal("/renovar-licencia", r.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/renovar-licencia")]
    [InlineData("/licencia-silla")]
    public async Task Antes_de_enero_manda_a_la_federacion_autonomica_sin_formulario(string ruta)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = WebUtility.HtmlDecode(await (await web.CreateClient().GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync());

        Assert.Contains("Pídela en tu federación autonómica", html, StringComparison.Ordinal);
        Assert.Contains("a partir del 1 de enero de 2027", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.fap.es\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Dni\"", html, StringComparison.Ordinal);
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
