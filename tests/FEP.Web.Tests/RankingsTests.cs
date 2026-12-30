using System.Net;

namespace FEP.Web.Tests;

/// <summary>Páginas de rankings (Ranking_Absoluto, _Menores, _Veteranos, _Silla_Ruedas) y estadísticas de jugador, contra la API falsa.</summary>
public sealed class RankingsTests
{
    private const string Tipos = """
        [{"federacion":0,"tipo":15,"nombre":"SILLA RUEDAS","modalidad":"ABSOLUTO","genero":"X","categoria":"ABSOLUTO"},
         {"federacion":0,"tipo":10000,"nombre":"RANKING UNICO MASCULINO","modalidad":"ABSOLUTO","genero":"M","categoria":"ABSOLUTO",
          "fechaActualizacion":"2026-11-04","jugadores":16180,"pruebas":95,"pdfUrl":"https://www.padelfederacion.es/refs/docs/RU.pdf","mejoresResultados":13},
         {"federacion":0,"tipo":10001,"nombre":"RANKING UNICO FEMENINO","modalidad":"ABSOLUTO","genero":"F","categoria":"ABSOLUTO"},
         {"federacion":0,"tipo":5001,"nombre":"FEP-CADETE FEMENINO","modalidad":"MENORES","genero":"F","categoria":"CADETE"},
         {"federacion":0,"tipo":4000,"nombre":"FEP-JUNIOR MASCULINO","modalidad":"MENORES","genero":"M","categoria":"JUNIOR"},
         {"federacion":0,"tipo":10100,"nombre":"UNICO VETERANOS MASCULINO","modalidad":"VETERANOS","genero":"M","categoria":"CAT"},
         {"federacion":0,"tipo":12035,"nombre":"CAT +35 MIXTO","modalidad":"VETERANOS","genero":"X","categoria":"CAT35"}]
        """;

    private const string Puesto = """
        {"posicion":1,"licencia":900002,"jugador":"Luis Ejemplo","torneos":12,"puntos":64350.0,"torneosAverage":12,"puntosAverage":64350.0,"sube":2,"jornadasPuesto":3}
        """;

    private static ApiFalsa Api() => ApiFalsa.ConDatos()
        .Responde("/api/v1/competicion/rankings/tipos?federacion=0", Tipos)
        .Responde("/api/v1/competicion/rankings/0/10000?pagina=1&limite=100", $$"""{"total":250,"pagina":1,"limite":100,"items":[{{Puesto}}]}""")
        .Responde("/api/v1/competicion/rankings/0/5001?pagina=1&limite=100", """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        .Responde("/api/v1/competicion/rankings/0/10000?limite=200&texto=luis", $$"""{"total":1,"pagina":1,"limite":200,"items":[{{Puesto}}]}""")
        .Responde("/api/v1/competicion/rankings/jugadores/900002", """
            [{"federacion":13,"tipo":101,"nombre":"Madrid","modalidad":"ABSOLUTO","genero":"M","categoria":"ABSOLUTO"},
             {"federacion":0,"tipo":10000,"nombre":"RANKING UNICO MASCULINO","modalidad":"ABSOLUTO","genero":"M","categoria":"ABSOLUTO"}]
            """)
        .Responde("/api/v1/competicion/rankings/0/10000?limite=200&licencia=900002", $$"""{"total":1,"pagina":1,"limite":200,"items":[{{Puesto}}]}""")
        .Responde("/api/v1/competicion/rankings/0/10000/jugadores/900002", """
            [{"idTorneo":29073,"anio":2026,"torneo":"III SUPER GRAN SLAM","fechaFin":"2026-07-19","ronda":"Semifinalista","puntos":3600,"suma":false,"enPeriodo":true},
             {"idTorneo":20001,"anio":2025,"torneo":"OPEN ANTIGUO","fechaFin":"2025-03-01","ronda":"Cuartos","puntos":900,"suma":false,"enPeriodo":false}]
            """)
        .Responde("/api/v1/competicion/rankings/jugadores/900002/estadisticas", """
            {"licencia":900002,"jugador":"Luis Ejemplo","categoria":"SENIOR","clubAutonomico":"Club A","clubNacional":null,"fotoUrl":null,
             "partidos":{"ganados":8,"perdidos":2},"sets":{"ganados":17,"perdidos":6},"juegos":null,"ultimaPareja":"Juan Pareja",
             "mejorResultado":{"ronda":"Campeón","nivel":"Primera Categoría","veces":3},
             "evolucion":[{"fecha":"2026-10-28","posicion":3,"puntos":60000},{"fecha":"2026-11-04","posicion":1,"puntos":64350}],
             "torneosEquipos":[{"idTorneo":3001,"anio":2025,"torneo":"Cto. España Equipos","fechaFin":"2025-10-05","juega":true,"puntua":false}],
             "torneosJugados":7,"palmares":[{"ronda":"Campeón","veces":2},{"ronda":"Cuartos","veces":5}],
             "companeros":[{"jugador":"Juan Pareja","torneos":5}],"mejorPuesto":{"fecha":"2025-06-02","posicion":1,"puntos":70000}}
            """);

    private static async Task<string> Get(FabricaWeb web, string ruta, HttpStatusCode estado = HttpStatusCode.OK)
    {
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(estado, r.StatusCode);
        return await r.Content.ReadAsStringAsync();
    }

    /// <summary>El ranking único masculino tarda en la API más de los 3 segundos que espera el resto de la web.</summary>
    [Fact]
    public async Task Una_clasificacion_lenta_se_espera_en_vez_de_decir_que_no_esta()
    {
        var api = Api();
        using var web = new FabricaWeb(api);
        await Get(web, "/rankings?s=menores");   // deja en caché la lista de rankings
        api.Tarda = TimeSpan.FromSeconds(3.5);

        var html = await Get(web, "/rankings");

        Assert.DoesNotContain("Este ranking no está disponible ahora mismo", html, StringComparison.Ordinal);
        Assert.Contains("Luis", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_ranking_absoluto_sale_por_defecto_con_su_cabecera_pestanas_y_paginas()
    {
        using var web = new FabricaWeb(Api());
        var html = await Get(web, "/rankings");

        Assert.Contains("RANKING UNICO MASCULINO", html, StringComparison.Ordinal);
        Assert.Contains("16.180", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/refs/docs/RU.pdf\"", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"estadisticas?id=900002\">Luis Ejemplo</a>", html, StringComparison.Ordinal);
        Assert.Contains("64.350", html, StringComparison.Ordinal);
        Assert.Contains("▲2", html, StringComparison.Ordinal);
        Assert.Contains("Puestos 1–100 de 250", html, StringComparison.Ordinal);
        Assert.Contains("href=\"rankings?s=absoluto&amp;cat=ABSOLUTO&amp;g=M&amp;pagina=2\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"rankings?s=silla\"", html, StringComparison.Ordinal);
        Assert.Contains("13 mejores resultados", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_podio_saca_a_los_tres_primeros_con_su_foto_o_sus_iniciales()
    {
        using var web = new FabricaWeb(Api().Responde("/api/v1/competicion/rankings/0/10000?pagina=1&limite=100", """
            {"total":3,"pagina":1,"limite":100,"items":[
              {"posicion":1,"licencia":900002,"jugador":"Luis Ejemplo","torneos":12,"puntos":64350,"torneosAverage":12,"puntosAverage":64350,
               "fotoUrl":"https://www.padelfederacion.es/gESTION/Fotos/900002.jpg"},
              {"posicion":2,"licencia":900003,"jugador":"marta ñúñez","torneos":10,"puntos":50000,"torneosAverage":1,"puntosAverage":50000},
              {"posicion":3,"licencia":900004,"jugador":"Pablo Prueba","torneos":9,"puntos":40000,"torneosAverage":9,"puntosAverage":40000}]}
            """));
        var html = await Get(web, "/rankings");
        var segunda = await Get(web, "/rankings?s=absoluto&cat=ABSOLUTO&g=M&pagina=2");

        Assert.Contains("rk-podio__item rk-podio__item--oro", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"https://www.padelfederacion.es/gESTION/Fotos/900002.jpg\"", html, StringComparison.Ordinal);
        Assert.Contains(">MÑ</span>", html, StringComparison.Ordinal);                    // sin foto: iniciales
        Assert.Contains("1 torneo en el ranking", html, StringComparison.Ordinal);
        Assert.Contains("rk-podio__item--bronce", html, StringComparison.Ordinal);
        Assert.DoesNotContain("rk-podio", segunda, StringComparison.Ordinal);               // solo en la primera página
    }

    [Fact]
    public async Task Un_ranking_sin_puestos_lo_ordena_la_web_por_puntos()
    {
        const string SinPuestos = """
            {"total":3,"pagina":1,"limite":200,"items":[
              {"posicion":0,"licencia":119,"jugador":"Ricardo Veterano","torneos":1,"puntos":57,"torneosAverage":1,"puntosAverage":57},
              {"posicion":0,"licencia":196,"jugador":"Jaime Veterano","torneos":1,"puntos":190,"torneosAverage":1,"puntosAverage":190},
              {"posicion":0,"licencia":254,"jugador":"Javier Veterano","torneos":1,"puntos":120,"torneosAverage":1,"puntosAverage":120}]}
            """;
        using var web = new FabricaWeb(Api()
            .Responde("/api/v1/competicion/rankings/0/10100?pagina=1&limite=100", SinPuestos)
            .Responde("/api/v1/competicion/rankings/0/10100?pagina=1&limite=200", SinPuestos)
            .Responde("/api/v1/competicion/rankings/0/10100?limite=200&texto=javier", """
                {"total":1,"pagina":1,"limite":200,"items":[{"posicion":0,"licencia":254,"jugador":"Javier Veterano","torneos":1,"puntos":120,"torneosAverage":1,"puntosAverage":120}]}
                """));

        var html = await Get(web, "/rankings?s=veteranos");
        var busqueda = await Get(web, "/rankings?s=veteranos&cat=CAT&g=M&q=javier");

        var jaime = html.IndexOf("<a href=\"estadisticas?id=196\">Jaime", StringComparison.Ordinal);
        var javier = html.IndexOf("<a href=\"estadisticas?id=254\">Javier", StringComparison.Ordinal);
        var ricardo = html.IndexOf("<a href=\"estadisticas?id=119\">Ricardo", StringComparison.Ordinal);
        Assert.True(jaime > 0 && jaime < javier && javier < ricardo);
        Assert.Contains("rk-podio__item--oro", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-pos\">2</span>", busqueda, StringComparison.Ordinal);
    }

    [Fact]
    public void Los_empates_a_puntos_comparten_puesto()
    {
        var puestos = FEP.Web.Rankings.ContenidoRankings.PorPuntos([
            new(0, 1, "A", 1, 10, 1, 10m), new(0, 2, "B", 1, 30, 1, 30m), new(0, 3, "C", 1, 30, 1, 30m), new(0, 4, "D", 1, 5, 1, 5m)]);

        Assert.Equal([2, 3, 1, 4], puestos.Select(p => p.Licencia));
        Assert.Equal([1, 1, 3, 4], puestos.Select(p => p.Posicion ?? 0));
    }

    [Fact]
    public async Task Las_direcciones_antiguas_abren_su_pestana_y_menores_elige_categoria_y_genero()
    {
        using var web = new FabricaWeb(Api());
        var html = await Get(web, "/Ranking_Menores.asp?cat=CADETE&g=F");

        Assert.Contains("FEP-CADETE FEMENINO", html, StringComparison.Ordinal);
        Assert.Contains(">Junior</a>", html, StringComparison.Ordinal);
        Assert.Contains("todavía no tiene jugadores", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Buscar_en_el_ranking_por_nombre()
    {
        using var web = new FabricaWeb(Api());
        var html = await Get(web, "/rankings?s=absoluto&cat=ABSOLUTO&g=M&q=luis");

        Assert.Contains("1 jugador/a encontrado.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Puestos 1–", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_estadisticas_juntan_rankings_torneos_y_datos_del_jugador()
    {
        using var web = new FabricaWeb(Api());
        var html = await Get(web, "/Estadisticas.asp?id=900002");

        Assert.Contains("Luis Ejemplo", html, StringComparison.Ordinal);
        Assert.Contains("Club A", html, StringComparison.Ordinal);
        Assert.Contains("Juan Pareja", html, StringComparison.Ordinal);
        Assert.Contains("Campeón · Primera Categoría", html, StringComparison.Ordinal);
        Assert.Contains("80 %", html, StringComparison.Ordinal);                              // partidos 8-2
        Assert.Contains("III SUPER GRAN SLAM", html, StringComparison.Ordinal);
        Assert.Contains("class=\"est-cuenta\"", html, StringComparison.Ordinal);              // torneo dentro del periodo
        Assert.Contains("Evolución en el Ranking Único", html, StringComparison.Ordinal);
        Assert.Contains("Cto. España Equipos", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Madrid<", html, StringComparison.Ordinal);                     // solo rankings de la FEP
        Assert.Contains("Club competición nacional</dt><dd>—</dd>", html, StringComparison.Ordinal);   // como la web actual, aunque falte
        Assert.Contains("Juegos</dt>", html, StringComparison.Ordinal);                         // sin datos: 0
        Assert.Contains("Campeón · Primera Categoría (3)", html, StringComparison.Ordinal);
        Assert.Contains("<b>2</b><span>títulos</span>", html, StringComparison.Ordinal);
        Assert.Contains("Mejor puesto histórico", html, StringComparison.Ordinal);
        Assert.Contains("▲ 2", html, StringComparison.Ordinal);                                 // del 3 al 1
        Assert.Contains("<span class=\"est-sino est-sino--no\">No</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_estadisticas_en_la_API_la_pagina_sale_con_sus_rankings_y_una_licencia_desconocida_avisa()
    {
        using var web = new FabricaWeb(Api()
            .Responde("/api/v1/competicion/rankings/jugadores/900002/estadisticas", "{}", HttpStatusCode.NotFound)
            .Responde("/api/v1/competicion/rankings/jugadores/123", "[]"));

        var html = await Get(web, "/estadisticas?id=PS900002");
        var otra = await Get(web, "/estadisticas?id=123");

        Assert.Contains("RANKING UNICO MASCULINO", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Evolución en el Ranking Único", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/Estadisticas?id=900002\">Verlos en la web actual", html, StringComparison.Ordinal);
        Assert.Contains("no aparece en ningún ranking", otra, StringComparison.Ordinal);
    }
}
