using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// «Portal de atención al federado/a» (antes Portal-del-Federado): el formulario manda la consulta a FEP.Api desde el
/// servidor, con la IP del visitante, y enseña si se ha enviado o el error que da la API.
/// </summary>
public sealed partial class PortalFederadoTests
{
    private const string RutaApi = "/api/v1/federacion/portal-federado/consultas";

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        using var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<(HttpStatusCode Estado, string Html)> EnviarAsync(HttpClient cliente, Dictionary<string, string>? cambios = null)
    {
        var (_, html) = await GetAsync(cliente, "/portal-federado");
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        var campos = new Dictionary<string, string>
        {
            ["Nombre"] = "Rosa Prueba", ["Email"] = "rosa.prueba@example.test", ["Telefono"] = "600 000 000",
            ["Asunto"] = "Licencia de mi hija", ["Consulta"] = "¿Cómo cambio de club?", ["AceptaPrivacidad"] = "true",
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
        };
        foreach (var (clave, valor) in cambios ?? [])
        {
            campos[clave] = valor;
        }

        using var cuerpo = new FormUrlEncodedContent(campos.Where(c => c.Value is not null));
        using var r = await cliente.PostAsync(new Uri("/portal-federado", UriKind.Relative), cuerpo);
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/portal-federado")]
    [InlineData("/Portal-del-Federado")]   // la dirección de la web actual
    [InlineData("/Portal_Federado.asp")]
    public async Task La_pagina_tiene_el_formulario_y_no_llama_a_la_api(string ruta)
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Portal de atención", html, StringComparison.Ordinal);
        foreach (var campo in new[] { "Nombre", "Email", "Telefono", "Asunto", "Consulta", "AceptaPrivacidad" })
        {
            Assert.Contains($"name=\"{campo}\"", html, StringComparison.Ordinal);
        }
        Assert.Contains("href=\"politica-privacidad\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta == RutaApi);
    }

    [Fact]
    public async Task El_menu_y_la_portada_enlazan_la_pagina_nueva()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var (_, html) = await GetAsync(web.CreateClient(), "/");

        Assert.Contains("href=\"portal-federado\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Portal-del-Federado", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mi_Portal_esta_activo_y_la_licencia_se_consulta_aparte()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var (_, html) = await GetAsync(web.CreateClient(), "/");

        // Mi Portal (iñigo-v) ya está activo; «Consultar tu licencia» sigue siendo una página aparte.
        Assert.Contains("href=\"mi-portal\">Mi Portal", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-soon=\"Mi Portal\"", html, StringComparison.Ordinal);
        Assert.Contains("\"consultar-licencia\">Consultar tu licencia", html, StringComparison.Ordinal);
        Assert.DoesNotContain("\"consultar-licencia\">Mi Portal", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Envia_la_consulta_a_la_api_con_la_ip_del_visitante_y_dice_que_ha_llegado()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi, "", HttpStatusCode.Accepted);
        using var web = new FabricaWeb(api);
        var (estado, html) = await EnviarAsync(web.CreateClient());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Tu consulta se ha enviado correctamente", html, StringComparison.Ordinal);
        var peticion = Assert.Single(api.Peticiones, p => p.Ruta == RutaApi);
        Assert.Equal("POST", peticion.Metodo);
        Assert.False(string.IsNullOrEmpty(peticion.Ip));
        var json = JsonDocument.Parse(peticion.Cuerpo!).RootElement;
        Assert.Equal("Rosa Prueba", json.GetProperty("nombre").GetString());
        Assert.Equal("rosa.prueba@example.test", json.GetProperty("email").GetString());
        Assert.Equal("600 000 000", json.GetProperty("telefono").GetString());
        Assert.Equal("Licencia de mi hija", json.GetProperty("asunto").GetString());
        Assert.Equal("¿Cómo cambio de club?", json.GetProperty("consulta").GetString());
        Assert.True(json.GetProperty("aceptaPrivacidad").GetBoolean());
    }

    [Theory]
    [InlineData("Propuesta", "Propuesta: Licencia de mi hija")]
    [InlineData("Otra cosa", "Licencia de mi hija")]   // solo valen los tipos del formulario
    public async Task El_tipo_de_mensaje_va_delante_del_asunto(string tipo, string asunto)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi, "", HttpStatusCode.Accepted);
        using var web = new FabricaWeb(api);
        await EnviarAsync(web.CreateClient(), new() { ["Tipo"] = tipo });

        var peticion = Assert.Single(api.Peticiones, p => p.Ruta == RutaApi);
        Assert.Equal(asunto, JsonDocument.Parse(peticion.Cuerpo!).RootElement.GetProperty("asunto").GetString());
    }

    [Fact]
    public async Task Si_la_api_rechaza_un_dato_lo_dice_marca_el_campo_y_conserva_lo_escrito()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"status":400,"errors":{"email":["Escribe un email válido para poder responderte."]}}""", HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var (_, html) = await EnviarAsync(web.CreateClient(), new() { ["Email"] = "rosa@prueba" });

        Assert.Contains("Escribe un email válido para poder responderte.", html, StringComparison.Ordinal);
        Assert.Matches("name=\"Email\" value=\"rosa@prueba\"[^>]*aria-invalid=\"true\"", html);
        Assert.Contains("¿Cómo cambio de club?</textarea>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("se ha enviado correctamente", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_aceptar_la_privacidad_no_llama_a_la_api()
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        var (_, html) = await EnviarAsync(web.CreateClient(), new() { ["AceptaPrivacidad"] = "false" });

        Assert.Contains("tienes que aceptar la política de privacidad", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta == RutaApi);
    }

    [Fact]
    public async Task Si_un_robot_rellena_el_campo_trampa_no_se_envia()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi, "", HttpStatusCode.Accepted);
        using var web = new FabricaWeb(api);
        var (_, html) = await EnviarAsync(web.CreateClient(), new() { ["Web"] = "https://spam.example.test" });

        Assert.Contains("se ha enviado correctamente", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta == RutaApi);
    }

    [Fact]
    public async Task Si_la_api_no_responde_avisa_sin_romper_la_pagina()
    {
        var api = new ApiFalsa { Caida = true };
        using var web = new FabricaWeb(api);
        var (estado, html) = await EnviarAsync(web.CreateClient());

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Ahora mismo no podemos enviar tu consulta", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_api_no_puede_mandar_el_correo_da_su_mensaje()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"status":503,"detail":"No hemos podido enviar tu consulta. Vuelve a probar más tarde."}""", HttpStatusCode.ServiceUnavailable);
        using var web = new FabricaWeb(api);
        var (_, html) = await EnviarAsync(web.CreateClient());

        Assert.Contains("No hemos podido enviar tu consulta. Vuelve a probar más tarde.", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
