using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Excel de posibles clasificados de la Copa (<c>/excel-copa</c>, antes Camp_Equipos_Copa_Excell.asp).</summary>
public sealed partial class ExcelCopaTests
{
    private const string Ruta = "/api/v1/competicion/equipos/copa/29904/excel";

    private const string Abierta = """{"idTorneo":29904,"torneo":"Copa de España","finInscripcion":"2099-09-30T23:45:00","abierta":true}""";

    private static readonly byte[] Xlsx = [0x50, 0x4B, 0x03, 0x04, 0x14, 0x00];

    private static async Task<string> TextoAsync(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private static async Task<string> MandarAsync(HttpClient cliente, string clave, byte[]? excel, string nombre = "posibles.xlsx")
    {
        var pagina = await TextoAsync(await cliente.GetAsync(new Uri("/excel-copa?torneo=29904", UriKind.Relative)));
        var token = WebUtility.HtmlDecode(Token().Match(pagina).Groups[1].Value);
        using var form = new MultipartFormDataContent { { new StringContent(token), "__RequestVerificationToken" }, { new StringContent(clave), "Clave" } };
        if (excel is not null)
        {
            form.Add(new ByteArrayContent(excel), "Excel", nombre);
        }

        return await TextoAsync(await cliente.PostAsync(new Uri("/excel-copa?torneo=29904", UriKind.Relative), form));
    }

    [Fact]
    public async Task Pide_la_clave_y_el_Excel_con_la_plantilla()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Ruta, Abierta));
        var html = await TextoAsync(await web.CreateClient().GetAsync(new Uri("/excel-copa?torneo=29904", UriKind.Relative)));

        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Excel\"", html, StringComparison.Ordinal);
        Assert.Contains("accept=\".xlsx,.xls", html, StringComparison.Ordinal);
        Assert.Contains("Plantilla_Equipos_Kopa.xls", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Excel enviado", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<select", html, StringComparison.Ordinal);   // la clave dice de qué federación es
    }

    [Fact]
    public async Task Enviado_solo_sale_cuando_la_API_confirma_que_lo_ha_mandado()
    {
        var api = new ApiFalsa().Responde(Ruta, Abierta).Responde(HttpMethod.Post, Ruta, """
            {"idTorneo":29904,"torneo":"Copa de España","federacion":"FEDERACIÓN MADRILEÑA","enviado":"2099-06-15T10:30:00","copiaFederacion":true}
            """, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);

        var html = await MandarAsync(web.CreateClient(), "FED-MADRID-400014", Xlsx);

        Assert.Contains("Excel enviado", html, StringComparison.Ordinal);
        Assert.Contains("FEDERACIÓN MADRILEÑA", html, StringComparison.Ordinal);
        Assert.Contains("Hemos mandado una copia al email de la federación", html, StringComparison.Ordinal);
        Assert.Contains("crear los equipos uno a uno", html, StringComparison.Ordinal);
        var cuerpo = Assert.Single(api.Peticiones, p => p.Metodo == "POST").Cuerpo;
        Assert.Contains("FED-MADRID-400014", cuerpo, StringComparison.Ordinal);
        Assert.Contains("posibles.xlsx", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_una_clave_que_no_vale_se_dice_y_se_puede_volver_a_probar()
    {
        var api = new ApiFalsa().Responde(Ruta, Abierta).Responde(HttpMethod.Post, Ruta, """
            {"status":400,"detail":"La clave no es la de ninguna federación preinscrita en esta Copa. Revisa la que te mandó la FEP.","motivo":"clave"}
            """, HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);

        var html = await MandarAsync(web.CreateClient(), "OTRA", Xlsx);

        Assert.Contains("La clave no es la de ninguna federación preinscrita en esta Copa", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Excel enviado", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Excel\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"OTRA\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_email_no_sale_no_dice_enviado()
    {
        var api = new ApiFalsa().Responde(Ruta, Abierta).Responde(HttpMethod.Post, Ruta, """
            {"status":503,"detail":"No se ha podido mandar el Excel. Inténtalo otra vez dentro de un rato o mándalo por email a la FEP."}
            """, HttpStatusCode.ServiceUnavailable);
        using var web = new FabricaWeb(api);

        var html = await MandarAsync(web.CreateClient(), "FED-MADRID-400014", Xlsx);

        Assert.Contains("No se ha podido mandar el Excel", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Excel enviado", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("posibles.pdf", "El archivo tiene que ser un Excel")]
    [InlineData(null, "Adjunta el Excel")]
    public async Task Sin_un_Excel_no_llama_a_la_API(string? nombre, string error)
    {
        var api = new ApiFalsa().Responde(Ruta, Abierta);
        using var web = new FabricaWeb(api);

        var html = await MandarAsync(web.CreateClient(), "FED-MADRID-400014", nombre is null ? null : Xlsx, nombre ?? "");

        Assert.Contains(error, html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_plazo_cerrado_o_fuera_de_la_Copa_no_hay_formulario()
    {
        var api = new ApiFalsa().Responde(Ruta, Abierta.Replace("\"abierta\":true", "\"abierta\":false", StringComparison.Ordinal))
            .Responde("/api/v1/competicion/equipos/copa/30153/excel", """{"status":404}""", HttpStatusCode.NotFound);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var cerrada = await TextoAsync(await cliente.GetAsync(new Uri("/excel-copa?torneo=29904", UriKind.Relative)));
        Assert.Contains("Plazo cerrado", cerrada, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Excel\"", cerrada, StringComparison.Ordinal);

        var r = await cliente.GetAsync(new Uri("/excel-copa?torneo=30153", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        Assert.Contains("Este torneo no es de la Copa", await TextoAsync(r), StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
