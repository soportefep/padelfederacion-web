using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>Firma de las autorizaciones y «Solicita tu clave»: páginas nuevas que sustituyen a las de la web actual.</summary>
public sealed partial class FirmarAutorizacionesTests
{
    private const string Equipo = "/api/v1/competicion/autorizaciones/equipos/2295043";
    private const string Pareja = "/api/v1/competicion/autorizaciones/parejas/555";

    private static string Inscripcion(string tipo = "equipos", string estado = "abierta", bool menores = false, bool firmado = false) => $$"""
        {"id":2295043,"tipo":"{{tipo}}","idTorneo":7201,"torneo":"Cto. Equipos (prueba)","equipo":{{(tipo == "equipos" ? "\"Equipo Prueba\"" : "null")}},
         "fechaInicio":"2026-12-18","menores":{{(menores ? "true" : "false")}},"estado":"{{estado}}",
         "jugadores":[{"nombre":"ROSA PRUEBA","firmado":{{(firmado ? "true" : "false")}}}{{(tipo == "parejas" ? ",{\"nombre\":\"TOMAS PRUEBA\",\"firmado\":true}" : "")}}]}
        """;

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    private static async Task<(HttpStatusCode Estado, string Html)> PostAsync(HttpClient cliente, string ruta, Dictionary<string, string> campos)
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value);
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/firmar-autorizaciones?id=2295043")]
    [InlineData("/Camp_Equipos_Firmar_Acceso.asp?Id=2295043")]   // la dirección de la web actual
    public async Task Un_jugador_de_un_equipo_ve_las_clausulas_y_firma_con_su_clave(string ruta)
    {
        var api = new ApiFalsa().Responde(Equipo, Inscripcion())
            .Responde(HttpMethod.Post, Equipo, Inscripcion(firmado: true));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (estado, html) = await GetAsync(cliente, ruta);
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Equipo Prueba", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Lopd\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Imagenes\" value=\"N\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"solicitar-clave\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Licencia\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Tutor\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);

        const string lista = "/api/v1/competicion/torneos/7201/inscritos", ficha = "/torneo?id=7201&handler=inscritos&n=2";
        int Pedidas() => api.Peticiones.Count(p => p.Ruta.StartsWith(lista, StringComparison.Ordinal));
        api.Responde(lista, """{"idTorneo":7201,"categorias":[]}""");
        await GetAsync(cliente, ficha);
        await GetAsync(cliente, ficha);
        Assert.Equal(1, Pedidas());   // guardada: no se vuelve a pedir

        var (firmado, ok) = await PostAsync(cliente, ruta, new() { ["Clave"] = "ClaveR1", ["Lopd"] = "true", ["Imagenes"] = "N" });
        Assert.Equal(HttpStatusCode.OK, firmado);
        Assert.Contains("Autorizaciones firmadas", ok, StringComparison.Ordinal);
        Assert.Contains("href=\"certificado?id=2295043\"", ok, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"clave\":\"ClaveR1\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"aceptaLopd\":true", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"aceptaImagenes\":false", post.Cuerpo, StringComparison.Ordinal);
        await GetAsync(cliente, ficha);
        Assert.Equal(2, Pedidas());   // al firmar se olvida, para que no siga saliendo «Firmar»
        Assert.NotNull(post.Ip);
    }

    [Theory]
    [InlineData("true", "Número de licencia de silla", "tu número de licencia de silla y su clave")]
    [InlineData("false", "Número de licencia", "tu número de licencia y su clave")]
    public async Task En_un_torneo_de_silla_dice_que_la_licencia_es_la_de_silla(string silla, string campo, string nota)
    {
        var api = new ApiFalsa().Responde(Pareja, Inscripcion("parejas").Replace("\"idTorneo\"", $"\"silla\":{silla},\"idTorneo\"", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?pareja=555");

        html = WebUtility.HtmlDecode(html);
        Assert.Contains($"<span>{campo}</span>", html, StringComparison.Ordinal);
        Assert.Contains(nota, html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_de_menores_pide_el_tutor()
    {
        var api = new ApiFalsa().Responde(Equipo, Inscripcion(menores: true));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?id=2295043");

        Assert.Contains("name=\"Tutor\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"DniTutor\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_una_pareja_de_menores_tambien_pide_el_tutor_y_lo_manda()
    {
        var api = new ApiFalsa().Responde(Pareja, Inscripcion("parejas", menores: true))
            .Responde(HttpMethod.Post, Pareja, Inscripcion("parejas", menores: true, firmado: true));
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/firmar-autorizaciones?pareja=555&torneo=31321", new()
        {
            ["Licencia"] = "990206", ["Clave"] = "ClaveM6", ["Lopd"] = "true", ["Imagenes"] = "S", ["Tutor"] = "Ana Tutora", ["DniTutor"] = "00000009X",
        });

        Assert.Contains("Autorizaciones firmadas", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"tutor\":\"Ana Tutora\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"dniTutor\":\"00000009X\"", post.Cuerpo, StringComparison.Ordinal);

        var (_, formulario) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?pareja=555&torneo=31321");
        Assert.Contains("name=\"Tutor\"", formulario, StringComparison.Ordinal);
        Assert.Contains("por el que firmas", formulario, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/firmar-autorizaciones?pareja=555&torneo=31321")]
    [InlineData("/Camp_Parejas_AccesoClausulas.asp?id=31321&idinscripcion=555")]   // la dirección de la web actual
    public async Task En_parejas_pide_la_licencia_de_quien_firma(string ruta)
    {
        var api = new ApiFalsa().Responde(Pareja, Inscripcion("parejas"));
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("name=\"Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("TOMAS PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("action=\"firmar-autorizaciones?pareja=555&amp;torneo=31321\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("inscripcion-abierta", "cuando se cierra la inscripción")]
    [InlineData("plazo-cerrado", "24 horas antes del inicio")]
    public async Task Fuera_de_plazo_no_hay_formulario(string estado, string aviso)
    {
        var api = new ApiFalsa().Responde(Equipo, Inscripcion(estado: estado));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?id=2295043");

        Assert.Contains(aviso, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Clave\"", html, StringComparison.Ordinal);
        // Con la inscripción abierta, como la actual, lleva a ver los equipos inscritos.
        Assert.Equal(estado == "inscripcion-abierta", html.Contains("href=\"torneo?id=7201#equipos-inscritos\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(true, "ya están firmadas: no hay que hacer nada más", "Quien no firmó a tiempo")]
    [InlineData(false, "Quien no firmó a tiempo no puede jugar. Si es tu caso, llama a la federación: <a href=\"tel:+34915103400\">", "ya están firmadas")]
    public async Task Con_el_plazo_terminado_distingue_a_quien_ya_firmo(bool firmado, string sale, string noSale)
    {
        var api = new ApiFalsa().Responde(Equipo, Inscripcion(estado: "plazo-cerrado", firmado: firmado));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?id=2295043");

        Assert.Contains(sale, html, StringComparison.Ordinal);
        Assert.DoesNotContain(noSale, html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Clave\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_equivocada_lo_dice_y_vuelve_a_pedirla()
    {
        var api = new ApiFalsa().Responde(Equipo, Inscripcion())
            .Responde(HttpMethod.Post, Equipo, """{"detail":"La clave no es la de la licencia de este jugador."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/firmar-autorizaciones?id=2295043",
            new() { ["Clave"] = "mala", ["Lopd"] = "true", ["Imagenes"] = "S" });

        Assert.Contains("La clave no es la de la licencia de este jugador.", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("value=\"S\" required checked", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_inscripcion_que_no_existe_da_404()
    {
        var api = new ApiFalsa().Responde(Equipo, "{}", HttpStatusCode.NotFound);
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), "/firmar-autorizaciones?id=2295043");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos la inscripción", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/solicitar-clave")]
    [InlineData("/Licencias_SolicitaClave.asp")]
    public async Task Solicitar_la_clave_manda_los_datos_y_ensena_el_email_oculto(string ruta)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/licencias/clave-personal", """{"email":"ro***@example.test"}""");
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();

        var (_, form) = await GetAsync(cliente, ruta);
        Assert.Contains("autocomplete=\"bday\"", form, StringComparison.Ordinal);
        Assert.Contains("<option value=\"T\"", form, StringComparison.Ordinal);

        var (estado, html) = await PostAsync(cliente, ruta,
            new() { ["Licencia"] = "990201", ["Tipo"] = "J", ["Dni"] = "00000001R", ["FechaNacimiento"] = "1985-01-01" });
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Te hemos mandado la clave a ro***@example.test", html, StringComparison.Ordinal);
        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Contains("\"fechaNacimiento\":\"1985-01-01\"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"tipo\":\"J\"", post.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_los_datos_no_coinciden_lo_dice()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, "/api/v1/licencias/clave-personal",
            """{"detail":"Los datos no coinciden con los de esa licencia."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var (_, html) = await PostAsync(web.CreateClient(), "/solicitar-clave",
            new() { ["Licencia"] = "990201", ["Tipo"] = "J", ["Dni"] = "00000002W", ["FechaNacimiento"] = "1985-01-01" });

        Assert.Contains("Los datos no coinciden con los de esa licencia.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Te hemos mandado", html, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
