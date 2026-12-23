namespace FEP.Web.Tests;

/// <summary>
/// Cruce por equipos sin resultados todavía. EquiposEnfrentamientos.asp volvía a la ficha sin decir nada; aquí el cuadro lo
/// explica, y las parejas salen solo si la API las manda (con el plazo de la alineación cerrado).
/// </summary>
public sealed class CruceSinResultadosTests
{
    private const string Aviso = "<span class=\"cdr-elim-nota\">Aún no hay resultados</span>";
    private const string AvisoPanel = "Aún no hay resultados. Estas son las parejas que han puesto los equipos.";

    private static async Task<string> TorneoAsync(string pareja2, string resto)
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/competicion/torneos/31330", """
                {"id":31330,"federacion":0,"nombre":"Equipos de prueba","fechaInicio":"2099-06-08","fechaFin":"2099-06-10",
                 "finInscripcion":"2099-05-20T12:00:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/31330/cuadros", """
                [{"categoria":"ABSOLUTO","genero":"M","nivel":1,"fase":"Final","titulo":"",
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":null,"posicion":1,"pareja1":{"idPareja":5,"jugadores":["CLUB ARRIBA"],"cabezaDeSerie":null},
                     "pareja2":PAREJA2,"horario":"2099-06-08T12:00:00+02:00","lugar":null,"pista":null,"streamingUrl":null,"incidencia":null,RESTO}]}],
                  "campeon":null,"finalista":null}]
                """.Replace("PAREJA2", pareja2, StringComparison.Ordinal).Replace("RESTO", resto, StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        using var r = await web.CreateClient().GetAsync(new Uri("/torneo?id=31330", UriKind.Relative));
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadAsStringAsync();
    }

    private const string Abajo = """{"idPareja":6,"jugadores":["CLUB ABAJO"],"cabezaDeSerie":null}""";

    private static string Enfrentamiento(string ganador, string resultado) =>
        $$"""
        "enfrentamiento":[{"numero":1,"jugadores1":["ANA UNO","BEA DOS"],"jugadores2":["CARLA TRES","DIANA CUATRO"],"ganador":{{ganador}},"resultado":{{resultado}},"incidencia":null}]
        """;

    [Fact]
    public async Task Con_el_plazo_abierto_dice_que_no_hay_resultados_y_no_ensena_parejas()
    {
        var html = await TorneoAsync(Abajo, "\"ganador\":null,\"resultado\":null,\"enfrentamiento\":null");
        Assert.Contains(Aviso, html, StringComparison.Ordinal);
        Assert.DoesNotContain("cdr-elim-btn", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_el_plazo_cerrado_ensena_las_parejas_y_dice_que_no_hay_resultados()
    {
        var html = await TorneoAsync(Abajo, "\"ganador\":null,\"resultado\":null," + Enfrentamiento("null", "null"));
        Assert.Contains(Aviso, html, StringComparison.Ordinal);
        Assert.Contains(AvisoPanel, html, StringComparison.Ordinal);
        Assert.Contains("Ana Uno / Bea Dos", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_algun_resultado_o_ya_jugado_no_lo_dice()
    {
        foreach (var resto in new[]
        {
            "\"ganador\":null,\"resultado\":null," + Enfrentamiento("1", "\"6/1-6/2\""),
            "\"ganador\":1,\"resultado\":\"2/1\"," + Enfrentamiento("null", "null"),
        })
        {
            Assert.DoesNotContain("Aún no hay resultados", await TorneoAsync(Abajo, resto), StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"idPareja":null,"jugadores":["BYE"],"cabezaDeSerie":null}""")]
    public async Task Sin_rival_o_contra_un_bye_no_lo_dice(string pareja2) =>
        Assert.DoesNotContain("Aún no hay resultados",
            await TorneoAsync(pareja2, "\"ganador\":null,\"resultado\":null,\"enfrentamiento\":null"), StringComparison.Ordinal);
}
