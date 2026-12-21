using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Crear un equipo con la clave del club (antes Camp_Equipos_Nuevo.asp + Camp_Equipos_Equipo.asp): la web pide la clave,
/// enseña el formulario y la API comprueba las licencias y crea el equipo.
/// </summary>
public sealed partial class CrearEquipoTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/equipos/nuevo/7401";
    private const string Pagina = "/crear-equipo?torneo=7401";

    private const string Formulario = """
        {"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","club":"CLUB EJEMPLO","finInscripcion":"2099-05-20T12:00:00","capitanEsTecnico":false,
         "generos":[{"genero":"M","nombre":"Masculino","minJugadores":3,"maxJugadores":6},{"genero":"F","nombre":"Femenino","minJugadores":3,"maxJugadores":8}]}
        """;

    private static string Resultado(bool creado, string? error = null, string cuota = "null") => $$$"""
        {"id":{{{(creado ? "900" : "null")}}},"nombre":{{{(creado ? "\"CLUB EJEMPLO - Equipo 2\"" : "null")}}},"codigo":{{{(creado ? "\"900-M-4321\"" : "null")}}},"cuota":{{{cuota}}},
         "comprobacion":{"guardado":{{{(creado ? "true" : "false")}}},"valido":{{{(error is null ? "true" : "false")}}},
           "capitan":{"licencia":500001,"nombre":"CAPITAN PRUEBA","error":null},"tecnicos":[],
           "jugadores":[{"licencia":100001,"nombre":"ROSA PRUEBA","categoria":"SEN","puntos":0,"error":{{{(error is null ? "null" : $"\"{error}\"")}}},"nuevo":true}],
           "errores":[],"avisos":[],"correoEnviado":{{{(creado ? "true" : "false")}}}}}
        """;

    private static ApiFalsa Api(string? resultado = null)
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", Formulario);
        return resultado is null ? api : api.Responde(HttpMethod.Post, Ruta, resultado);
    }

    private static async Task<string> PostAsync(HttpClient cliente, string handler, params (string Campo, string Valor)[] campos)
    {
        var token = Token().Match(await cliente.GetStringAsync(new Uri(Pagina, UriKind.Relative)));
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        using var cuerpo = new FormUrlEncodedContent(campos.Append(("__RequestVerificationToken", WebUtility.HtmlDecode(token.Groups[1].Value)))
            .Select(c => new KeyValuePair<string, string>(c.Item1, c.Item2)));
        return await (await cliente.PostAsync(new Uri($"{Pagina}&handler={handler}", UriKind.Relative), cuerpo)).Content.ReadAsStringAsync();
    }

    private static (string, string)[] Equipo(string genero = "M", string jugador = "100001") =>
    [
        ("Clave", "CLUB-1"), ("Genero", genero), ("TipoLicenciaCapitan", "J"), ("LicenciaCapitan", "500001"), ("Telefono", "600111222"),
        ("Email", "equipo@ejemplo.test"), ("Tecnicos", ""), ("Jugadores", jugador), ("Jugadores", ""),
    ];

    [Theory]
    [InlineData(Pagina)]
    [InlineData("/Camp_Equipos_Nuevo.asp?IdTorneo=7401")]   // la dirección de la web actual
    public async Task Primero_pide_la_clave_del_club(string ruta)
    {
        using var web = new FabricaWeb(Api());

        var html = await web.CreateClient().GetStringAsync(new Uri(ruta, UriKind.Relative));

        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"crear-equipo?torneo=7401&amp;handler=acceder\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"preinscribir-club?torneo=7401\"", html, StringComparison.Ordinal);
        Assert.Contains("Empieza por «CLUB-»", html, StringComparison.Ordinal);   // como avisa la web actual
        Assert.DoesNotContain("name=\"Jugadores\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_la_clave_sale_el_formulario_del_club_con_los_generos_y_sus_filas()
    {
        using var web = new FabricaWeb(Api());

        var html = await PostAsync(web.CreateClient(), "acceder", ("Clave", "CLUB-1"));

        Assert.Contains("Nuevo equipo de CLUB EJEMPLO", html, StringComparison.Ordinal);
        Assert.Contains("Femenino (de 3 a 8 jugadores/as)", html, StringComparison.Ordinal);
        Assert.Equal(8, Regex.Matches(html, "name=\"Jugadores\"").Count);   // sin elegir género, las del que más admite
        Assert.Equal(5, Regex.Matches(html, "name=\"Tecnicos\"").Count);
        Assert.Contains("formnovalidate formaction=\"crear-equipo?torneo=7401&amp;handler=comprobar\"", html, StringComparison.Ordinal);   // comprobar las licencias sin rellenar antes el contacto
    }

    [Fact]
    public async Task Dice_cuantos_equipos_preinscritos_quedan_y_no_deja_elegir_el_genero_completo()
    {
        var formulario = Formulario.Replace("\"maxJugadores\":6", "\"maxJugadores\":6,\"preinscritos\":4,\"creados\":1", StringComparison.Ordinal)
            .Replace("\"maxJugadores\":8", "\"maxJugadores\":8,\"preinscritos\":1,\"creados\":1", StringComparison.Ordinal);
        using var web = new FabricaWeb(new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", formulario));

        var html = await PostAsync(web.CreateClient(), "acceder", ("Clave", "CLUB-1"));

        Assert.Contains("Masculino, 1 de 4 creados", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.Matches("<option value=\"M\" selected", html);   // el único que queda
        Assert.Matches("<option value=\"F\"[^>]*disabled", html);
    }

    [Fact]
    public async Task Al_crearlo_ensena_el_codigo_y_el_pago_de_la_cuota()
    {
        var api = Api(Resultado(creado: true, cuota: "60"));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "guardar", Equipo());

        Assert.Contains("Equipo creado", html, StringComparison.Ordinal);
        Assert.Contains("<b>900-M-4321</b>", html, StringComparison.Ordinal);
        Assert.Contains("equipo@ejemplo.test", html, StringComparison.Ordinal);
        Assert.Contains("\">Pagar la cuota</a>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"pago-equipos?equipo=", html, StringComparison.Ordinal);
        Assert.Contains("60 €", html, StringComparison.Ordinal);
        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta == Ruta).Cuerpo;
        Assert.Contains("\"clave\":\"CLUB-1\"", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"genero\":\"M\"", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"jugadores\":[100001]", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"soloComprobar\":false", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Al_crearlo_ensena_el_capitan_los_tecnicos_y_los_jugadores_como_la_actual()
    {
        var resultado = Resultado(creado: true).Replace("\"tecnicos\":[]", "\"tecnicos\":[{\"licencia\":9001,\"nombre\":\"TECNICO PRUEBA\",\"error\":null}]", StringComparison.Ordinal)
            .Replace("\"puntos\":0", "\"puntos\":2493", StringComparison.Ordinal);
        using var web = new FabricaWeb(Api(resultado));

        var html = await PostAsync(web.CreateClient(), "guardar", Equipo());

        Assert.Contains("<h3 id=\"h-neq-datos\">Datos del equipo</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Capitán/a</dt><dd>CAPITAN PRUEBA</dd>", WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        Assert.Contains("<td>9001</td><td>TECNICO PRUEBA</td>", html, StringComparison.Ordinal);
        Assert.Contains("Jugadores/as (1)", html, StringComparison.Ordinal);
        Assert.Contains("<td>100001</td><td>ROSA PRUEBA</td><td>2493</td>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_crear_no_hay_resumen_del_equipo()
    {
        using var web = new FabricaWeb(Api(Resultado(creado: false)));

        var html = await PostAsync(web.CreateClient(), "comprobar", Equipo());

        Assert.DoesNotContain("Datos del equipo", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Una_licencia_que_no_vale_sale_marcada_y_no_se_pierde_lo_escrito()
    {
        using var web = new FabricaWeb(Api(Resultado(creado: false, error: "Licencia No Renovada")));

        var html = await PostAsync(web.CreateClient(), "guardar", Equipo());

        Assert.Contains("el equipo no se ha creado", html, StringComparison.Ordinal);
        Assert.Contains("Licencia No Renovada", html, StringComparison.Ordinal);
        Assert.Contains("value=\"100001\"", html, StringComparison.Ordinal);
        Assert.Matches("<option value=\"M\" selected", html);
    }

    [Theory]
    [InlineData("", "100001", "Elige el género del equipo.")]
    [InlineData("M", "12a", "no es un número")]
    public async Task Sin_genero_o_con_una_licencia_mal_escrita_no_se_llama_a_crear(string genero, string jugador, string aviso)
    {
        var api = Api(Resultado(creado: true));
        using var web = new FabricaWeb(api);

        Assert.Contains(aviso, await PostAsync(web.CreateClient(), "guardar", Equipo(genero, jugador)), StringComparison.Ordinal);
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta == Ruta);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "", "name=\"Clave\"", "web actual <span")]
    [InlineData(HttpStatusCode.Conflict, ",\"motivo\":\"copa\"", "Seguir en la web actual", "name=\"Clave\"")]
    [InlineData(HttpStatusCode.Conflict, ",\"motivo\":\"inscripcion-cerrada\"", "No se puede crear el equipo", "Seguir en la web actual")]
    public async Task Si_no_se_puede_dice_por_que(HttpStatusCode estado, string motivo, string sale, string noSale)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", $$"""{"detail":"Motivo de prueba."{{motivo}}}""", estado));

        var html = await PostAsync(web.CreateClient(), "acceder", ("Clave", "CLUB-1"));

        Assert.Contains("Motivo de prueba.", html, StringComparison.Ordinal);
        Assert.Contains(sale, html, StringComparison.Ordinal);
        Assert.DoesNotContain(noSale, html, StringComparison.Ordinal);
    }

    private const string FormularioSeleccion = """
        {"idTorneo":7401,"torneo":"Campeonato por selecciones de menores","club":"FEDERACIÓN DE PRUEBA","finInscripcion":"2099-05-20T12:00:00","capitanEsTecnico":true,
         "generos":[{"genero":"X","nombre":"Mixto","minJugadores":8,"maxJugadores":12}],"seleccion":{"anios":"26-25-24","conCategoriaJuego":true}}
        """;

    [Fact]
    public async Task En_una_seleccion_cada_jugador_lleva_su_opcion_y_se_avisa_de_los_documentos()
    {
        // Como Camp_Equipos_Selecciones.asp: opción de cada jugador/a (licencia, nacido o residente), qué hay que mandar con cada
        // una, el mínimo para participar y, en menores, la categoría en la que juega.
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", FormularioSeleccion).Responde(HttpMethod.Post, Ruta, Resultado(creado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "acceder", ("Clave", "FED-1"));

        Assert.Equal(12, Regex.Matches(html, "<select name=\"Opciones\">").Count);
        Assert.Equal(12, Regex.Matches(html, "<select name=\"CategoriasJuego\">").Count);
        Assert.Contains("<option value=\"Licencia_36_meses\" selected=\"selected\">Licencia años 26-25-24</option>", html, StringComparison.Ordinal);
        Assert.Contains("copia de su DNI por las dos caras", html, StringComparison.Ordinal);
        Assert.Contains("certificado de empadronamiento actualizado", html, StringComparison.Ordinal);
        Assert.Contains("El número mínimo de jugadores/as para poder participar es 8.", html, StringComparison.Ordinal);
        Assert.Contains("<input type=\"hidden\" name=\"TipoLicenciaCapitan\" value=\"T\">", html, StringComparison.Ordinal);

        await PostAsync(web.CreateClient(), "comprobar",
            ("Clave", "FED-1"), ("Genero", "X"), ("TipoLicenciaCapitan", "T"), ("LicenciaCapitan", "500001"), ("Tecnicos", ""),
            ("Jugadores", "100001"), ("Opciones", "Residente"), ("CategoriasJuego", "CAD"),
            ("Jugadores", ""), ("Opciones", "Licencia_36_meses"), ("CategoriasJuego", ""),
            ("Jugadores", "100002"), ("Opciones", "Licencia_36_meses"), ("CategoriasJuego", ""));

        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta == Ruta).Cuerpo;
        Assert.Contains("\"jugadores\":[100001,100002]", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"opciones\":[\"Residente\",\"Licencia_36_meses\"]", cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"categoriasJuego\":[\"CAD\",null]", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fuera_de_las_selecciones_no_hay_opcion_ni_se_manda()
    {
        var api = Api(Resultado(creado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "comprobar", Equipo());

        Assert.DoesNotContain("name=\"Opciones\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"CategoriasJuego\"", html, StringComparison.Ordinal);
        Assert.Contains("\"opciones\":null", Assert.Single(api.Peticiones, p => p.Ruta == Ruta).Cuerpo, StringComparison.Ordinal);
    }

    private const string FormularioCopa = """
        {"idTorneo":7401,"torneo":"Copa de España","club":"FEDERACIÓN DE PRUEBA","finInscripcion":"2099-05-20T12:00:00","capitanEsTecnico":false,
         "generos":[{"genero":"M","nombre":"Masculino","minJugadores":null,"maxJugadores":12}],
         "copa":{"clubes":[{"id":"0901001","nombre":"Club Uno"},{"id":"0901002","nombre":"Club Dos"}],"categorias":["Primera categoría","Segunda categoría","Tercera categoría","Cuarta categoría","Quinta categoría","Sexta categoría"]}}
        """;

    [Fact]
    public async Task En_la_copa_la_federacion_elige_club_categoria_y_nombre_y_se_mandan()
    {
        // Como Camp_Equipos_Copa_Nuevo.asp, pero en el mismo formulario que el resto: nada se guarda hasta el final.
        var api = new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", FormularioCopa).Responde(HttpMethod.Post, Ruta, Resultado(creado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "acceder", ("Clave", "FED-1"));

        Assert.Contains("Equipo de la Copa", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"0901002\">Club Dos</option>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"6\">Sexta categoría</option>", html, StringComparison.Ordinal);
        Assert.Contains("name=\"NombreEquipoCopa\"", html, StringComparison.Ordinal);

        await PostAsync(web.CreateClient(), "comprobar",
            ("Clave", "FED-1"), ("Genero", "M"), ("ClubCopa", "0901002"), ("CategoriaCopa", "2"), ("NombreEquipoCopa", "Mi equipo"),
            ("TipoLicenciaCapitan", "J"), ("LicenciaCapitan", "500001"), ("Jugadores", "100001"));

        var cuerpo = Assert.Single(api.Peticiones, p => p.Ruta == Ruta).Cuerpo;
        Assert.Contains("\"clubCopa\":\"0901002\",\"categoriaCopa\":2,\"nombreEquipo\":\"Mi equipo\"", cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fuera_de_la_copa_no_hay_club_ni_categoria_ni_se_mandan()
    {
        var api = Api(Resultado(creado: false));
        using var web = new FabricaWeb(api);

        var html = await PostAsync(web.CreateClient(), "comprobar", Equipo());

        Assert.DoesNotContain("name=\"ClubCopa\"", html, StringComparison.Ordinal);
        Assert.Contains("\"clubCopa\":null", Assert.Single(api.Peticiones, p => p.Ruta == Ruta).Cuerpo, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_silla_se_pide_la_licencia_de_silla_y_no_hay_categoria()
    {
        // Camp_Equipos_SillaNuevo.asp: como el formulario normal, pero con la licencia de silla y sin la columna de categoría.
        var silla = Formulario.Replace("\"maxJugadores\":8}]}", "\"maxJugadores\":8}],\"silla\":true}", StringComparison.Ordinal);
        using var web = new FabricaWeb(new ApiFalsa().Responde(HttpMethod.Post, Ruta + "/formulario", silla));
        var cliente = web.CreateClient();

        var html = await PostAsync(cliente, "acceder", ("Clave", "CLUB-1"));
        Assert.Contains(">Licencia de silla</th>", html, StringComparison.Ordinal);
        Assert.Contains("escribe la <b>licencia de silla</b>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Categoría</th>", html, StringComparison.Ordinal);

        using var normal = new FabricaWeb(Api());
        var otro = await PostAsync(normal.CreateClient(), "acceder", ("Clave", "CLUB-1"));
        Assert.Contains(">Categoría</th>", otro, StringComparison.Ordinal);
        Assert.DoesNotContain("Licencia de silla", otro, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
