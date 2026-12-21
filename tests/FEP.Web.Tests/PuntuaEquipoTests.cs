using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Quién puntúa en un equipo (antes Camp_Equipos_Puntua.asp): con el código del equipo se marcan los que puntúan hasta la
/// fecha límite; el listado de inscritos avisa del plazo y lleva a cada equipo su enlace. Las cuentas las comprueba la API.
/// </summary>
public sealed partial class PuntuaEquipoTests
{
    private const string Ruta = "/api/v1/competicion/equipos/puntua/741";
    private const string Pagina = "/puntua-equipo?equipo=741";

    private const string Resumen = """
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","fechaInicio":"2099-06-08","finInscripcion":"2099-05-20T12:00:00",
         "abierta":false,"nombre":"CLUB EJEMPLO","genero":"Masculino","capitan":"CAPITANA PRUEBA","jugadores":["ROSA PRUEBA"],"sePuedeEliminar":false}
        """;

    private static string Datos(bool abierto = true, bool luisPuntua = false) => $$"""
        {"idEquipo":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","equipo":"CLUB EJEMPLO",
         "fechaLimite":"2099-06-01T14:00:00+02:00","abierto":{{(abierto ? "true" : "false")}},"modificable":true,"requeridos":2,
         "jugadores":[{"licencia":1,"nombre":"ROSA FIJA","puntos":120,"puntua":true,"variable":false},
                      {"licencia":2,"nombre":"LUIS PRUEBA","puntos":80.5,"puntua":{{(luisPuntua ? "true" : "false")}},"variable":true},
                      {"licencia":3,"nombre":"PEPE PRUEBA","puntos":10,"puntua":true,"variable":true}]}
        """;

    private static ApiFalsa Api(string? datos = null) =>
        new ApiFalsa().Responde("/api/v1/competicion/inscripciones/equipos/741", Resumen).Responde(HttpMethod.Post, Ruta, datos ?? Datos());

    private static async Task<string> GetAsync(HttpClient cliente, string ruta) =>
        await (await cliente.GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync();

    private static async Task<string> PostAsync(HttpClient cliente, string handler, params (string, string)[] campos)
    {
        var token = Token().Match(await GetAsync(cliente, Pagina));
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        using var cuerpo = new FormUrlEncodedContent(campos.Append(("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)))
            .Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)));
        return await (await cliente.PostAsync(new Uri($"{Pagina}&handler={handler}", UriKind.Relative), cuerpo)).Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Sin_codigo_lo_pide_y_no_ensena_los_jugadores()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var html = await GetAsync(web.CreateClient(), Pagina);

        Assert.Contains("CLUB EJEMPLO", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("LUIS PRUEBA", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_codigo_ensena_quien_puntua_con_los_fijos_sin_poder_cambiarse()
    {
        using var web = new FabricaWeb(Api());
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"));

        Assert.Contains("lunes 1 de junio a las 14:00", html, StringComparison.Ordinal);
        Assert.Contains("Marca 2 jugadores/as en total. Uno ya puntúa", html, StringComparison.Ordinal);
        Assert.Matches("<input type=\"checkbox\" name=\"Licencias\" value=\"1\" checked=\"checked\" disabled=\"disabled\">", html);
        Assert.Matches("<input type=\"checkbox\" name=\"Licencias\" value=\"2\">", html);
        Assert.Matches("<input type=\"checkbox\" name=\"Licencias\" value=\"3\" checked=\"checked\">", html);
        Assert.Contains("Guardar quién puntúa", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_el_plazo_cerrado_se_ve_pero_no_se_puede_guardar()
    {
        using var web = new FabricaWeb(Api(Datos(abierto: false)));
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"));

        Assert.Contains("Terminó el lunes 1 de junio a las 14:00", html, StringComparison.Ordinal);
        Assert.Equal(3, Regex.Matches(html, "disabled=\"disabled\"").Count);
        Assert.DoesNotContain("Guardar quién puntúa", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guarda_y_manda_el_codigo_y_los_marcados()
    {
        var api = Api().Responde(HttpMethod.Post, Ruta + "/guardar", Datos(luisPuntua: true));
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "guardar", ("Codigo", "741-M-1234"), ("Licencias", "2"));

        Assert.Contains("Guardado. Ahora puntúan los 3 jugadores/as marcados.", html, StringComparison.Ordinal);
        var envio = Assert.Single(api.Peticiones, p => p.Ruta == Ruta + "/guardar");
        Assert.Contains("\"codigo\":\"741-M-1234\"", envio.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"licencias\":[2]", envio.Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_no_salen_las_cuentas_dice_por_que_y_conserva_lo_marcado()
    {
        var api = Api().Responde(HttpMethod.Post, Ruta + "/guardar",
            """{"title":"Datos incorrectos","status":400,"detail":"Tienen que puntuar 2 jugadores/as en el equipo y has dejado 3."}""",
            HttpStatusCode.BadRequest);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "guardar", ("Codigo", "741-M-1234"), ("Licencias", "2"), ("Licencias", "3"));

        Assert.Contains("Tienen que puntuar 2 jugadores/as en el equipo y has dejado 3.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Guardado.", html, StringComparison.Ordinal);
        Assert.Matches("<input type=\"checkbox\" name=\"Licencias\" value=\"2\" checked=\"checked\">", html);
    }

    [Fact]
    public async Task El_listado_de_inscritos_avisa_del_plazo_y_lleva_el_enlace_de_cada_equipo_solo_si_esta_abierto()
    {
        static ApiFalsa ApiListado(string plazo) => ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos/28856", """
                {"id":28856,"federacion":0,"nombre":"Torneo de prueba por equipos","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-07-31T23:45:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28856/equipos", """
                {"idTorneo":28856,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","maxJugadores":null,"equipos":[
                    {"id":1,"nombre":"CLUB DE PRUEBA","club":"Club","comunidad":"MADRID","puntos":10,
                     "jugadores":[{"nombre":"ANA PRUEBA","federacion":"MAD","ranking":null,"puntos":10}]}]}]}
                """)
            .Responde("/api/v1/competicion/equipos/puntua/torneo/28856", plazo);

        using var abierta = new FabricaWeb(ApiListado("""{"idTorneo":28856,"fechaLimite":"2099-06-01T14:00:00+02:00","abierto":true}"""));
        var conPlazo = await GetAsync(abierta.CreateClient(), "/torneo?id=28856&handler=inscritos&n=2");
        using var cerrada = new FabricaWeb(ApiListado("""{"idTorneo":28856,"fechaLimite":"2026-06-01T14:00:00+02:00","abierto":false}"""));
        var sinPlazo = await GetAsync(cerrada.CreateClient(), "/torneo?id=28856&handler=inscritos&n=2");

        Assert.Contains("termina el <b>lunes 1 de junio de 2099 a las 14:00</b>", conPlazo, StringComparison.Ordinal);
        Assert.Contains("href=\"puntua-equipo?equipo=1\"", conPlazo, StringComparison.Ordinal);
        Assert.DoesNotContain("cdr-puntua", sinPlazo, StringComparison.Ordinal);
        Assert.Contains("CLUB DE PRUEBA", sinPlazo, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
