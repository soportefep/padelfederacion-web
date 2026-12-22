using System.Net;
using System.Text.RegularExpressions;

namespace FEP.Web.Tests;

/// <summary>
/// Alineaciones de un equipo con su código (antes EquiposAlineaciones.asp): la web pide el código, enseña los partidos y el
/// formulario, y la API comprueba el plazo y las normas.
/// </summary>
public sealed partial class AlineacionesTests
{
    private const string Ruta = "/api/v1/competicion/inscripciones/equipos/741";
    private const string Pagina = "/alineaciones?equipo=741";

    private const string Resumen = """
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","fechaInicio":"2099-06-08","finInscripcion":"2099-05-20T12:00:00",
         "abierta":false,"nombre":"CLUB EJEMPLO","genero":"Masculino","capitan":"CAPITANA PRUEBA","jugadores":["ROSA PRUEBA"],"sePuedeEliminar":true}
        """;

    private static string Datos(string estado = "abierta") => $$"""
        {"id":741,"idTorneo":7401,"torneo":"Campeonato de prueba por equipos","nombre":"CLUB EJEMPLO","capitan":"CAPITANA PRUEBA","minutosAntes":30,
         "jugadores":[{"licencia":1,"nombre":"ROSA PRUEBA","categoria":"CAT40","puntos":120,"edad":null,"firmado":true},
                      {"licencia":2,"nombre":"LUIS PRUEBA","categoria":null,"puntos":80.5,"edad":null,"firmado":true},
                      {"licencia":3,"nombre":"PEPE SINFIRMA","categoria":null,"puntos":10,"edad":null,"firmado":false}],
         "eliminatorias":[
           {"clave":"M|ABS|Final|1|2|1","cuadro":"Masculino","ronda":"Semifinales","rival":"CLUB RIVAL","horario":"2099-06-08T12:00:00+02:00",
            "lugar":"Central","pista":"3","tope":"2099-06-08T11:30:00+02:00","estado":"{{estado}}","capitanRival":"CAPITAN RIVAL",
            "parejas":[{"partido":1,"licencia1":1,"licencia2":2,"requisito":"La pareja tiene que sumar 100 años o más","edadMinima":100},{"partido":2,"licencia1":null,"licencia2":null,"requisito":null}]},
           {"clave":"M|ABS|Final|1|1|1","cuadro":"Masculino","ronda":"Final","rival":null,"horario":null,"lugar":null,"pista":null,"tope":null,
            "estado":"abierta","parejas":[{"partido":1,"licencia1":null,"licencia2":null,"requisito":null}]}]}
        """;

    private static ApiFalsa Api(string? datos = null) =>
        new ApiFalsa().Responde(Ruta, Resumen).Responde(HttpMethod.Post, Ruta + "/alineaciones", datos ?? Datos());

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

    private static (string, string)[] Formulario() =>
    [
        ("Codigo", "741-M-1234"), ("Partido", "M|ABS|Final|1|2|1"), ("Jugador1", "1"), ("Jugador2", "2"), ("Jugador1", ""), ("Jugador2", "3"),
    ];

    [Fact]
    public async Task Sin_codigo_lo_pide_y_no_ensena_los_partidos()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        var html = await GetAsync(web.CreateClient(), Pagina);

        Assert.Contains("CLUB EJEMPLO", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("CLUB RIVAL", html, StringComparison.Ordinal);
        Assert.DoesNotContain("LicenciaCapitan", html, StringComparison.Ordinal);   // solo se entra con el código
        Assert.DoesNotContain(api.Peticiones, p => p.Metodo == "POST");
    }

    [Fact]
    public async Task Con_el_codigo_ensena_los_partidos_con_su_hora_tope()
    {
        using var web = new FabricaWeb(Api());
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"));

        Assert.Contains("Contra CLUB RIVAL", html, StringComparison.Ordinal);
        Assert.Contains("Hasta las <b>11:30</b> del lunes 8 de junio", html, StringComparison.Ordinal);
        Assert.Contains("ROSA PRUEBA y LUIS PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("Cambiar la alineación", html, StringComparison.Ordinal);
        Assert.Contains("Rival por decidir", html, StringComparison.Ordinal);
        Assert.Contains("Hasta 30 minutos antes del partido", html, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(html, "handler=elegir").Count);   // también el que aún no tiene rival ni hora
    }

    [Fact]
    public async Task Ensena_los_minutos_del_torneo()
    {
        using var web = new FabricaWeb(Api(Datos().Replace("\"minutosAntes\":30", "\"minutosAntes\":60", StringComparison.Ordinal)));
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"));

        Assert.Contains("cambiar hasta 60 minutos antes de la hora", html, StringComparison.Ordinal);
        Assert.Contains("Hasta 60 minutos antes del partido", html, StringComparison.Ordinal);
        Assert.DoesNotContain("30 minutos", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_formulario_sale_con_la_alineacion_puesta_y_sin_los_que_no_han_firmado()
    {
        using var web = new FabricaWeb(Api());
        var html = await PostAsync(web.CreateClient(), "elegir", ("Codigo", "741-M-1234"), ("Partido", "M|ABS|Final|1|2|1"));

        Assert.Equal(4, Regex.Matches(html, "<select name=\"Jugador[12]\"").Count);
        Assert.Single(Regex.Matches(html, "<option value=\"1\" data-valor=\"120\" selected=\"selected\">ROSA PRUEBA · CAT40 · 120 puntos</option>"));
        Assert.Equal(4, Regex.Matches(html, "<option value=\"3\" data-valor=\"10\" disabled=\"disabled\">").Count);
        Assert.Contains("sumar 100 años", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Desde_el_partido_del_cuadro_el_codigo_abre_sus_parejas_con_el_rival_y_su_capitan()
    {
        using var web = new FabricaWeb(Api());
        using var cliente = web.CreateClient();
        Assert.Contains("name=\"Partido\" value=\"M|ABS|FINAL|1|2|1\"",
            await GetAsync(cliente, Pagina + "&partido=M%7CABS%7CFINAL%7C1%7C2%7C1&cuadro=abs-m-1-final"), StringComparison.Ordinal);

        var html = await PostAsync(cliente, "acceder", ("Codigo", "741-M-1234"), ("Partido", "M|ABS|FINAL|1|2|1"), ("Cuadro", "abs-m-1-final"));
        Assert.Equal(4, Regex.Matches(html, "<select name=\"Jugador[12]\"").Count);
        Assert.Contains("Equipo rival: <b>CLUB RIVAL</b> · Capitán/a: <b>CAPITAN RIVAL</b>", html, StringComparison.Ordinal);
        Assert.Contains("Puntos de la pareja: <output>200,5</output>", html, StringComparison.Ordinal);
        Assert.Contains("<dd><b>11:30</b></dd>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=7401&amp;cuadro=abs-m-1-final#cuadros\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("cerrada", "M|ABS|FINAL|1|2|1", "El plazo terminó a las 11:30")]
    [InlineData("ronda-anterior", "M|ABS|FINAL|1|2|1", "cuando tu equipo haya jugado la ronda anterior")]
    [InlineData("abierta", "M|ABS|FINAL|1|9|9", "Ese partido ya no es de este equipo")]
    public async Task Desde_el_cuadro_explica_por_que_no_se_puede_poner(string estado, string partido, string texto)
    {
        using var web = new FabricaWeb(Api(Datos(estado)));
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"), ("Partido", partido));

        Assert.Contains(texto, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<select", html, StringComparison.Ordinal);
    }

    [Fact]
    public void El_equipo_del_cuadro_enlaza_a_su_partido_hasta_que_se_juega()
    {
        var equipo = new Competicion.ParejaPartido(["Club Uno"], null) { Id = 741 };
        var p = new Competicion.PartidoFila("abs-m", "Masculino", "Semifinales", 2, equipo, null, null, null, null, null, null, null, null, null)
        {
            DeEquipos = true,
            Alineacion = ("M|ABS|FINAL|1|2|1", "abs-m-1-final"),
        };
        Assert.Equal("alineaciones?equipo=741&partido=M%7CABS%7CFINAL%7C1%7C2%7C1&cuadro=abs-m-1-final", p.EnlaceAlineacion(equipo));
        Assert.Null((p with { Ganador = 1 }).EnlaceAlineacion(equipo));
        Assert.Null((p with { DeEquipos = false }).EnlaceAlineacion(equipo));
        Assert.Null(p.EnlaceAlineacion(equipo with { Id = null }));
    }

    [Fact]
    public async Task Sin_rival_ni_hora_tambien_se_abre_el_formulario()
    {
        using var web = new FabricaWeb(Api());
        var html = await PostAsync(web.CreateClient(), "acceder", ("Codigo", "741-M-1234"), ("Partido", "M|ABS|FINAL|1|1|1"));

        Assert.Equal(2, Regex.Matches(html, "<select name=\"Jugador[12]\"").Count);
        Assert.Contains("Rival por decidir", html, StringComparison.Ordinal);
        Assert.Contains("Hora por publicar", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Contra_un_bye_no_enlaza_y_esperando_rival_si()
    {
        var uno = new Competicion.ParejaPartido(["Club Uno"], null) { Id = 1 };
        foreach (var bye in new Competicion.ParejaPartido?[] { new([], null, "Exento"), null })   // marcado o sin marcar
        {
            Competicion.PartidoFila P(int avance, Competicion.ParejaPartido? rival) =>
                new("abs-m", "Masculino", "R", avance, uno, rival, null, null, null, null, null, null, null, null) { DeEquipos = true, Alineacion = ("X", "c") };
            var r = Competicion.DatosTorneo.PorRondas([new("Octavos", [P(4, bye)]), new("Cuartos", [P(3, null)])]);
            Assert.Null(r[0].Partidos[0].EnlaceAlineacion(uno));
            Assert.NotNull(r[1].Partidos[0].EnlaceAlineacion(uno));
        }
    }

    [Fact]
    public void En_el_descenso_a_tres_ningun_partido_espera_a_otro()
    {
        Competicion.ParejaPartido uno = new(["Club Uno"], null) { Id = 1 }, dos = new(["Club Dos"], null) { Id = 2 }, tres = new(["Club Tres"], null) { Id = 3 };
        static Competicion.RondaCuadro R(int avance, params (Competicion.ParejaPartido, Competicion.ParejaPartido)[] ps) => new("R",
            [.. ps.Select((x, i) => new Competicion.PartidoFila("abs-m", "Masculino", "R", avance, x.Item1, x.Item2, null, null, null, null, null, null, null, null) { Posicion = i + 1 })]) { Avance = avance };

        Assert.True(Competicion.DatosTorneo.EsTriangulo("Descenso", [R(3, (uno, dos)), R(2, (dos, tres)), R(1, (tres, uno))]));
        Assert.False(Competicion.DatosTorneo.EsTriangulo("Final", [R(3, (uno, dos)), R(2, (dos, tres)), R(1, (tres, uno))]));
        Assert.False(Competicion.DatosTorneo.EsTriangulo("Descenso", [R(2, (uno, dos), (tres, dos)), R(1, (tres, uno))]));   // a cuatro: cuadro normal
    }

    [Theory]
    [InlineData("Descenso", false)]
    [InlineData("DescensoC", false)]
    [InlineData("Final", true)]
    public void Quien_gana_un_descenso_no_va_al_cuadro_de_honor(string fase, bool alHonor)
    {
        static Api.ParejaCuadroDto E(int id) => new(id, ["CLUB " + id], null);
        static Api.PartidoDto P(int posicion, int a, int b) => new(null, posicion, E(a), E(b), 1, "3/2", null, null, null, null, null);
        var d = Competicion.DatosTorneo.Construir(null, [new("ABSOLUTO", "F", 1, fase, "T", null,
            [new(2, "Semifinales", [P(1, 1, 2), P(2, 3, 4)]), new(1, "Final", [P(1, 1, 3)])], E(1), E(3))]);

        Assert.Equal(alHonor ? 1 : 0, d.ConCampeon.Count);
        var c = Assert.Single(d.Cuadros!);
        Assert.Equal((!alHonor, "Club 1", true), (c.Descenso, c.Campeon!.Nombres, c.ConFinal));   // el cuadro sigue diciendo quién ganó
    }

    [Theory]
    [InlineData("3y4", "Cadete - MIXTO - 3y4", 3)]
    [InlineData("Final", "Cat55 - MASCULINO - 3er Y 4º PUESTO", 3)]
    [InlineData("Final", "ABSOLUTO - MASCULINO - 3º-4º PUESTO", 3)]
    [InlineData("Final", "ABSOLUTO - FEMENINO - Tercer y cuarto puesto", 3)]
    [InlineData("Final", "ABSOLUTO - MASCULINO - 5º AL 8º Puesto", 5)]
    [InlineData("Final", "ALEVIN - FEMENINO - Del 5º al 8º", 5)]
    [InlineData("Final", "ABSOLUTO - MASCULINO - 15º al 18ª Puesto", 15)]
    [InlineData("Final", "ABSOLUTO - MASCULINO - 2ª Categoría", null)]
    [InlineData("Final", "ABSOLUTO - MASCULINO - Cuadro Final", null)]
    public void Un_cuadro_por_puestos_da_el_puesto_y_no_un_campeon(string fase, string tituloApi, int? puesto)
    {
        static Api.ParejaCuadroDto E(int id) => new(id, ["CLUB " + id], null);
        var d = Competicion.DatosTorneo.Construir(null, [new("Cadete", "X", 2, fase, tituloApi, null,
            [new(1, "Final", [new(null, 1, E(1), E(2), 1, "3/2", null, null, null, null, null)])], E(1), E(2))]);

        var c = Assert.Single(d.ConCampeon);   // sigue en el cuadro de honor
        Assert.Equal(puesto, c.Puesto);
        if (puesto is { } p)
        {
            Assert.Equal(($"{p}.º puesto", $"{p}.º puesto"), (c.Premio, c.Rondas[^1].Nombre));
            Assert.EndsWith($" · {p}.º puesto", c.TituloHonor, StringComparison.Ordinal);
        }
        else
        {
            Assert.StartsWith("Campe", c.Premio, StringComparison.Ordinal);
            Assert.Equal((c.Titulo, "Final"), (c.TituloHonor, c.Rondas[^1].Nombre));
        }
        if (fase == "3y4")
        {
            Assert.Equal(("Cadete · Mixto · 2.ª categoría · 3.º y 4.º puesto", "Cadete · Mixto · 2.ª categoría · 3.º puesto"), (c.Titulo, c.TituloHonor));
        }
    }

    [Theory]
    [InlineData("Final", true, false)]
    [InlineData("Final", false, true)]
    [InlineData("GrupoA", true, false)]   // un grupo terminado no tiene campeón: tampoco se alinea
    [InlineData("GrupoA", false, true)]
    public void Solo_se_avisa_de_alinear_si_quedan_partidos(string fase, bool jugado, bool avisa)
    {
        static Api.ParejaCuadroDto E(int id) => new(id, ["CLUB " + id], null);
        var d = Competicion.DatosTorneo.Construir(null, [new("ABSOLUTO", "M", 1, fase, "ABSOLUTO - MASCULINO - " + fase, null,
            [new(1, "Final", [new(null, 1, E(1), E(2), jugado ? 1 : null, jugado ? "3/2" : null, null, null, null, null, null)])], null, null)]);

        Assert.Equal(avisa, d.PorAlinear);
    }

    [Theory]
    [InlineData("ABSOLUTO", "GrupoA", "Absoluto · Femenino · Grupo A", "1.ª categoría · Grupo A")]
    [InlineData("Cat35", "GrupoA", "+35 · Femenino · Grupo A", "1.ª categoría · Grupo A")]
    [InlineData("Cat45", "DescensoC", "+45 · Femenino · Consolación del descenso", "1.ª categoría · Consolación del descenso")]
    [InlineData("Cat45", "3y4", "+45 · Femenino · 1.ª categoría · 3.º y 4.º puesto", "1.ª categoría · 3.º y 4.º puesto")]
    public void Los_nombres_internos_de_la_gestion_se_escriben_claros(string categoria, string fase, string titulo, string tipo)
    {
        var d = Competicion.DatosTorneo.Construir(null, [new(categoria, "F", 1, fase, $"{categoria} - FEMENINO - {fase}", null, [], null, null)]);

        Assert.Equal((titulo, tipo), (d.Cuadros![0].Titulo, d.Cuadros[0].Tipo));
    }

    [Fact]
    public void El_descenso_a_tres_no_tiene_campeon()
    {
        static Api.ParejaCuadroDto E(int id) => new(id, ["CLUB " + id], null);
        static Api.RondaDto R(int avance, int a, int b) => new(avance, "Partido " + (4 - avance), [new(null, 1, E(a), E(b), 1, "3/2", null, null, null, null, null)]);
        Competicion.CuadroTorneo Cuadro(string fase) => Assert.Single(Competicion.DatosTorneo.Construir(null,
            [new("ABSOLUTO", "F", 1, fase, "T", null, [R(3, 1, 2), R(2, 2, 3), R(1, 3, 1)], E(3), E(1))]).Cuadros!);

        var c = Cuadro("Descenso");
        Assert.Equal((null, null, false), (c.Campeon, c.ResultadoFinal, c.ConFinal));
        Assert.Empty(c.Clasificados);
        // Como una liguilla: los tres partidos y su clasificación (aquí, una victoria cada uno y la misma diferencia).
        Assert.True(c.EsGrupo);
        Assert.Equal(["Partido 1", "Partido 2", "Partido 3"], c.Rondas.Select(r => r.Nombre));
        Assert.Equal([("Club 1", 2, 1), ("Club 2", 2, 1), ("Club 3", 2, 1)], c.Clasificacion.Select(f => (f.Pareja.Nombres, f.Jugados, f.Ganados)));
        Assert.Equal(("Club 3", true), (Cuadro("Final").Campeon!.Nombres, Cuadro("Final").ConFinal));
    }

    // 1ª absoluta masculina de 2025: un resultado sin ganador marcado y una casilla con un aviso en vez de equipo.
    [Fact]
    public void La_clasificacion_del_descenso_cuenta_el_marcador_y_no_los_avisos()
    {
        static Api.PartidoDto P(string a, string b, int? ganador, string? resultado) => new(null, 1, new(a.Length, [a], null), new(b.Length, [b], null), ganador, resultado, null, null, null, null, null);
        var c = Assert.Single(Competicion.DatosTorneo.Construir(null, [new("ABSOLUTO", "M", 1, "Descenso", "T", null,
            [new(3, "Partido 1", [P("EQUIPO 3 (SI ES NECESARIO)", "UNO", null, null)]), new(2, "Partido 2", [P("UNO", "CLUB DOS", null, "5/0")]),
            new(1, "Partido 3", [P("CLUB DOS", "CLUB TRES", 2, "0/5")])], null, null)]).Cuadros!);
        Assert.Equal([("Club Tres", 1), ("Uno", 1), ("Club Dos", 0)], c.Clasificacion.Select(f => (f.Pareja.Nombres, f.Ganados)));
    }

    private static Competicion.CuadroTorneo GrupoDeEquipos(params (string A, string B, int? Ganador, string? Resultado, string[] Partidos)[] eliminatorias)
    {
        static Api.PartidoEliminatoriaDto E(string sets, int i) =>
            new(i + 1, ["J1"], ["J2"], int.Parse(sets[..1], System.Globalization.CultureInfo.InvariantCulture) > int.Parse(sets[2..3], System.Globalization.CultureInfo.InvariantCulture) ? 1 : 2, sets, null);
        return Assert.Single(Competicion.DatosTorneo.Construir(null, [new("Cat40", "M", 1, "GrupoA", "Cat40 - MASCULINO - GrupoA", null,
            [.. eliminatorias.Select((e, i) => new Api.RondaDto(i + 1, $"Jornada {i + 1}", [new(null, 1, new(e.A[^1], [e.A], null), new(e.B[^1], [e.B], null), e.Ganador, e.Resultado,
                null, null, null, null, null, Enfrentamiento: [.. e.Partidos.Select(E)])]))], null, null)]).Cuadros!);
    }

    // 27761, +40 masculino, Grupo A: la web actual cuenta cada W.O. como 5-0.
    [Fact]
    public void Una_eliminatoria_ganada_por_WO_suma_sus_partidos()
    {
        var c = GrupoDeEquipos(("CLUB A", "CLUB B", 1, "W.O.", ["6/0-6/0", "6/0-6/0", "6/0-6/0"]), ("CLUB C", "CLUB A", 2, "1/2", ["6/1-6/1", "3/6-3/6", "3/6-3/6"]));

        Assert.Equal([("Club A", 2, 5, 1), ("Club C", 0, 1, 2), ("Club B", 0, 0, 3)], c.Clasificacion.Select(f => (f.Pareja.Nombres, f.Ganados, f.SetsAFavor, f.SetsEnContra)));
    }

    // 27761, +40 masculino, Grupo B: con una victoria cada uno, va delante quien ganó al otro aunque tenga peor diferencia.
    [Fact]
    public void En_un_empate_a_dos_va_delante_quien_gano_al_otro()
    {
        string[] gana = ["6/0-6/0", "6/0-6/0", "6/0-6/0"], justo = ["6/4-6/4", "6/4-6/4", "4/6-4/6"], pierde = ["0/6-0/6", "0/6-0/6", "0/6-0/6"];
        var c = GrupoDeEquipos(("CLUB A", "CLUB B", 1, "2/1", justo), ("CLUB B", "CLUB C", 1, "3/0", gana), ("CLUB C", "CLUB D", 1, "3/0", gana),
            ("CLUB A", "CLUB C", 2, "0/3", pierde), ("CLUB D", "CLUB A", 2, "0/3", pierde), ("CLUB D", "CLUB B", 1, "3/0", gana));

        // A y C ganan dos (C ganó a A); B y D, una (D ganó a B).
        Assert.Equal(["Club C", "Club A", "Club D", "Club B"], c.Clasificacion.Select(f => f.Pareja.Nombres));
    }

    // 28134, femenino, Grupo B: los tres con una victoria y los mismos partidos; deciden los sets y los juegos de dentro.
    [Fact]
    public void En_un_empate_a_tres_deciden_los_sets_y_los_juegos()
    {
        var c = GrupoDeEquipos(("CLUB A", "CLUB B", 1, "2/1", ["6/4-6/4", "6/4-6/4", "4/6-4/6"]), ("CLUB B", "CLUB C", 1, "2/1", ["6/4-4/6-6/4", "6/4-6/4", "4/6-4/6"]),
            ("CLUB C", "CLUB A", 1, "2/1", ["6/0-6/0", "6/4-6/4", "4/6-4/6"]));

        Assert.Equal(["Club C", "Club A", "Club B"], c.Clasificacion.Select(f => f.Pareja.Nombres));
    }

    [Fact]
    public void La_ronda_siguiente_no_enlaza_hasta_que_el_equipo_juega_la_anterior()
    {
        Competicion.ParejaPartido uno = new(["Club Uno"], null) { Id = 1 }, dos = new(["Club Dos"], null) { Id = 2 }, tres = new(["Club Tres"], null) { Id = 3 };
        static Competicion.PartidoFila P(int avance, Competicion.ParejaPartido a, Competicion.ParejaPartido b, int? ganador = null) =>
            new("abs-m", "Masculino", "R", avance, a, b, ganador, null, null, null, null, null, null, null) { DeEquipos = true, Alineacion = ("X", "c") };
        static Competicion.PartidoFila Semifinal(params Competicion.RondaCuadro[] rondas) => Competicion.DatosTorneo.PorRondas(rondas)[1].Partidos[0];
        var semis = new Competicion.RondaCuadro("Semifinales", [P(2, uno, tres)]);

        var antes = Semifinal(new("Cuartos", [P(3, uno, dos)]), semis);
        Assert.Null(antes.EnlaceAlineacion(uno));
        Assert.NotNull(antes.EnlaceAlineacion(tres));   // pasó exento: no tiene ronda anterior
        Assert.NotNull(Semifinal(new("Cuartos", [P(3, uno, dos, ganador: 1)]), semis).EnlaceAlineacion(uno));
    }

    [Fact]
    public async Task Fuera_de_plazo_no_se_abre_el_formulario()
    {
        using var web = new FabricaWeb(Api(Datos("cerrada")));
        var html = await PostAsync(web.CreateClient(), "elegir", ("Codigo", "741-M-1234"), ("Partido", "M|ABS|Final|1|2|1"));

        Assert.Contains("ya no se puede cambiar", html, StringComparison.Ordinal);
        Assert.Contains("El plazo terminó a las 11:30", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<select", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_errores_de_la_api_dejan_lo_elegido_en_el_formulario()
    {
        var api = Api().Responde(HttpMethod.Post, Ruta + "/alineaciones/guardar",
            """{"guardado":false,"valido":false,"errores":["Elige los dos jugadores/as de cada partido."],"avisos":[]}""");
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "comprobar", Formulario());

        var post = Assert.Single(api.Peticiones, p => p.Ruta.EndsWith("/guardar", StringComparison.Ordinal));
        Assert.Contains("\"soloComprobar\":true", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("\"parejas\":[{\"licencia1\":1,\"licencia2\":2},{\"licencia1\":null,\"licencia2\":3}]", post.Cuerpo, StringComparison.Ordinal);
        Assert.Contains("<li>Elige los dos jugadores/as de cada partido.</li>", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "<option value=\"2\" data-valor=\"80.5\" selected=\"selected\">"));
    }

    [Fact]
    public async Task Al_guardar_confirma_con_las_parejas_y_el_correo()
    {
        var api = Api().Responde(HttpMethod.Post, Ruta + "/alineaciones/guardar", """{"guardado":true,"valido":true,"errores":[],"avisos":["Revisa la edad."],"correoEnviado":true}""");
        using var web = new FabricaWeb(api);
        var html = await PostAsync(web.CreateClient(), "guardar", Formulario());

        Assert.Contains("Alineación guardada", html, StringComparison.Ordinal);
        Assert.Contains("Puedes cambiarla hasta las 11:30", html, StringComparison.Ordinal);
        Assert.Contains("Revisa la edad.", html, StringComparison.Ordinal);
        Assert.Contains("ROSA PRUEBA y LUIS PRUEBA", html, StringComparison.Ordinal);
        Assert.Contains("por email al equipo y a su capitán/a", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Rival por decidir", html, StringComparison.Ordinal);   // solo ese partido, no la lista
        Assert.Contains("Ver todos los partidos del equipo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<select", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Entrando_por_el_torneo_se_elige_el_equipo_si_hay_cuadros()
    {
        const string torneo = "/api/v1/competicion/torneos/28854";
        var api = new ApiFalsa().Responde(torneo + "/equipos", """
            {"idTorneo":28854,"grupos":[{"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
              {"id":741,"nombre":"CLUB EJEMPLO","club":"CLUB EJEMPLO","comunidad":null,"puntos":10,"jugadores":[]}]}]}
            """);
        using (var web = new FabricaWeb(api))
        {
            Assert.DoesNotContain("<option value=\"741\">", await GetAsync(web.CreateClient(), "/alineaciones?torneo=28854"), StringComparison.Ordinal);
        }

        api.Responde(torneo + "/cuadros", """[{"genero":"M","categoria":"ABSOLUTO","nombre":"Final","titulo":"Masculino","rondas":[]}]""");
        using (var web = new FabricaWeb(api))
        {
            var html = await GetAsync(web.CreateClient(), "/alineaciones?torneo=28854");
            Assert.Contains("<option value=\"741\">CLUB EJEMPLO</option>", html, StringComparison.Ordinal);
            Assert.Contains("name=\"Codigo\"", html, StringComparison.Ordinal);
        }
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
