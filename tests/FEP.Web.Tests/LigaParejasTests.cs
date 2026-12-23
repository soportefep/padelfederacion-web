namespace FEP.Web.Tests;

/// <summary>Las ligas por parejas de la FEP no se inscriben por la web: la ficha manda a competición (PAR-10).</summary>
public class LigaParejasTests
{
    private static async Task<string> FichaAsync(int federacion, bool liga)
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/competicion/torneos/29916", $$"""
                {"id":29916,"federacion":{{federacion}},"nombre":"Liga por parejas de prueba","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-09-30T23:45:00","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO","ciudad":"Logroño",
                 "club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,"infoAdicional":null,"infoInscripcion":null,"observaciones":null,
                 "categorias":[{"id":"11","nombre":"Primera categoría","genero":"M","cuota":60}],"jueces":[],"documentos":[],"liga":{{(liga ? "true" : "false")}}}
                """)
            .Responde("/api/v1/competicion/torneos/29916/cuadros", "[]");
        using var web = new FabricaWeb(api);
        return System.Net.WebUtility.HtmlDecode(await web.CreateClient().GetStringAsync("/torneo?id=29916"));
    }

    [Fact]
    public async Task La_liga_de_la_FEP_manda_a_competicion()
    {
        var html = await FichaAsync(0, liga: true);

        Assert.Contains("Para inscribirte, escribe a <a class=\"cp-link\" href=\"mailto:competicion@padelfederacion.es\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Inscribirme</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Con tarjeta al inscribirte", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(6, true)]   // las autonómicas marcan como liga torneos normales
    public async Task Los_demas_siguen_igual(int federacion, bool liga)
    {
        var html = await FichaAsync(federacion, liga);

        Assert.Contains(">Inscribirme</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Para inscribirte, escribe a", html, StringComparison.Ordinal);
    }
}
