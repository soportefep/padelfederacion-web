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
         "precio":60,"estado":"renovable","pagoConTarjeta":true,"cuenta":"ES00 1234"}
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

    private static ApiFalsa ApiAlta() => new ApiFalsa()
        .Responde("/api/v1/territorios/paises", """[{"id":71,"nombre":"España"},{"id":4,"nombre":"Alemania"}]""")
        .Responde("/api/v1/licencias/alta/formulario", """
            {"anio":2027,"disponible":true,"pagoConTarjeta":true,"cuenta":null,
             "tarifas":[{"texto":"SENIOR","anoInicial":1900,"anoFinal":2008,"precio":50},{"texto":"MENOR","anoInicial":2009,"anoFinal":2027,"precio":25}],
             "clubes":[{"idClub":"1626001","nombre":"CLUB LOGROÑO","localidad":"logroño"}]}
            """);

    [Fact]
    public async Task El_alta_de_La_Rioja_ensena_clubes_y_tarifas_y_acaba_en_el_pago()
    {
        var api = ApiAlta().Responde(HttpMethod.Post, "/api/v1/licencias/alta", Pedida.Replace("\"importe\":60", "\"importe\":50", StringComparison.Ordinal), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var (cliente, token) = await AbrirAsync(EnEnero(web), "/alta-licencia");
        var html = WebUtility.HtmlDecode(await cliente.GetStringAsync(new Uri("/alta-licencia", UriKind.Relative)));
        Assert.Contains("CLUB LOGROÑO · Logroño", html, StringComparison.Ordinal);
        Assert.Contains("Nacidos hasta 2008: 50 €", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Por transferencia", html, StringComparison.Ordinal);   // sin cuenta no se ofrece

        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("Luis"), "Nombre" },
            { new StringContent("1990-02-02"), "Nacimiento" },
            { new StringContent("P"), "FormaPago" },
        };
        html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/alta-licencia", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains("Tu número de licencia: 12345", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 50 € con tarjeta", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_precio_oficial_el_alta_no_se_puede_pedir()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/territorios/paises", "[]").Responde("/api/v1/licencias/alta/formulario",
            """{"anio":2027,"disponible":false,"pagoConTarjeta":true,"cuenta":null,"tarifas":[],"clubes":[],"precioPendiente":true}"""));
        var html = WebUtility.HtmlDecode(await EnEnero(web).CreateClient().GetStringAsync(new Uri("/alta-licencia", UriKind.Relative)));
        Assert.Contains("El precio oficial de la licencia de 2027 aún no está publicado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<form class=\"meq-form\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_alta_con_un_fallo_lo_dice_y_conserva_lo_escrito()
    {
        var api = ApiAlta().Responde(HttpMethod.Post, "/api/v1/licencias/alta", """{"status":400,"detail":"El DNI o NIE no es correcto."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var (cliente, token) = await AbrirAsync(EnEnero(web), "/alta-licencia");
        using var form = new MultipartFormDataContent
        {
            { new StringContent(token), "__RequestVerificationToken" },
            { new StringContent("Luis"), "Nombre" },
            { new StringContent("1626001"), "IdClub" },
        };
        var html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/alta-licencia", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains("El DNI o NIE no es correcto.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Nombre\" value=\"Luis\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"1626001\" selected=\"selected\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Antes_de_enero_el_alta_lleva_a_las_federaciones()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var r = await web.CreateClient(new() { AllowAutoRedirect = false }).GetAsync(new Uri("/alta-licencia", UriKind.Relative));
        Assert.Equal("/renovar-licencia", r.Headers.Location!.OriginalString);
        Assert.DoesNotContain("alta-licencia", await web.CreateClient().GetStringAsync(new Uri("/renovar-licencia", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Contains("href=\"alta-licencia\"", await EnEnero(web).CreateClient().GetStringAsync(new Uri("/renovar-licencia", UriKind.Relative)), StringComparison.Ordinal);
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

    private static ApiFalsa ApiClubes() => new ApiFalsa().Responde("/api/v1/licencias/clubes/formulario", """
        {"anio":2027,"disponible":true,"precio":100,
         "clubes":[{"idClub":"1626001","nombre":"CLUB LOGROÑO","localidad":"logroño","alDia":false},{"idClub":"1626002","nombre":"CLUB B","localidad":null,"alDia":true}]}
        """);

    private static string PedidoClub(bool nuevo) => """
        {"idClub":"1626001","anio":2027,"nombre":"CLUB LOGROÑO","importe":100,"nuevo":NUEVO,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJ9","firma":"abc"}}
        """.Replace("NUEVO", nuevo ? "true" : "false", StringComparison.Ordinal);

    [Theory]
    [InlineData("/licencia-club", "renovacion", "Renovación del club")]
    [InlineData("/licencia-club?tipo=alta", "alta", "Alta del club")]
    public async Task Un_club_de_La_Rioja_acaba_en_el_pago_de_100_euros(string ruta, string operacion, string titulo)
    {
        var alta = operacion == "alta";
        using var web = new FabricaWeb(ApiClubes().Responde(HttpMethod.Post, "/api/v1/licencias/clubes/" + operacion, PedidoClub(alta), HttpStatusCode.Created));
        var (cliente, token) = await AbrirAsync(EnEnero(web), ruta);
        var html = WebUtility.HtmlDecode(await cliente.GetStringAsync(new Uri(ruta, UriKind.Relative)));
        Assert.Contains(": 100 €</h2>", html, StringComparison.Ordinal);
        Assert.Equal(alta, html.Contains("name=\"Cif\"", StringComparison.Ordinal));
        Assert.Equal(!alta, html.Contains("<option value=\"1626002\" disabled=\"disabled\">CLUB B (ya renovado)</option>", StringComparison.Ordinal));

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token, ["Tipo"] = alta ? "alta" : "", ["IdClub"] = "1626001", ["Contacto"] = "Luis", ["AceptaCondiciones"] = "true",
        });
        html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/licencia-club", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains(titulo, html, StringComparison.Ordinal);
        Assert.Contains("Pagar 100 € con tarjeta", html, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_fallo_en_el_alta_del_club_lo_dice_y_conserva_lo_escrito()
    {
        using var web = new FabricaWeb(ApiClubes().Responde(HttpMethod.Post, "/api/v1/licencias/clubes/alta", """{"status":409,"detail":"Ya consta un club."}""", HttpStatusCode.Conflict));
        var (cliente, token) = await AbrirAsync(EnEnero(web), "/licencia-club?tipo=alta");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token, ["Tipo"] = "alta", ["Nombre"] = "Haro", ["CristalCubiertas"] = "3" });
        var html = WebUtility.HtmlDecode(await (await cliente.PostAsync(new Uri("/licencia-club", UriKind.Relative), form)).Content.ReadAsStringAsync());
        Assert.Contains("Ya consta un club.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Nombre\" value=\"Haro\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"CristalCubiertas\" value=\"3\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_clubes_solo_se_tramitan_desde_enero()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var r = await web.CreateClient(new() { AllowAutoRedirect = false }).GetAsync(new Uri("/licencia-club", UriKind.Relative));
        Assert.Equal("/renovar-licencia", r.Headers.Location!.OriginalString);
        Assert.DoesNotContain("licencia-club", await web.CreateClient().GetStringAsync(new Uri("/renovar-licencia", UriKind.Relative)), StringComparison.Ordinal);
        Assert.Contains("href=\"licencia-club\"", await EnEnero(web).CreateClient().GetStringAsync(new Uri("/renovar-licencia", UriKind.Relative)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "Club pagado")]
    [InlineData(false, "href=\"licencia-club\">Volver a intentarlo")]
    public async Task La_vuelta_del_pago_de_un_club(bool pagado, string esperado)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/licencias/pagos/confirmacion",
            """{"tipo":"club","licencia":1626001,"anio":2027,"concepto":"Renovación de club 2027 · CLUB LOGROÑO","importe":100,"pagado":PAGADO}""".Replace("PAGADO", pagado ? "true" : "false", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var html = WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync(
            new Uri("/licencia-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc", UriKind.Relative)));
        Assert.Contains(esperado, html, StringComparison.Ordinal);
        Assert.DoesNotContain("tramitará tu licencia", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
