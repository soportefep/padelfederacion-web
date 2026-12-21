using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Modificar un equipo inscrito con su código (antes Camp_Equipos_Equipo_Modificar.asp + Camp_Equipos_Equipo_Intro.asp,
/// accion=modificar): la web pide el código, enseña el formulario con los datos de la API, y la API comprueba y guarda.
/// </summary>
public sealed partial class ModificarEquipoTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/equipos/741";
    private const string Pagina = "/modificar-equipo?equipo=741";

    private const string Resumen = """
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","fechaInicio":"2099-06-08","finInscripcion":"2099-05-20T12:00:00",
         "abierta":true,"nombre":"Club Ejemplo - Equipo 2","genero":"Masculino","capitan":"CAPITAN PRUEBA",
         "jugadores":["ROSA PRUEBA","LUIS PRUEBA"],"sePuedeEliminar":true}
        """;

    private const string Edicion = """
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","nombre":"Club Ejemplo - Equipo 2","genero":"Masculino",
         "finInscripcion":"2099-05-20T12:00:00","capitanEsTecnico":false,
         "capitan":{"tipoLicencia":"J","licencia":500001,"nombre":"CAPITAN PRUEBA"},"telefono":"600000000","email":"equipo@ejemplo.test",
         "observaciones":"Sin observaciones","tecnicos":[{"licencia":700001,"nombre":"TECNICO PRUEBA"}],
         "jugadores":[{"licencia":100001,"nombre":"ROSA PRUEBA","categoria":"CAT40","puntos":120},
                      {"licencia":100002,"nombre":"LUIS PRUEBA","categoria":"CAT45","puntos":80}],
         "minJugadores":3,"maxJugadores":6}
        """;

    private static string Resultado(bool guardado, bool valido = true, string? error = null) => $$"""
        {"guardado":{{(guardado ? "true" : "false")}},"valido":{{(valido ? "true" : "false")}},
         "capitan":{"licencia":500001,"nombre":"CAPITAN PRUEBA","error":null},
         "tecnicos":[{"licencia":700001,"nombre":"TECNICO PRUEBA","error":null}],
         "jugadores":[{"licencia":100001,"nombre":"ROSA PRUEBA","categoria":"CAT40","puntos":120,"error":null,"nuevo":false},
                      {"licencia":100009,"nombre":"PEPE NUEVO","categoria":"SEN","puntos":0,"error":{{(error is null ? "null" : $"\"{error}\"")}},"nuevo":true}],
         "errores":[],"avisos":["Para participar, el equipo tiene que tener al menos 3 jugadores/as (ahora 2)."],"correoEnviado":{{(guardado ? "true" : "false")}}}
        """;

    private static ApiFalsa Api(string? resultado = null)
    {
        var api = new ApiFalsa().Responde(Ruta, Resumen).Responde(HttpMethod.Post, Ruta + "/edicion", Edicion);
        return resultado is null ? api : api.Responde(HttpMethod.Post, Ruta + "/modificar", resultado);
    }

    private static async Task<string> GetAsync(HttpClient cliente, string ruta) =>
        await (await cliente.GetAsync(new Uri(ruta, UriKind.Relative))).Content.ReadAsStringAsync();

    private static async Task<string> PostAsync(HttpClient cliente, string handler, List<KeyValuePair<string, string>> campos)
    {
        var token = Token().Match(await GetAsync(cliente, Pagina));
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        campos.Add(new("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)));
        using var cuerpo = new FormUrlEncodedContent(campos);
        var r = await cliente.PostAsync(new Uri($"{Pagina}&handler={handler}", UriKind.Relative), cuerpo);
        return await r.Content.ReadAsStringAsync();
    }

    private static List<KeyValuePair<string, string>> Formulario(params string[] jugadores)
    {
        List<KeyValuePair<string, string>> campos =
        [
            new("Codigo", "741-M-1234"), new("TipoLicenciaCapitan", "J"), new("LicenciaCapitan", "500001"),
            new("Telefono", "600111222"), new("Email", "nuevo@ejemplo.test"), new("Observaciones", "Llegamos el viernes"),
            new("Tecnicos", "700001"), new("Tecnicos", ""),
        ];
        campos.AddRange(jugadores.Select(j => new KeyValuePair<string, string>("Jugadores", j)));
        return campos;
    }

    [Fact]
    public async Task Sin_codigo_solo_ensena_el_equipo_y_pide_el_codigo()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var html = await GetAsync(web.CreateClient(), Pagina);

        Assert.Contains("Club Ejemplo - Equipo 2", html, StringComparison.Ordinal);
        Assert.Contains("action=\"modificar-equipo?equipo=741&amp;handler=acceder\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"eliminar-equipo?equipo=741\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("equipo@ejemplo.test", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_codigo_ensena_el_formulario_relleno()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "acceder", [new("Codigo", " 741-M-1234 ")]);

        var post = Assert.Single(api.Peticiones, p => p.Metodo == "POST");
        Assert.Equal(Ruta + "/edicion", post.Ruta);
        Assert.Contains("\"codigo\":\" 741-M-1234 \"", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("name=\"Telefono\" value=\"600000000\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Email\" value=\"equipo@ejemplo.test\"", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"J\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Tecnicos\" value=\"700001\"", html, StringComparison.Ordinal);
        Assert.Contains("TECNICO PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Jugadores\" value=\"100001\"", html, StringComparison.Ordinal);
        Assert.Contains("<b class=\"meq-jug__nom\">ROSA PRUEBA</b>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"meq-chip\">CAT40</span></td>", html, StringComparison.Ordinal);
        Assert.Equal(6, Regex.Matches(html, "name=\"Jugadores\"").Count);   // el máximo del torneo
        Assert.Equal(5, Regex.Matches(html, "name=\"Tecnicos\"").Count);
        Assert.Contains("<dd><b>2</b> de 6", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Mínimo</dt><dd><b>3</b></dd>", html, StringComparison.Ordinal);
        Assert.Contains("formaction=\"modificar-equipo?equipo=741&amp;handler=guardar\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Comprobar_ensena_lo_que_no_vale_sin_guardar()
    {
        var api = Api(Resultado(guardado: false, valido: false, error: "Club Competición distinto"));
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "comprobar", Formulario("100001", "", "100009"));

        var post = Assert.Single(api.Peticiones, p => p.Ruta.EndsWith("/modificar", StringComparison.Ordinal));
        Assert.Contains("\"soloComprobar\":true", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"jugadores\":[100001,100009]", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"tecnicos\":[700001]", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"licenciaCapitan\":500001", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("no se han guardado los cambios", html, StringComparison.Ordinal);
        Assert.Contains("<b class=\"meq-jug__nom\">PEPE NUEVO</b>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"meq-mal\">Club Competición distinto</span>", html, StringComparison.Ordinal);
        Assert.Contains("meq-fila--mal", html, StringComparison.Ordinal);
        Assert.Contains("al menos 3 jugadores/as", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guardar_dice_que_se_ha_guardado_y_mandado_el_resguardo()
    {
        var api = Api(Resultado(guardado: true));
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "guardar", Formulario("100001", "100009"));

        var post = Assert.Single(api.Peticiones, p => p.Ruta.EndsWith("/modificar", StringComparison.Ordinal));
        Assert.Contains("\"soloComprobar\":false", post.Cuerpo, StringComparison.Ordinal);
        Assert.NotNull(post.Ip);
        Assert.Contains("Cambios guardados", html, StringComparison.Ordinal);
        Assert.Contains("Hemos mandado el resguardo a nuevo@ejemplo.test", html, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=7401\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_licencia_que_no_es_un_numero_no_llega_a_la_api()
    {
        var api = Api(Resultado(guardado: true));
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "guardar", Formulario("100001", "12a"));

        Assert.Contains("La licencia de jugador/a «12a» no es un número.", html, StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.EndsWith("/modificar", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Con_el_codigo_de_otro_equipo_lo_dice_y_lo_vuelve_a_pedir()
    {
        var api = new ApiFalsa().Responde(Ruta, Resumen).Responde(HttpMethod.Post, Ruta + "/edicion",
            """{"title":"Código incorrecto","status":403,"detail":"El código no es el de este equipo."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "acceder", [new("Codigo", "OTRO")]);

        Assert.Contains("El código no es el de este equipo.", html, StringComparison.Ordinal);
        Assert.Contains("handler=acceder", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"Telefono\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Comprobar_muchas_veces_seguidas_no_gasta_el_limite_de_intentos()
    {
        var api = Api(Resultado(guardado: false));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        for (var i = 0; i < 8; i++)
        {
            var html = await PostAsync(cliente, "comprobar", Formulario("100001", "100009"));
            Assert.DoesNotContain("muchos intentos", html, StringComparison.Ordinal);
        }
        Assert.Equal(8, api.Peticiones.Count(p => p.Ruta.EndsWith("/modificar", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task En_una_seleccion_salen_la_opcion_y_la_categoria_de_juego_guardadas_y_se_mandan()
    {
        // Como Camp_Equipos_Selecciones_Modificar.asp: cada jugador/a con la opción (ObsSelecciones) y la categoría que tiene guardadas.
        var edicion = Edicion
            .Replace("\"puntos\":120}", "\"puntos\":120,\"opcion\":\"Nacido_Comunidad\"}", StringComparison.Ordinal)
            .Replace("\"categoria\":\"CAT40\"", "\"categoria\":\"CAD\"", StringComparison.Ordinal)
            .Replace("\"maxJugadores\":6}", "\"maxJugadores\":6,\"seleccion\":{\"anios\":\"26-25-24\",\"conCategoriaJuego\":true}}", StringComparison.Ordinal);
        var api = new ApiFalsa().Responde(Ruta, Resumen).Responde(HttpMethod.Post, Ruta + "/edicion", edicion)
            .Responde(HttpMethod.Post, Ruta + "/modificar", Resultado(guardado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "acceder", [new("Codigo", "741-M-1234")]);

        Assert.Contains("<option value=\"Nacido_Comunidad\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"CAD\" selected=\"selected\">Cadete</option>", html, StringComparison.Ordinal);
        Assert.Contains("<b>Residente los últimos 12 meses</b>", html, StringComparison.Ordinal);

        var campos = Formulario("100001", "100002");
        campos.AddRange([new("Opciones", "Nacido_Comunidad"), new("Opciones", "Residente"), new("CategoriasJuego", "CAD"), new("CategoriasJuego", "JUN")]);
        await PostAsync(web.CreateClient(), "comprobar", campos);

        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta == Ruta + "/modificar").Cuerpo;
        Assert.Contains("\"opciones\":[\"Nacido_Comunidad\",\"Residente\"]", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"categoriasJuego\":[\"CAD\",\"JUN\"]", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_la_copa_salen_el_club_la_categoria_y_el_nombre_guardados_y_se_mandan()
    {
        // Como Camp_Equipos_Copa_Modificar.asp: se pueden cambiar el club, la categoría y el nombre.
        var edicion = Edicion.Replace("\"maxJugadores\":6}", "\"maxJugadores\":6,\"copa\":{\"clubes\":[{\"id\":\"0901001\",\"nombre\":\"Club Uno\"},{\"id\":\"0901002\",\"nombre\":\"Club Dos\"}],"
            + "\"categorias\":[\"Primera categoría\",\"Segunda categoría\",\"Tercera categoría\",\"Cuarta categoría\",\"Quinta categoría\",\"Sexta categoría\"],"
            + "\"club\":\"0901002\",\"categoria\":3,\"nombreEquipo\":\"EQUIPO COPA\"}}", StringComparison.Ordinal);
        var api = new ApiFalsa().Responde(Ruta, Resumen).Responde(HttpMethod.Post, Ruta + "/edicion", edicion)
            .Responde(HttpMethod.Post, Ruta + "/modificar", Resultado(guardado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "acceder", [new("Codigo", "741-M-1234")]);

        Assert.Contains("<option value=\"0901002\" selected=\"selected\">Club Dos</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"3\" selected=\"selected\">Tercera categoría</option>", html, StringComparison.Ordinal);
        Assert.Contains("value=\"EQUIPO COPA\"", html, StringComparison.Ordinal);

        var campos = Formulario("100001", "100002");
        campos.AddRange([new("ClubCopa", "0901001"), new("CategoriaCopa", "4"), new("NombreEquipoCopa", "OTRO")]);
        await PostAsync(web.CreateClient(), "comprobar", campos);

        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta == Ruta + "/modificar").Cuerpo;
        Assert.Contains("\"clubCopa\":\"0901001\",\"categoriaCopa\":4,\"nombreEquipo\":\"OTRO\"", cuerpo, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
