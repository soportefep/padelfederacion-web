using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Circuito de menores desde 2027: pruebas de los calendarios, guía, calculadora y calendario del año.</summary>
public sealed class MenoresTemporadaTests
{
    private const string Vacia = """{"total":0,"pagina":1,"limite":100,"items":[]}""";

    // Reloj de los tests: 02/12/2026 → la temporada vigente es la de 2027.
    private static ApiFalsa Api()
    {
        var api = new ApiFalsa()
            .Responde("/api/v1/federacion/federaciones", """
                [{"id":0,"nombre":"Federación Española de Pádel","abreviatura":"FEP"},
                 {"id":6,"nombre":"Federación Andaluza de Pádel","abreviatura":"AND"},
                 {"id":11,"nombre":"Federación Aragonesa de Pádel","abreviatura":"ARA"}]
                """)
            .Responde("/api/v1/competicion/calendario/anios?federacion=6", "[2027]")
            .Responde("/api/v1/competicion/calendario/anios?federacion=11", "[2027]")
            .Responde("/api/v1/competicion/calendario?federacion=0&anio=2027", """
                {"federacion":0,"anio":2027,"pruebas":[
                  {"id":1,"fechaInicio":"2027-02-05","fechaFin":"2027-02-07","campeonato":"*Circuito Nacional de Menores 1– Acceso mediante clasificatorio territorial + ranking nacional","sede":"CLUB DE PRUEBA (Jaén)","grupos":["menores"]},
                  {"id":2,"fechaInicio":"2027-05-21","fechaFin":"2027-05-23","campeonato":"Circuito Nacional de Menores 4 – acceso únicamente por ranking nacional","sede":"CLUB A (Zaragoza)","grupos":["menores"]},
                  {"id":3,"fechaInicio":"2027-05-21","fechaFin":"2027-05-23","campeonato":"Circuito Nacional de Menores 4 – acceso únicamente por ranking nacional","sede":"CLUB B (Ciudad Real)","grupos":["menores"]},
                  {"id":4,"fechaInicio":"2027-03-05","fechaFin":"2027-03-07","campeonato":"Campeonato de España por Equipos Cadete","sede":null,"grupos":["menores"]},
                  {"id":5,"fechaInicio":"2027-03-05","fechaFin":"2027-03-07","campeonato":"Absoluto de prueba","sede":null,"grupos":["absoluto"]}]}
                """)
            .Responde("/api/v1/competicion/calendario?federacion=6&anio=2027", """
                {"federacion":6,"anio":2027,"pruebas":[
                  {"id":10,"fechaInicio":"2027-01-22","fechaFin":"2027-01-24","campeonato":"CLASIFICATORIO CNMEN 1 · PUNTUABLE RANKING FEP NIVEL III 30*","sede":"CLUB - SEVILLA","grupos":["menores"]},
                  {"id":11,"fechaInicio":"2027-01-22","fechaFin":"2027-01-24","campeonato":"CLASIFICATORIO CNMEN 1 · PUNTUABLE RANKING FEP NIVEL III 30*","sede":"CLUB - SEVILLA","grupos":["menores"]},
                  {"id":12,"fechaInicio":"2027-02-12","fechaFin":"2027-02-14","campeonato":"CAMPEONATO PROVINCIAL DE MENORES","sede":null,"grupos":["menores"]}]}
                """)
            .Responde("/api/v1/competicion/calendario?federacion=11&anio=2027", """{"federacion":11,"anio":2027,"pruebas":[]}""");
        foreach (var anio in new[] { 2026, 2027 })
        {
            foreach (var resto in new[] { "liga=false&limite=100", "liga=true&limite=100", "liga=true&limite=100&tipo=PAREJAS" })
            {
                api.Responde($"/api/v1/competicion/torneos?federacion=0&temporada={anio}&{resto}", Vacia);
            }
        }
        return api;
    }

    private static async Task<string> HtmlAsync(ApiFalsa api, string ruta)
    {
        using var web = new FabricaWeb(api);
        using var r = await web.CreateClient().GetAsync(new Uri(ruta, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return WebUtility.HtmlDecode(await r.Content.ReadAsStringAsync());
    }

    private static JsonElement Datos(string html)
    {
        var m = Regex.Match(html, "id=\"mnDatos\">(.*?)</script>", RegexOptions.Singleline);
        Assert.True(m.Success);
        return JsonDocument.Parse(m.Groups[1].Value).RootElement;
    }

    [Theory]
    [InlineData("Circuito Nacional de Menores 1– Acceso mediante clasificatorio territorial + ranking nacional", "NC", "Circuito Nacional 1")]
    [InlineData("*Circuito Nacional de Menores 7 – acceso únicamente por ranking nacional", "NR", "Circuito Nacional 7")]
    [InlineData("Clasificatorio Autonómico Campeonato de España de Menores", "PT", "Previa territorial del Campeonato de España")]
    [InlineData("Previa open Campeonato de España de Menores", "PO", "Previa open del Campeonato de España")]
    [InlineData("XL Cto. de España de Menores", "CE", "Campeonato de España")]
    [InlineData("Máster final Circuito Nacional de Menores", "MF", "Máster Final")]
    public void Reconoce_las_pruebas_nacionales(string nombre, string tipo, string corto) =>
        Assert.Equal((tipo, corto), PruebasMenores.Nacional(nombre));

    [Theory]
    [InlineData("CLASIFICATORIO CNMEN 2 · PUNTUABLE RANKING FEP NIVEL III", "Andalucía", "CI", false)]
    [InlineData("MENORES 5000 · PUNTUABLE RANKING FAP/FEP NIVEL IV", "Andalucía", "PR", false)]
    [InlineData("CAMPEONATO DE ANDALUCÍA DE MENORES · PUNTUABLE RANKING FEP NIVEL II", "Andalucía", "CA", false)]
    [InlineData("CLASIFICATORIO AUTONÓMICO CAMPEONATO DE ESPAÑA DE MENORES", "Andalucía", "PT", false)]
    [InlineData("CAMPEONATO DE ASTURIAS DE MENORES", "Asturias", "CA", false)]
    [InlineData("CAM 3 PUNTUABLE FEP", "Aragón", "CI", true)]
    [InlineData("CAM 5 NO PUNTUABLE", "Aragón", null, false)]
    [InlineData("CTO ASTURIAS MIXTO", "Asturias", null, false)]
    [InlineData("MASTER DE MENORES FPPA", "Asturias", null, false)]
    [InlineData("Circuito Nacional de Menores 1 FEP", "Asturias", null, false)]
    [InlineData("CAMPEONATO PROVINCIAL DE MENORES", "Andalucía", null, false)]
    public void De_una_comunidad_solo_cuentan_las_que_puntuan(string nombre, string territorio, string? tipo, bool dudoso) =>
        Assert.Equal(tipo is null ? null : (tipo, dudoso), PruebasMenores.Territorial(nombre, territorio));

    [Theory]
    [InlineData("2027-02-05", "2027-01-27")]
    [InlineData("2027-07-09", "2027-06-30")]
    [InlineData("2027-12-10", "2027-12-01")]
    public void El_cierre_es_el_miercoles_de_la_semana_anterior_a_las_12(string inicio, string cierre) =>
        Assert.Equal(DateTime.Parse(cierre + "T12:00", Formato.Es), TemporadaMenores.CierrePrevisto(DateOnly.Parse(inicio, Formato.Es)));

    [Fact]
    public void Los_puntos_bajan_en_cada_ronda_y_cada_tipo_tiene_su_tabla()
    {
        foreach (var t in TemporadaMenores.Todas)
        {
            Assert.All(t.Puntos.Values, p => Assert.Equal(p.OrderDescending(), p));
            Assert.All(t.Tipos, x => Assert.True(t.Puntos.ContainsKey(x.Estrellas[^1] + (x.Extra ? 2 : 0)), x.Clave));
        }
    }

    [Fact]
    public async Task La_calculadora_lleva_los_torneos_de_la_API_sin_repetir_ni_los_que_no_puntuan()
    {
        var html = await HtmlAsync(Api(), "/calculadora-menores");
        var d = Datos(html);
        var torneos = d.GetProperty("torneos").EnumerateArray().ToList();
        string N(JsonElement e) => e.GetProperty("n").GetString()!;
        List<JsonElement> De(int fed) => [.. torneos.Where(t => t.GetProperty("f").ValueKind == JsonValueKind.Number && t.GetProperty("f").GetInt32() == fed)];

        Assert.Equal(2027, d.GetProperty("anio").GetInt32());
        // Las dos sedes del nacional 4 son un torneo.
        Assert.Equal("Zaragoza o Ciudad Real", Assert.Single(torneos, t => N(t) == "Circuito Nacional 4").GetProperty("s").GetString());
        Assert.Single(torneos, t => N(t) == "Circuito Nacional 1");
        Assert.DoesNotContain(torneos, t => N(t).Contains("Absoluto", StringComparison.Ordinal));
        // Andalucía: el clasificatorio cargado dos veces sale una, los que faltan van con la sede por publicar y el provincial no sale.
        Assert.Equal(4, De(6).Count);
        Assert.Equal("Sevilla", De(6)[0].GetProperty("s").GetString());
        Assert.DoesNotContain(De(6), t => N(t).Contains("Provincial", StringComparison.OrdinalIgnoreCase));
        // Aragón no ha publicado: usa las comunes.
        Assert.Empty(De(11));
        Assert.False(d.GetProperty("comunidades").EnumerateArray().Single(c => c.GetProperty("id").GetInt32() == 11).GetProperty("c").GetBoolean());
        Assert.DoesNotContain("no han podido cargarse", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_la_API_la_calculadora_y_la_guia_se_abren()
    {
        Assert.Contains("no han podido cargarse", await HtmlAsync(new ApiFalsa { Caida = true }, "/calculadora-menores"), StringComparison.Ordinal);
        var guia = await HtmlAsync(new ApiFalsa { Caida = true }, "/guia-menores");
        Assert.Contains("Juega en Infantil", guia, StringComparison.Ordinal);
        Assert.Contains("2017 o después", guia, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_guia_en_PDF_se_descarga_y_esta_entre_los_documentos_del_circuito()
    {
        var pdf = TemporadaMenores.De(2027)!.GuiaPdf!;
        Assert.Contains($"href=\"{pdf}\"", await HtmlAsync(Api(), "/guia-menores"), StringComparison.Ordinal);
        Assert.Contains($"href=\"{pdf}\"", await HtmlAsync(Api(), "/circuito-menores"), StringComparison.Ordinal);
        Assert.DoesNotContain(pdf, await HtmlAsync(Api(), "/circuito-menores?anio=2026"), StringComparison.Ordinal);
        using var web = new FabricaWeb(Api());
        using var r = await web.CreateClient().GetAsync(new Uri("/" + pdf, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task El_circuito_abre_en_2027_con_los_nacionales_del_calendario_y_el_primer_cierre()
    {
        var html = await HtmlAsync(Api(), "/circuito-menores");

        Assert.Contains("Temporada 2027", html, StringComparison.Ordinal);
        Assert.Contains("href=\"guia-menores\"", html, StringComparison.Ordinal);
        Assert.Contains("27 de enero, 12:00", html, StringComparison.Ordinal);
        Assert.Contains("Plaza o ranking", html, StringComparison.Ordinal);
        Assert.DoesNotContain("dos tipos de torneos", html, StringComparison.Ordinal);
        Assert.Contains("dos tipos de torneos", await HtmlAsync(Api(), "/circuito-menores?anio=2026"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_ano_de_un_vistazo_esta_en_la_guia_con_el_formato_de_los_calendarios()
    {
        var guia = await HtmlAsync(Api(), "/guia-menores");
        var seccion = guia[guia.IndexOf("id=\"calendario\"", StringComparison.Ordinal)..guia.IndexOf("id=\"espana\"", StringComparison.Ordinal)];
        Assert.Contains("El año de un vistazo", seccion, StringComparison.Ordinal);
        Assert.Contains("class=\"cp-regla\"", seccion, StringComparison.Ordinal);
        Assert.Contains("id=\"m-2027-02\"", seccion, StringComparison.Ordinal);
        Assert.Contains("Inscripción hasta el 27 de enero, 12:00", seccion, StringComparison.Ordinal);
        Assert.Contains("Equipos Cadete", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("Absoluto de prueba", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("SEVILLA", seccion, StringComparison.OrdinalIgnoreCase);

        Assert.Contains("El calendario no está disponible", await HtmlAsync(new ApiFalsa { Caida = true }, "/guia-menores"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_calendario_de_las_federaciones_lleva_la_norma_de_2027_y_ya_no_el_ano_de_un_vistazo()
    {
        var menores = await HtmlAsync(Api(), "/calendario-menores-ffaa?anio=2027");
        Assert.Contains("12 mejores resultados", menores, StringComparison.Ordinal);
        Assert.DoesNotContain("hasta 6 pruebas", menores, StringComparison.Ordinal);
        Assert.DoesNotContain("El año de un vistazo", menores, StringComparison.Ordinal);
        Assert.DoesNotContain("Inscripción hasta el", menores, StringComparison.Ordinal);
        Assert.DoesNotContain("12 mejores resultados", await HtmlAsync(Api(), "/calendario-veteranos-ffaa?anio=2027"), StringComparison.Ordinal);
    }
}
