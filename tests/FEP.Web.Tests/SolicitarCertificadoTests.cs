using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Solicitud de certificados con pago en Redsys (antes Certificados.asp, Certificado_Intro.asp y Certificado_TPV/OK.asp).</summary>
public sealed partial class SolicitarCertificadoTests
{
    private const string Base = "/api/v1/licencias/certificados";

    private static string Formulario(bool disponible = true) => $$"""
        {"tipos":[{"clave":"Licencia","texto":"Estar en posesión de licencia federativa en vigor"},{"clave":"Resultados","texto":"Participación (resultados) en competiciones deportivas"},
                  {"clave":"Ranking","texto":"Posición en el ranking"},{"clave":"Otros","texto":"Otros"}],
         "solicitantes":[{"clave":"Federado","texto":"Jugador/a"},{"clave":"Club","texto":"Club"}],
         "anios":[2026,2025,2024,2023,2022],"importeFederado":5,"importeNoFederado":15,"disponible":{{(disponible ? "true" : "false")}}}
        """;

    private const string Creada = """
        {"id":77,"solicitante":"ANA PRUEBA UNO","importe":15,"federado":false,
         "pago":{"url":"https://sis-t.redsys.es:25443/sis/realizarPago","versionFirma":"HMAC_SHA256_V1","parametros":"eyJEU19NRVJDSEFOVF9PUkRFUiI6IjAwNDIifQ==","firma":"FIRMA+/="}}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<string> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos, string? accion = null)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(accion ?? ruta, UriKind.Relative), cuerpo);
        return await r.Content.ReadAsStringAsync();
    }

    private static Dictionary<string, string> Solicitud() => new()
    {
        ["TipoCertificado"] = "Licencia", ["TipoSolicitante"] = "Federado", ["Licencia"] = "1001",
        ["Movil"] = "600111222", ["Email"] = "ana@ejemplo.test", ["AceptaPrivacidad"] = "true",
    };

    [Theory]
    [InlineData("/solicitar-certificado")]
    [InlineData("/Certificados")]
    [InlineData("/Certificados.asp")]
    public async Task Pinta_el_formulario_con_tipos_anios_y_precios(string ruta)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(Base + "/formulario", Formulario()));
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Estar en posesión de licencia federativa en vigor", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Anios\" value=\"2022\"", html, StringComparison.Ordinal);
        Assert.Contains("<b>5 €</b> con licencia de este año", html, StringComparison.Ordinal);
        Assert.Contains("<b>15 €</b> sin ella", html, StringComparison.Ordinal);
        Assert.Contains("formaction=\"solicitar-certificado?handler=BuscarClub\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Tras_comprobar_lleva_al_pago_de_Redsys()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario())
            .Responde(HttpMethod.Post, Base, Creada, HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var campos = Solicitud();
        campos["TipoCertificado"] = "Resultados";
        campos["Anios"] = "2025";
        var html = await PostAsync(web.CreateClient(), "/solicitar-certificado", campos);

        Assert.Contains("Falta el pago", html, StringComparison.Ordinal);
        Assert.Contains("Para <b>ANA PRUEBA UNO</b>", html, StringComparison.Ordinal);
        Assert.Contains("action=\"https://sis-t.redsys.es:25443/sis/realizarPago\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Ds_Signature\" value=\"FIRMA&#x2B;/=\"", html, StringComparison.Ordinal);
        Assert.Contains("Pagar 15 € con tarjeta", html, StringComparison.Ordinal);

        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"tipoCertificado\":\"Resultados\",\"anios\":[2025]", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"tipoSolicitante\":\"Federado\",\"licencia\":1001,\"idClub\":null", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"email\":\"ana@ejemplo.test\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
    }

    [Fact]
    public async Task Si_la_API_dice_que_no_se_explica_y_se_mantienen_los_datos()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario())
            .Responde(HttpMethod.Post, Base, """{"detail":"La licencia es de un menor de edad: escribe el nombre y el DNI de su padre, madre o tutor/a."}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "/solicitar-certificado", Solicitud());

        Assert.Contains("La licencia es de un menor de edad", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Licencia\" value=\"1001\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"ana@ejemplo.test\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_club_se_busca_por_su_nombre_y_se_manda_su_codigo()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario())
            .Responde("/api/v1/clubes?limite=30&texto=centro%20prueba", """
                {"total":2,"pagina":1,"limite":30,"items":[{"idClub":"0280002","nombre":"PADEL CENTRO PRUEBA","localidad":"Alcobendas","provincia":"MADRID"},
                 {"idClub":"0280009","nombre":"CENTRO PRUEBA DOS","localidad":null,"provincia":null}]}
                """)
            .Responde(HttpMethod.Post, Base, Creada.Replace("ANA PRUEBA UNO", "PADEL CENTRO PRUEBA", StringComparison.Ordinal), HttpStatusCode.Created);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var campos = Solicitud();
        campos["TipoSolicitante"] = "Club";
        campos["TextoClub"] = "centro prueba";

        var lista = await PostAsync(cliente, "/solicitar-certificado", new(campos), "/solicitar-certificado?handler=BuscarClub");
        Assert.Contains("Elige el club (2 encontrados)", lista, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0280002\">PADEL CENTRO PRUEBA · Alcobendas</option>", lista, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");

        campos["IdClub"] = "0280002";
        var pago = await PostAsync(cliente, "/solicitar-certificado", campos);
        Assert.Contains("Para <b>PADEL CENTRO PRUEBA</b>", pago, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"licencia\":null,\"idClub\":\"0280002\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_club_elegido_o_sin_privacidad_no_llama_a_la_api()
    {
        var api = new ApiFalsa().Responde(Base + "/formulario", Formulario());
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var club = Solicitud();
        club["TipoSolicitante"] = "Club";
        var sinPrivacidad = Solicitud();
        sinPrivacidad.Remove("AceptaPrivacidad");

        Assert.Contains("Busca el club por su nombre", await PostAsync(cliente, "/solicitar-certificado", club), StringComparison.Ordinal);
        Assert.Contains("aceptar la política de privacidad", await PostAsync(cliente, "/solicitar-certificado", sinPrivacidad), StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Sin_pasarela_lleva_a_la_web_actual_y_sin_API_no_hay_formulario()
    {
        using var sinPago = new FabricaWeb(new ApiFalsa().Responde(Base + "/formulario", Formulario(disponible: false)));
        var (_, html) = await GetAsync(sinPago.CreateClient(), "/solicitar-certificado");
        Assert.Contains("https://www.padelfederacion.es/Certificados.asp", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Licencia\"", html, StringComparison.Ordinal);

        using var sinApi = new FabricaWeb(new ApiFalsa());
        var (estado, caida) = await GetAsync(sinApi.CreateClient(), "/solicitar-certificado");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, estado);
        Assert.Contains("Ahora mismo no se pueden pedir certificados", caida, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_vuelta_de_Redsys_confirma_el_pago_con_su_firma()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/pago/confirmacion", """
            {"id":77,"pagado":true,"tipoCertificado":"Estar en posesión de licencia federativa en vigor","solicitante":"ANA PRUEBA UNO","importe":5}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/certificado-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc-_");

        Assert.Contains("Certificado solicitado", html, StringComparison.Ordinal);
        Assert.Contains("Solicitud n.º 77", html, StringComparison.Ordinal);
        Assert.Contains("<b>ANA PRUEBA UNO</b> · Estar en posesión de licencia federativa en vigor · 5 €", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"parametros\":\"eyJ9\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"firma\":\"abc-_\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_pago_denegado_o_sin_firma_no_da_el_certificado()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Base + "/pago/confirmacion", """
            {"id":77,"pagado":false,"tipoCertificado":"Otros","solicitante":"ANA PRUEBA UNO","importe":5}
            """);
        using var web = new FabricaWeb(api);
        var (_, denegado) = await GetAsync(web.CreateClient(), "/certificado-pago?Ds_SignatureVersion=HMAC_SHA256_V1&Ds_MerchantParameters=eyJ9&Ds_Signature=abc");
        Assert.Contains("El pago no se ha completado", denegado, StringComparison.Ordinal);

        var (_, sinNada) = await GetAsync(web.CreateClient(), "/certificado-pago");
        Assert.Contains("No reconocemos este pago", sinNada, StringComparison.Ordinal);
        Assert.Single(api.Peticiones, p => p.Metodo == "POST");
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
