using System.Net;
using System.Text.RegularExpressions;
using FEP.Web.Api;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Páginas de competición: calendario FEP, campeonatos de España y ficha de torneo.</summary>
public sealed class CompeticionPaginasTests
{
    /// <summary>Datos de la portada más los años del calendario y la ficha del torneo 31320.</summary>
    private static ApiFalsa ConCompeticion() => ApiFalsa.ConDatos()
        .Responde("/api/v1/competicion/calendario/anios?federacion=0", "[2027,2026,2025]")
        .Responde("/api/v1/competicion/torneos/31320", """
            {"id":31320,"federacion":0,"nombre":"Cto. España en Silla de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
             "finInscripcion":"2026-12-02T12:00:00","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
             "ciudad":"Arroyomolinos","provincia":28,
             "club":{"id":"0280001","nombre":"Club de prueba","direccion":"Calle Falsa 1","web":"www.club.example","latitud":40.27,"longitud":-3.92},
             "cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":1,
             "infoAdicional":"<p>Primera l&iacute;nea</p><script>alert(1)</script><br>Segunda","infoInscripcion":null,"observaciones":null,
             "infoImagen":null,"infoSeguridad":null,
             "categorias":[{"id":"1","nombre":"Absoluta","genero":"X","cuota":25,"anioNacimientoDesde":0,"anioNacimientoHasta":2010,
               "rankingDesde":1,"rankingHasta":16,"sunpadDesde":null,"sunpadHasta":null,"comunidadResidencia":null,"comunidadClub":null,
               "provinciaResidencia":null,"provinciaClub":null,"comunitarios":true,"extranjeros":true,"residentes":true,"exigeLicenciaRenovada":true}],
             "jueces":[{"nombre":"Juez de Prueba","tipo":"Juez árbitro"}],
             "documentos":[{"nombre":"Normativa","url":"https://www.padelfederacion.es/docs/normativa.pdf"}]}
            """);

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(FabricaWeb web, string ruta)
    {
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task El_calendario_pinta_las_pruebas_por_meses_con_su_categoria_y_enlace_a_la_ficha()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (estado, html) = await GetAsync(web, "/calendario");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("id=\"m-2026-12\"", html, StringComparison.Ordinal);
        Assert.Contains("Diciembre 2026", html, StringComparison.Ordinal);
        Assert.Contains("data-cat=\"sil\"", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"torneo?id=31320\">Cto. España en Silla de prueba</a>", html, StringComparison.Ordinal);
        // Sin grupo (Sub 23): sale como «Otras», sin enlace (ni a un torneo 0).
        Assert.Contains("data-cat=\"otr\"", html, StringComparison.Ordinal);
        Assert.Contains("<h3>Prueba Sub 23</h3>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("torneo?id=0", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"2026\" selected=\"selected\">2026</option>", html, StringComparison.Ordinal);
        // El cartel sale de su torneo; la regla de diciembre tiene su barra del 11 al 13.
        Assert.Contains("class=\"cp-pc-img\" src=\"https://www.padelfederacion.es/Paginas/Torneos/2026/cartel%20silla.jpg\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"--d:11;--h:13;--r:0\" href=\"torneo?id=31320\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cp-pc-cuando is-proxima\">Faltan 9 días</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_calendario_acepta_el_parametro_ano_de_la_web_antigua()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (_, html) = await GetAsync(web, "/calendario?ano=2027");

        Assert.Contains("Temporada 2027", html, StringComparison.Ordinal);
        Assert.Contains("Absoluta y Veteranos de prueba", html, StringComparison.Ordinal);
        // Si la gestión la ha hecho visible, es calendario oficial aunque la sede esté sin adjudicar.
        Assert.Contains("<title>Calendario FEP 2027 · FEP</title>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tentativ", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sin_API_el_calendario_avisa_y_enlaza_a_la_web_actual()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });
        var (estado, html) = await GetAsync(web, "/calendario");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("El calendario no está disponible ahora mismo", html, StringComparison.Ordinal);
        Assert.Contains("https://www.padelfederacion.es/CalendarioFEP", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_campeonatos_ensenan_la_inscripcion_abierta_con_su_cuenta_atras()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (estado, html) = await GetAsync(web, "/campeonatos");

        Assert.Equal(HttpStatusCode.OK, estado);
        // Reloj de los tests: 02/12/2026 11:00 en Madrid; el plazo del 31320 cierra a las 12:00.
        var abiertos = html[html.IndexOf("id=\"abiertos\"", StringComparison.Ordinal)..];
        Assert.Contains("Cto. España en Silla de prueba", abiertos, StringComparison.Ordinal);
        Assert.Contains("data-cierre=\"2026-12-02T12:00:00&#x2B;01:00\"", abiertos, StringComparison.Ordinal);
        // «Inscribirme» lleva a la ficha nueva (su botón decide si el formulario es el de esta web o el de la actual).
        Assert.Contains("href=\"torneo?id=31320\">Inscribirme</a>", abiertos, StringComparison.Ordinal);
        Assert.DoesNotContain("Torneos_Previo.asp", abiertos, StringComparison.Ordinal);
        // El Máster (22 de noviembre) ya se ha jugado: va en «Ya jugados».
        Assert.Contains("Máster de Menores de prueba", html[html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_campeonatos_ensenan_inscripcion_abierta_y_proximos_en_juego_con_la_inscripcion_cerrada()
    {
        var api = ConCompeticion().Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
            {"total":4,"pagina":1,"limite":100,"items":[
              {"id":1,"federacion":0,"nombre":"Torneo abierto","fechaInicio":"2026-12-18","fechaFin":"2026-12-20","finInscripcion":"2026-12-10T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]},
              {"id":2,"federacion":0,"nombre":"Torneo ya jugado","fechaInicio":"2026-11-06","fechaFin":"2026-11-08","finInscripcion":"2026-10-30T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]},
              {"id":3,"federacion":0,"nombre":"Torneo con el plazo cerrado","fechaInicio":"2026-12-11","fechaFin":"2026-12-13","finInscripcion":"2026-12-01T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]},
              {"id":4,"federacion":0,"nombre":"Torneo en juego","fechaInicio":"2026-12-01","fechaFin":"2026-12-06","finInscripcion":"2026-11-25T12:00:00","tipo":"EQUIPOS","grupos":["veteranos"]}]}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/campeonatos");

        var abiertos = html[html.IndexOf("id=\"abiertos\"", StringComparison.Ordinal)..html.IndexOf("id=\"proximos\"", StringComparison.Ordinal)];
        var proximos = html[html.IndexOf("id=\"proximos\"", StringComparison.Ordinal)..html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)];
        var jugados = html[html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)..];
        Assert.Contains("Torneo abierto", abiertos, StringComparison.Ordinal);
        Assert.DoesNotContain("Inscripción cerrada", abiertos, StringComparison.Ordinal);
        // Próximos y en juego: por fecha (el que se juega ya, primero), con la etiqueta de inscripción cerrada.
        Assert.True(proximos.IndexOf("Torneo en juego", StringComparison.Ordinal) < proximos.IndexOf("Torneo con el plazo cerrado", StringComparison.Ordinal));
        Assert.Equal(2, proximos.Split("cp-estado is-cerrada\">Inscripción cerrada").Length - 1);
        Assert.Contains("La inscripción cerró el 1 de diciembre", proximos, StringComparison.Ordinal);
        // Los ya jugados, al final y sin la etiqueta de inscripción cerrada.
        Assert.Contains("Torneo ya jugado", jugados, StringComparison.Ordinal);
        Assert.DoesNotContain("Inscripción cerrada", jugados, StringComparison.Ordinal);
    }

    private const string SinTorneos = """{"total":0,"pagina":1,"limite":100,"items":[]}""";

    /// <summary>2026 solo con uno en juego; 2027 con uno abierto (con preinscripción) y una liga por equipos.</summary>
    private static ApiFalsa FinDeAnio() => ConCompeticion()
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
            {"total":1,"pagina":1,"limite":100,"items":[
              {"id":4,"federacion":0,"nombre":"Torneo en juego","fechaInicio":"2026-12-01","fechaFin":"2026-12-06","finInscripcion":"2026-11-25T12:00:00","tipo":"EQUIPOS","grupos":["veteranos"]}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=true&limite=100", SinTorneos)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=false&limite=100", """
            {"total":2,"pagina":1,"limite":100,"items":[
              {"id":5,"federacion":0,"nombre":"Clubes con preinscripción","fechaInicio":"2027-01-22","fechaFin":"2027-01-24","finInscripcion":"2027-01-12T23:59:00","finPreinscripcion":"2027-01-02T23:59:00","tipo":"EQUIPOS","grupos":["absoluto"]},
              {"id":6,"federacion":0,"nombre":"Clubes ya preinscritos","fechaInicio":"2027-01-22","fechaFin":"2027-01-24","finInscripcion":"2027-01-12T23:59:00","finPreinscripcion":"2026-12-01T23:59:00","tipo":"EQUIPOS","grupos":["absoluto"]}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100", """
            {"total":1,"pagina":1,"limite":100,"items":[
              {"id":7,"federacion":0,"nombre":"Liga por equipos","fechaInicio":"2027-02-01","fechaFin":"2027-03-01","finInscripcion":"2027-01-20T23:59:00","tipo":"EQUIPOS","grupos":["absoluto"]}]}
            """)
        // La 7 repetida: es lo que contesta una API que aún no mira el tipo en las ligas.
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100&tipo=PAREJAS", """
            {"total":2,"pagina":1,"limite":100,"items":[
              {"id":8,"federacion":0,"nombre":"Liga por parejas","fechaInicio":"2027-02-01","fechaFin":"2027-03-01","finInscripcion":"2027-01-20T23:59:00","tipo":"PAREJAS","grupos":["absoluto"]},
              {"id":7,"federacion":0,"nombre":"Liga por equipos","fechaInicio":"2027-02-01","fechaFin":"2027-03-01","finInscripcion":"2027-01-20T23:59:00","tipo":"EQUIPOS","grupos":["absoluto"]}]}
            """);

    [Theory]
    [InlineData("/campeonatos", 2027, true)]   // como la web actual: el año más alto con torneos
    [InlineData("/campeonatos?anio=2026", 2026, false)]
    [InlineData("/campeonatos?ano=2027", 2027, false)]
    public async Task Los_campeonatos_abren_la_temporada_mas_alta_con_torneos(string ruta, int anio, bool aviso)
    {
        using var web = new FabricaWeb(FinDeAnio());
        var (_, html) = await GetAsync(web, ruta);

        Assert.Contains($"<option value=\"{anio}\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.Equal(anio == 2026, html.Contains("Torneo en juego", StringComparison.Ordinal));
        Assert.Equal(aviso, html.Contains("href=\"campeonatos?anio=2026\">temporada 2026</a>", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sin_torneos_en_la_siguiente_temporada_se_abre_la_del_anio()
    {
        using var web = new FabricaWeb(FinDeAnio()
            .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=false&limite=100", SinTorneos)
            .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100", SinTorneos)
            .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100&tipo=PAREJAS", SinTorneos));
        var (_, html) = await GetAsync(web, "/campeonatos");

        Assert.Contains("<option value=\"2026\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.Contains("Torneo en juego", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_inscripciones_abiertas_en_las_dos_temporadas_se_abre_la_siguiente()
    {
        // En 2026, el 31320 con el plazo abierto; en 2027, una liga.
        using var web = new FabricaWeb(ConCompeticion().Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100", """
            {"total":1,"pagina":1,"limite":100,"items":[
              {"id":7,"federacion":0,"nombre":"Liga por equipos","fechaInicio":"2027-02-01","fechaFin":"2027-03-01","finInscripcion":"2027-01-20T23:59:00","tipo":"EQUIPOS","grupos":["absoluto"]}]}
            """));
        var (_, html) = await GetAsync(web, "/campeonatos");

        Assert.Contains("<option value=\"2027\" selected=\"selected\">", html, StringComparison.Ordinal);
        Assert.Contains("Liga por equipos", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_anio_aun_no_tiene_torneos_se_abre_el_anterior()
    {
        const string Ruta = "/api/v1/competicion/torneos?federacion=0&temporada=";
        using var web = new FabricaWeb(ConCompeticion()
            .Responde(Ruta + "2026&liga=false&limite=100", SinTorneos).Responde(Ruta + "2026&liga=true&limite=100", SinTorneos)
            .Responde(Ruta + "2025&liga=false&limite=100", """
                {"total":1,"pagina":1,"limite":100,"items":[
                  {"id":9,"federacion":0,"nombre":"Torneo de 2025","fechaInicio":"2025-11-01","fechaFin":"2025-11-03","finInscripcion":"2025-10-20T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]}]}
                """)
            .Responde(Ruta + "2025&liga=true&limite=100", SinTorneos).Responde(Ruta + "2025&liga=true&limite=100&tipo=PAREJAS", SinTorneos));
        var (_, html) = await GetAsync(web, "/campeonatos");

        Assert.Contains("Torneo de 2025", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"2025\" selected=\"selected\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_campeonatos_ensenan_las_ligas_y_primero_el_cierre_de_la_preinscripcion()
    {
        using var web = new FabricaWeb(FinDeAnio());
        var (_, html) = await GetAsync(web, "/campeonatos");
        string Tarjeta(string nombre)
        {
            var i = html.IndexOf($">{nombre}</a></h3>", StringComparison.Ordinal);
            return html[i..html.IndexOf("</article>", i, StringComparison.Ordinal)];
        }

        Assert.Contains("href=\"torneo?id=7#que-hacer\">Inscribirme</a>", Tarjeta("Liga por equipos"), StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?id=8\">Inscribirme</a>", Tarjeta("Liga por parejas"), StringComparison.Ordinal);
        Assert.Equal(2, html.Split(">Liga por equipos</a></h3>").Length);
        var con = Tarjeta("Clubes con preinscripción");
        Assert.Contains("data-cierre=\"2027-01-02T23:59:00", con, StringComparison.Ordinal);
        Assert.Contains("Preinscripción hasta el sábado 2 de enero de 2027", con, StringComparison.Ordinal);
        Assert.Contains("Inscripción de equipos hasta el martes 12 de enero de 2027", con, StringComparison.Ordinal);
        // Pasada la preinscripción, solo la de los equipos.
        var ya = Tarjeta("Clubes ya preinscritos");
        Assert.Contains("data-cierre=\"2027-01-12T23:59:00", ya, StringComparison.Ordinal);
        Assert.DoesNotContain("reinscripción", ya[(ya.IndexOf("</h3>", StringComparison.Ordinal))..], StringComparison.Ordinal);
        Assert.DoesNotContain("La inscripción se hace en la web actual", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_campeonatos_en_juego_solo_sale_desde_el_primer_partido_con_los_horarios_visibles()
    {
        static string Cuadros(string horario) => $$"""
            [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
              "rondas":[{"avance":1,"nombre":"Final","partidos":[{"idPartido":9,"posicion":1,"pareja1":null,"pareja2":null,
                "ganador":null,"resultado":null,"horario":{{horario}},"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null}]}],
              "campeon":null,"finalista":null}]
            """;
        // Reloj de los tests: 02/12/2026 11:00 en Madrid. Los tres se juegan hoy por fechas.
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
                {"total":3,"pagina":1,"limite":100,"items":[
                  {"id":4,"federacion":0,"nombre":"Ya empezado","fechaInicio":"2026-12-01","fechaFin":"2026-12-06","finInscripcion":"2026-11-25T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]},
                  {"id":5,"federacion":0,"nombre":"Empieza a las 16:45","fechaInicio":"2026-12-02","fechaFin":"2026-12-04","finInscripcion":"2026-11-25T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]},
                  {"id":6,"federacion":0,"nombre":"Sin horarios","fechaInicio":"2026-12-02","fechaFin":"2026-12-04","finInscripcion":"2026-11-25T12:00:00","tipo":"PAREJAS","grupos":["absoluto"]}]}
                """)
            .Responde("/api/v1/competicion/torneos/4/cuadros", Cuadros("\"2026-12-01T10:00:00+01:00\""))
            .Responde("/api/v1/competicion/torneos/5/cuadros", Cuadros("\"2026-12-02T16:45:00+01:00\""))
            .Responde("/api/v1/competicion/torneos/6/cuadros", Cuadros("null"));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/campeonatos");

        string Tarjeta(string nombre)
        {
            var fin = html.IndexOf($">{nombre}</a></h3>", StringComparison.Ordinal);
            return html[html.LastIndexOf("<article", fin, StringComparison.Ordinal)..fin];
        }
        Assert.Contains("data-desde=\"2026-12-01T10:00:00&#x2B;01:00\">En juego</span>", Tarjeta("Ya empezado"), StringComparison.Ordinal);
        Assert.Contains("data-desde=\"2026-12-02T16:45:00&#x2B;01:00\" hidden=\"hidden\">En juego</span>", Tarjeta("Empieza a las 16:45"), StringComparison.Ordinal);
        Assert.DoesNotContain("En juego", Tarjeta("Sin horarios"), StringComparison.Ordinal);
    }

    /// <summary>Nombres reales de 2026: la BD no marca la cancelación, comunicación la escribe en el nombre.</summary>
    [Theory]
    [InlineData("📢CANCELADO  ❌ CIRCUITO DE VETERANOS 3 (cÓRDOBA)", "CIRCUITO DE VETERANOS 3 (cÓRDOBA)", true)]
    [InlineData("TYC 1 (cancelado)", "TYC 1", true)]
    [InlineData("Open Madrid - CANCELADA", "Open Madrid", true)]
    [InlineData("CIRCUITO DE VETERANOS 2 (GUIPÚZCOA)", "CIRCUITO DE VETERANOS 2 (GUIPÚZCOA)", false)]
    public void Los_torneos_cancelados_se_reconocen_por_el_nombre(string nombre, string limpio, bool cancelado) =>
        Assert.Equal((limpio, cancelado), Formato.SinCancelado(nombre));

    [Fact]
    public async Task Los_campeonatos_cancelados_llevan_su_etiqueta_sin_el_aviso_en_el_nombre_ni_inscripcion()
    {
        var api = ConCompeticion().Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
            {"total":2,"pagina":1,"limite":100,"items":[
              {"id":30197,"federacion":0,"nombre":"📢CANCELADO  ❌ CIRCUITO DE VETERANOS 3 (cÓRDOBA)","fechaInicio":"2026-10-30","fechaFin":"2026-11-01","finInscripcion":"2026-10-20T12:00:00","tipo":"PAREJAS","grupos":["veteranos"]},
              {"id":5,"federacion":0,"nombre":"TYC 9 (cancelado)","fechaInicio":"2026-12-18","fechaFin":"2026-12-20","finInscripcion":"2026-12-10T12:00:00","tipo":"PAREJAS","grupos":["menores"]}]}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/campeonatos");

        var proximos = html[html.IndexOf("id=\"proximos\"", StringComparison.Ordinal)..html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)];
        var jugados = html[html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)..];
        // Con el plazo aún abierto, pero cancelado: ni en «abiertos» ni con cuenta atrás; va con los próximos por su fecha.
        Assert.DoesNotContain("TYC 9", html[..html.IndexOf("id=\"proximos\"", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("<a href=\"torneo?id=5\">TYC 9</a>", proximos, StringComparison.Ordinal);
        Assert.Contains("cp-estado is-cancelado\">Cancelado</span>", proximos, StringComparison.Ordinal);
        Assert.DoesNotContain("data-cierre", proximos, StringComparison.Ordinal);
        Assert.Contains("<a href=\"torneo?id=30197\">CIRCUITO DE VETERANOS 3 (cÓRDOBA)</a>", jugados, StringComparison.Ordinal);
        Assert.Contains("cp-estado is-cancelado\">Cancelado</span>", jugados, StringComparison.Ordinal);
        Assert.DoesNotContain("CANCELADO", html.Replace("is-cancelado", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("PAREJAS", true)]
    [InlineData("EQUIPOS", false)]
    public async Task La_ficha_dice_de_que_comunidad_hay_que_ser_en_los_torneos_por_parejas(string tipo, bool sale)
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/competicion/torneos/31321", $$"""
            {"id":31321,"federacion":0,"nombre":"Open de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13","tipo":"{{tipo}}","modalidad":"ABSOLUTO",
             "categorias":[{"id":"1","nombre":"Absoluta","genero":"M","cuota":25,"comunidadClub":"Madrid"},{"id":"2","nombre":"Absoluta","genero":"F","cuota":25}]}
            """));
        var html = WebUtility.HtmlDecode((await GetAsync(web, "/torneo?id=31321")).Html);
        Assert.Contains("Open de prueba", html, StringComparison.Ordinal);
        Assert.Equal(sale, html.Contains("Absoluta (masculino): el club de la licencia tiene que ser de Madrid.", StringComparison.Ordinal));
        Assert.Equal(sale, html.Contains("Quién puede inscribirse.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_ficha_pinta_categorias_sede_documentos_y_jueces_sin_el_HTML_de_la_gestion()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (estado, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<h1 class=\"cp-ficha-t\" id=\"h-cp\">Cto. España en Silla de prueba</h1>", html, StringComparison.Ordinal);
        // La categoría sale del listado (silla), no de la modalidad de la ficha (absoluto).
        Assert.Contains("<span class=\"tag c-sil\">En silla</span>", html, StringComparison.Ordinal);
        Assert.Contains("<td>Hasta 2010</td>", html, StringComparison.Ordinal);
        // La gestión pone un límite de ranking (1 a 16), pero no se exige: no se enseña, como en la web actual.
        Assert.DoesNotContain("Puestos 1–16", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<th scope=\"col\">Ranking</th>", html, StringComparison.Ordinal);
        Assert.Contains("<td>25 €</td>", html, StringComparison.Ordinal);
        Assert.Contains("https://www.google.com/maps/search/?api=1&amp;query=40.27,-3.92", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.club.example\"", html, StringComparison.Ordinal);
        Assert.Contains("Juez de Prueba", html, StringComparison.Ordinal);
        Assert.Contains("<p>Primera línea</p>", html, StringComparison.Ordinal);
        Assert.Contains("<p>Segunda</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("alert(1)", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>alert", html, StringComparison.Ordinal);
        Assert.Contains("data-cierre=\"2026-12-02T12:00:00&#x2B;01:00\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_no_da_la_ficha_se_pinta_la_cabecera_del_listado_y_el_enlace_a_la_web_actual()
    {
        using var web = new FabricaWeb(ConCompeticion().Responde("/api/v1/competicion/torneos/31320", "{}", HttpStatusCode.InternalServerError));
        var (estado, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Cto. España en Silla de prueba", html, StringComparison.Ordinal);
        Assert.Contains("Estamos terminando de pasar esta ficha a la web nueva.", html, StringComparison.Ordinal);
        Assert.Contains("Torneos_Previo.asp?idtorneo=31320", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_menores_por_parejas_con_la_inscripcion_aqui_lleva_al_formulario_nuevo()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos().Responde("/api/v1/competicion/torneos/29912", """
            {"id":29912,"federacion":0,"nombre":"Menores de prueba","fechaInicio":"2026-12-20","fechaFin":"2026-12-22","finInscripcion":"2026-12-12T12:00:00","tipo":"PAREJAS","modalidad":"MENORES","inscripcionWeb":true}
            """));
        var (_, html) = await GetAsync(web, "/torneo?id=29912");
        Assert.Contains("href=\"inscribirse?torneo=29912\">Inscribirme</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("La inscripción se hace en la web del circuito de menores.", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("MENORES", "PAREJAS", true)]
    [InlineData("VETERANOS", "PAREJAS", false)]
    public async Task En_menores_por_parejas_la_inscripcion_va_directa_al_circuito_de_menores(string modalidad, string tipo, bool circuito)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos().Responde("/api/v1/competicion/torneos/29912", $$"""
            {"id":29912,"federacion":0,"nombre":"Menores de prueba","fechaInicio":"2026-12-20","fechaFin":"2026-12-22","finInscripcion":"2026-12-12T12:00:00","tipo":"{{tipo}}","modalidad":"{{modalidad}}"}
            """));
        var (estado, html) = await GetAsync(web, "/torneo?id=29912");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains(circuito
            ? "href=\"http://circuitomenores.padelfederacion.es/Campeonato?IdTorneo=29912\">Inscribirme</a>"
            : "href=\"https://www.padelfederacion.es/Torneos_Previo.asp?idtorneo=29912\">Inscribirme</a>", html, StringComparison.Ordinal);
        Assert.Equal(circuito, html.Contains("La inscripción se hace en la web del circuito de menores.", StringComparison.Ordinal));
        Assert.Equal(!circuito, html.Contains("Torneos_Previo.asp", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_ficha_que_agrupa_los_clasificatorios_enlaza_el_de_cada_federacion()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos().Responde("/api/v1/competicion/torneos/21708", """
            {"id":21708,"federacion":0,"nombre":"Clasificatorio territorial","fechaInicio":"2023-01-09","fechaFin":"2023-01-22","finInscripcion":"2023-01-09T12:00:00","tipo":"PAREJAS","modalidad":"MENORES",
             "clasificatorios":[{"id":21709,"federacion":1,"nombreFederacion":"MADRID","nombre":"Clasificatorio A","fechaInicio":"2023-01-20","fechaFin":"2023-01-22","ciudad":"MADRID"},
              {"id":21712,"federacion":6,"nombreFederacion":"ANDALUZA","nombre":"Clasificatorio B","fechaInicio":null,"fechaFin":null,"ciudad":null}]}
            """));
        var (_, html) = await GetAsync(web, "/torneo?id=21708");

        Assert.Contains("Clasificatorios por federación", html, StringComparison.Ordinal);
        var andalucia = html.IndexOf("<a href=\"torneo?id=21712\"><b>Andalucía</b>", StringComparison.Ordinal);
        var madrid = html.IndexOf("<a href=\"torneo?id=21709\"><b>Madrid</b>", StringComparison.Ordinal);
        Assert.True(andalucia > 0 && madrid > andalucia);

        using var otra = new FabricaWeb(ConCompeticion());
        Assert.DoesNotContain("id=\"clasificatorios\"", (await GetAsync(otra, "/torneo?id=31320")).Html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_que_no_existe_da_404()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (estado, html) = await GetAsync(web, "/torneo?idtorneo=99999");

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("No encontramos este torneo", html, StringComparison.Ordinal);
        Assert.Contains("No hay ningún torneo con el número 99999.", html, StringComparison.Ordinal);
        // La web actual se para con un error 500: no se manda allí a quien se ha equivocado de número.
        Assert.DoesNotContain("Torneos_Previo.asp", html, StringComparison.Ordinal);
        Assert.Contains("<a class=\"btn btn-red btn-sm\" href=\"campeonatos\">Todos los campeonatos</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/torneo?id=abc")]
    [InlineData("/torneo?id=")]
    [InlineData("/torneo")]
    [InlineData("/torneo?id=99999999999")]
    public async Task Sin_un_numero_de_torneo_valido_lo_dice(string ruta)
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (estado, html) = await GetAsync(web, ruta);

        Assert.Equal(HttpStatusCode.NotFound, estado);
        Assert.Contains("El enlace no lleva un número de torneo válido.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_api_falla_la_ficha_se_puede_ver_en_la_web_actual()
    {
        using var web = new FabricaWeb(new ApiFalsa().Responde("/api/v1/competicion/torneos/31320", "", HttpStatusCode.InternalServerError));
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Contains("Prueba de nuevo en unos minutos", html, StringComparison.Ordinal);
        Assert.Contains("Ver en la web actual", html, StringComparison.Ordinal);
    }

    /// <summary>Ficha del 31320 con dos categorías inscritas y el cuadro absoluto masculino ya jugado (final incluida).</summary>
    private static ApiFalsa ConDatosDelTorneo() => ConCompeticion()
        .Responde("/api/v1/competicion/torneos/31320/inscritos", """
            {"idTorneo":31320,"categorias":[
              {"categoria":"ABSOLUTA","genero":"M","nombre":null,"parejas":[
                {"idPareja":1,"jugadores":[{"nombre":"ANA PRUEBA","federacion":"MADRID","ranking":12,"puntos":null},{"nombre":"BEA PRUEBA","federacion":"ARAGÓN","ranking":null,"puntos":null}],"puntos":350},
                {"idPareja":2,"jugadores":[{"nombre":"CARLOS PRUEBA","federacion":null,"ranking":null,"puntos":null},{"nombre":"DANI PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":null}]},
              {"categoria":"ALEVÍN","genero":"F","nombre":null,"parejas":[
                {"idPareja":3,"jugadores":[{"nombre":"EVA PRUEBA","federacion":"ANDALUCÍA","ranking":3,"puntos":null},{"nombre":"FE PRUEBA","federacion":"ANDALUCÍA","ranking":4,"puntos":null}],"puntos":null}]}]}
            """)
        .Responde("/api/v1/competicion/torneos/31320/cuadros", """
            [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
              "rondas":[{"avance":1,"nombre":"Final","partidos":[
                {"idPartido":9,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                 "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                 "ganador":1,"resultado":"6/4-6/3","horario":"2026-12-13T11:30:00+01:00","lugar":"Club de prueba","pista":"2","streamingUrl":null,"incidencia":null}]}],
              "campeon":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
              "finalista":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null}},
             {"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":"Consola","titulo":"","observaciones":null,
              "rondas":[{"avance":1,"nombre":"Final","partidos":[
                {"idPartido":10,"posicion":1,"pareja1":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"],"cabezaDeSerie":null},
                 "pareja2":{"idPareja":null,"jugadores":["BYE"],"cabezaDeSerie":null},
                 "ganador":null,"resultado":null,"horario":null,"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null}]}],
              "campeon":null,"finalista":null}]
            """);

    [Fact]
    public async Task La_ficha_tiene_su_directo_con_video_marcadores_y_partidos_retransmitidos()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. España en Silla de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
                 "finInscripcion":"2026-12-01T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":true,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],
                 "videoUrl":"https://www.youtube.com/watch?v=L34o95OpQMo",
                 "marcadores":[{"idPartido":7,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=ABC123"},
                               {"idPartido":null,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=XYZ"}]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
                  "rondas":[{"avance":3,"nombre":"Cuartos","partidos":[
                    {"idPartido":5,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":5,"jugadores":["IVA PRUEBA","JUAN PRUEBA"],"cabezaDeSerie":null},
                     "ganador":1,"resultado":"6/1-6/2","horario":"2026-12-11T18:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null}]},
                  {"avance":2,"nombre":"Semifinales","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-12T10:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null},
                    {"idPartido":8,"posicion":2,"pareja1":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-12T12:00:00+01:00","lugar":"Club de prueba","pista":"2","streamingUrl":null,"streaming":false,"incidencia":null}]}],
                  "campeon":null,"finalista":null}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Contains("href=\"#directo\"><span class=\"cp-live\" aria-hidden=\"true\"></span>Directo</a>", html, StringComparison.Ordinal);
        var directo = html[html.IndexOf("id=\"directo\"", StringComparison.Ordinal)..html.IndexOf("id=\"datos\"", StringComparison.Ordinal)];
        // Carátula del vídeo que carga el reproductor sin cookies al pulsarla.
        Assert.Contains("src=\"https://i.ytimg.com/vi/L34o95OpQMo/maxresdefault.jpg\"", directo, StringComparison.Ordinal);
        Assert.Contains("data-yt=\"https://www.youtube-nocookie.com/embed/L34o95OpQMo?autoplay=1&amp;rel=0\"", directo, StringComparison.Ordinal);
        Assert.Contains("https://www.youtube.com/@FedEspPadel/live", directo, StringComparison.Ordinal);
        // Solo el partido marcado como retransmitido (VS), con su hora y pista.
        Assert.Contains("<b>Ana Prueba / Bea Prueba vs Carlos Prueba / Dani Prueba</b>", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>Eva Prueba / Fe Prueba vs", directo, StringComparison.Ordinal);
        // Marcadores: el del partido 7 con su nombre y ancla; el que no tiene partido, genérico.
        Assert.Contains("id=\"marcador-7\"", directo, StringComparison.Ordinal);
        Assert.Contains("src=\"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=ABC123\" title=\"Marcador en directo: Ana Prueba / Bea Prueba vs Carlos Prueba / Dani Prueba\"", directo, StringComparison.Ordinal);
        Assert.Contains("title=\"Marcador en directo: Partido sin identificar\"", directo, StringComparison.Ordinal);
        // En los cuadros y horarios, el partido lleva a su retransmisión y a su marcador.
        var datos = html[html.IndexOf("id=\"datos\"", StringComparison.Ordinal)..];
        Assert.Contains("class=\"cdr-tv\" href=\"#directo\" title=\"Se retransmitirá en el canal de YouTube de la FEP\"", datos, StringComparison.Ordinal);
        Assert.Contains("class=\"cdr-tv\" href=\"#directo\" title=\"Partido retransmitido en el canal de YouTube de la FEP\"", datos, StringComparison.Ordinal);
        // Programación: el 7 se está jugando (tiene marcador) y el de cuartos ya se emitió, con su resultado y la grabación.
        Assert.Contains("2 partidos retransmitidos", directo, StringComparison.Ordinal);
        Assert.Contains("class=\"dz-pill is-vivo\" href=\"#marcador-7\"", directo, StringComparison.Ordinal);
        Assert.Contains("<span class=\"dz-res\">6-1 6-2</span>", directo, StringComparison.Ordinal);
        Assert.Contains("Ver grabación", directo, StringComparison.Ordinal);
        Assert.Contains("class=\"cdr-badge cdr-badge--live\" href=\"#marcador-7\"", datos, StringComparison.Ordinal);
    }

    // Reloj de los tests: 02/12/2026 11:00.
    [Theory]
    [InlineData("abierta", "2099-12-20", "2099-12-20", "2099-12-01T12:00:00", true)]
    [InlineData("próximo", "2026-12-20", "2026-12-21", "2026-11-25T12:00:00", true)]
    [InlineData("en juego", "2026-12-01", "2026-12-06", "2026-11-25T12:00:00", true)]
    [InlineData("finalizado", "2026-11-20", "2026-11-22", "2026-11-10T12:00:00", false)]
    public async Task Las_notificaciones_salen_lo_primero_y_con_el_torneo_terminado_al_final(string caso, string inicio, string fin, string cierre, bool primero)
    {
        _ = caso;
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", $$"""
                {"id":31320,"federacion":0,"nombre":"Cto. con avisos","fechaInicio":"{{inicio}}","fechaFin":"{{fin}}",
                 "finInscripcion":"{{cierre}}","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":"Información del torneo",
                 "categorias":[{"id":"ABSOLUTA","nombre":"ABSOLUTA","genero":"M"}],"jueces":[],"documentos":[],
                 "notificaciones":"<p><strong>Cambio de horario:</strong> la final pasa a las 12:00. <a href=\"https://www.padelfederacion.es/x.pdf\">Ver horarios</a></p>"}
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var bloque = html.IndexOf("id=\"notificaciones\"", StringComparison.Ordinal);
        Assert.True(bloque > 0);
        Assert.Contains("Notificaciones</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<strong>Cambio de horario:</strong> la final pasa a las 12:00. <a href=\"https://www.padelfederacion.es/x.pdf\">Ver horarios</a>", html, StringComparison.Ordinal);
        Assert.Equal(1, System.Text.RegularExpressions.Regex.Count(html, "id=\"notificaciones\""));
        // Por jugar o en juego: lo primero (antes de las categorías, la información y los cuadros).
        // Terminado: lo último, debajo de las categorías y la información del torneo.
        var categorias = html.IndexOf("id=\"h-cat\"", StringComparison.Ordinal);
        var info = html.IndexOf("id=\"h-info\"", StringComparison.Ordinal);
        Assert.True(categorias > 0 && info > 0);
        Assert.Equal(primero, bloque < categorias);
        Assert.Equal(primero, bloque < info);
        var datos = html.IndexOf("id=\"datos\"", StringComparison.Ordinal);
        Assert.True(datos < 0 || (bloque < datos) == primero);
    }

    [Fact]
    public async Task Unas_notificaciones_vacias_del_editor_no_sacan_el_bloque()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. sin avisos","fechaInicio":"2026-11-20","fechaFin":"2026-11-22",
                 "finInscripcion":"2026-11-10T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],"notificaciones":"<p>&nbsp;</p>\n<p> </p>"}
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.DoesNotContain("id=\"notificaciones\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Por_equipos_cada_eliminatoria_abre_sus_partidos_con_las_parejas_y_los_sets()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Copa por equipos de prueba","fechaInicio":"2026-11-20","fechaFin":"2026-11-22",
                 "finInscripcion":"2026-11-10T12:00:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTO","genero":"M","nivel":1,"fase":"Final","titulo":"",
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":null,"posicion":1,"pareja1":{"idPareja":5,"jugadores":["CLUB ARRIBA"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":6,"jugadores":["CLUB ABAJO"],"cabezaDeSerie":null},
                     "ganador":1,"resultado":"2/1","horario":null,"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null,
                     "enfrentamiento":[
                       {"numero":2,"jugadores1":["EVA CINCO","FE SEIS"],"jugadores2":["GEMA SIETE","HELENA OCHO"],"ganador":2,"resultado":"3/6-4/6","incidencia":"Abandono"},
                       {"numero":3,"jugadores1":["INES NUEVE","JANA DIEZ"],"jugadores2":["KIRA ONCE","LARA DOCE"],"ganador":null,"resultado":null,"incidencia":"WO","incidencia1":"WO","incidencia2":"Ren"},
                       {"numero":1,"jugadores1":["ANA UNO","BEA DOS"],"jugadores2":["CARLA TRES","DIANA CUATRO"],"ganador":1,"resultado":"7/6-6/2","incidencia":null}]}]}],
                  "campeon":null,"finalista":null}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        // El cruce (en el cuadro y en la vista por rondas) lleva un botón que abre su panel; cada id, una sola vez.
        var ids = System.Text.RegularExpressions.Regex.Matches(html, "class=\"cdr-elim\" id=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToList();
        Assert.NotEmpty(ids);
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains($"popovertarget=\"{ids[0]}\" aria-haspopup=\"dialog\">Ver los 3 partidos</button>", html, StringComparison.Ordinal);

        var panel = html[html.IndexOf($"id=\"{ids[0]}\"", StringComparison.Ordinal)..];
        panel = panel[..panel.IndexOf("</ol>", StringComparison.Ordinal)];
        // En orden de partido, con las parejas de cada equipo, el ganador y sus sets.
        Assert.True(panel.IndexOf("Partido 1", StringComparison.Ordinal) < panel.IndexOf("Partido 2", StringComparison.Ordinal));
        Assert.Contains("Ana Uno / Bea Dos", panel, StringComparison.Ordinal);
        Assert.Contains("Gema Siete / Helena Ocho", panel, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-elim__s\"><span class=\"is-won\">7</span><span class=\"is-won\">6</span></span>", panel, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-elim__s\"><span>6</span><span>2</span></span>", panel, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-badge\">Abandono</span>", panel, StringComparison.Ordinal);
        // Si la API dice de qué equipo es cada observación, va en su línea y no se repite debajo.
        var tercero = panel[panel.IndexOf("Partido 3", StringComparison.Ordinal)..];
        Assert.True(tercero.IndexOf("<b class=\"cdr-badge\">WO</b>", StringComparison.Ordinal) < tercero.IndexOf("Kira Once", StringComparison.Ordinal));
        Assert.True(tercero.IndexOf("<b class=\"cdr-badge\">Ren</b>", StringComparison.Ordinal) > tercero.IndexOf("Kira Once", StringComparison.Ordinal));
        Assert.DoesNotContain("<span class=\"cdr-badge\">", tercero, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_el_torneo_terminado_la_seccion_dice_retransmitido_y_no_en_directo()
    {
        // Reloj de los tests: 02/12/2026. El torneo se jugó del 20 al 22 de noviembre.
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. ya jugado","fechaInicio":"2026-11-20","fechaFin":"2026-11-22",
                 "finInscripcion":"2026-11-10T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],"videoUrl":"https://www.youtube.com/watch?v=L34o95OpQMo"}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"",
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":1,"resultado":"6/3-6/4","horario":"2026-11-22T12:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null}]}],
                  "campeon":null,"finalista":null}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Contains("<a class=\"btn btn-red\" href=\"#directo\">Retransmitido</a>", html, StringComparison.Ordinal);
        Assert.Contains("</span>Retransmitido</h2>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Directo</", html, StringComparison.Ordinal);
        Assert.DoesNotContain("En directo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("@FedEspPadel/live", html, StringComparison.Ordinal);
        Assert.Contains("Emisiones anteriores", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cada_partido_lleva_a_su_retransmision_del_arbitraje_activo()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
                 "finInscripcion":"2026-12-01T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],
                 "marcadores":[{"idPartido":7,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=ABC123"}],
                 "videos":[{"idPartido":7,"url":"https://www.youtube.com/watch?v=AbCdEfGhIj1"},
                           {"idPartido":8,"url":"https://www.youtube.com/watch?v=ZyXwVuTsRq2"}]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"",
                  "rondas":[{"avance":2,"nombre":"Semifinales","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-12T10:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null},
                    {"idPartido":8,"posicion":2,"pareja1":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"],"cabezaDeSerie":null},
                     "ganador":1,"resultado":"6/3-6/4","horario":"2026-12-12T12:00:00+01:00","lugar":"Club de prueba","pista":"2","streamingUrl":null,"streaming":false,"incidencia":null}]}]}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var directo = html[html.IndexOf("id=\"directo\"", StringComparison.Ordinal)..html.IndexOf("id=\"datos\"", StringComparison.Ordinal)];
        // El reproductor sale con la retransmisión del partido que se está jugando.
        Assert.Contains("src=\"https://i.ytimg.com/vi/AbCdEfGhIj1/maxresdefault.jpg\"", directo, StringComparison.Ordinal);
        Assert.Contains("En directo · Ana Prueba / Bea Prueba vs Carlos Prueba / Dani Prueba", directo, StringComparison.Ordinal);
        // El 8 no estaba marcado VS, pero tiene vídeo: entra en la programación con su grabación, que se ve en el reproductor.
        Assert.Contains("2 partidos retransmitidos", directo, StringComparison.Ordinal);
        Assert.Contains("data-yt-play=\"https://www.youtube-nocookie.com/embed/ZyXwVuTsRq2?autoplay=1&amp;rel=0\"", directo, StringComparison.Ordinal);
        Assert.Contains("▶ Grabación", directo, StringComparison.Ordinal);
        // La card del marcador mide lo que el marcador (350 x 120) y lleva a la retransmisión de su partido.
        Assert.Contains("width=\"350\" height=\"232\"", directo, StringComparison.Ordinal);
        Assert.Contains("class=\"dz-pill is-ver dz-marcador-ver\" data-yt-play=\"https://www.youtube-nocookie.com/embed/AbCdEfGhIj1?autoplay=1&amp;rel=0\"", directo, StringComparison.Ordinal);
        // En los cuadros, el 📺 abre el vídeo exacto de cada partido.
        var datos = html[html.IndexOf("id=\"datos\"", StringComparison.Ordinal)..];
        Assert.Contains("class=\"cdr-tv\" href=\"https://www.youtube.com/watch?v=AbCdEfGhIj1\" target=\"_blank\"", datos, StringComparison.Ordinal);
        Assert.Contains("class=\"cdr-tv\" href=\"https://www.youtube.com/watch?v=ZyXwVuTsRq2\" target=\"_blank\"", datos, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_torneo_terminado_no_sale_en_directo_aunque_sus_marcadores_sigan_publicados()
    {
        // Reloj de los tests: 02/12/2026. El torneo acabó el 29/11; la gestión dejó el marcador publicado.
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Torneo pasado","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-11-20T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],
                 "marcadores":[{"idPartido":7,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=ABC123"}],
                 "videos":[{"idPartido":7,"url":"https://www.youtube.com/watch?v=AbCdEfGhIj1"}]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"",
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-11-29T10:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null}]}]}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var directo = html[html.IndexOf("id=\"directo\"", StringComparison.Ordinal)..html.IndexOf("id=\"datos\"", StringComparison.Ordinal)];
        Assert.DoesNotContain("En directo", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("En juego", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("Siguiente", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("Próximo", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("ArbitrajeCtoFep", directo, StringComparison.Ordinal);
        Assert.Contains("Ahora mismo no hay ningún marcador en directo", directo, StringComparison.Ordinal);
        // La grabación sigue disponible.
        Assert.Contains("src=\"https://i.ytimg.com/vi/AbCdEfGhIj1/maxresdefault.jpg\"", directo, StringComparison.Ordinal);
        Assert.DoesNotContain("cdr-badge--live", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_partidos_con_marcador_se_retransmiten_y_la_programacion_va_por_dias()
    {
        // El 8 no está marcado VS ni tiene vídeo, pero tiene marcador (oculto): se retransmite.
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
                 "finInscripcion":"2026-12-01T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],"marcadores":[],"videos":[],"retransmitidos":[8]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"",
                  "rondas":[{"avance":2,"nombre":"Semifinales","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-12T10:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":true,"incidencia":null},
                    {"idPartido":8,"posicion":2,"pareja1":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"],"cabezaDeSerie":null},
                     "pareja2":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-11T18:00:00+01:00","lugar":"Club de prueba","pista":"2","streamingUrl":null,"streaming":false,"incidencia":null}]}]}]
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var directo = html[html.IndexOf("id=\"directo\"", StringComparison.Ordinal)..html.IndexOf("id=\"datos\"", StringComparison.Ordinal)];
        Assert.Contains("2 partidos retransmitidos", directo, StringComparison.Ordinal);
        var viernes = directo.IndexOf("<span>Viernes 11 de diciembre</span>", StringComparison.Ordinal);
        var sabado = directo.IndexOf("<span>Sábado 12 de diciembre</span>", StringComparison.Ordinal);
        Assert.True(viernes > 0 && sabado > viernes, "los días van en orden");
        Assert.True(directo.IndexOf("<b>Eva Prueba / Fe Prueba vs", StringComparison.Ordinal) is var eva && eva > viernes && eva < sabado);
        var datos = html[html.IndexOf("id=\"datos\"", StringComparison.Ordinal)..];
        var tarjeta8 = datos[datos.IndexOf("aria-label=\"Semifinales, partido 2\"", StringComparison.Ordinal)..];
        Assert.Contains("class=\"cdr-tv\"", tarjeta8[..tarjeta8.IndexOf("</article>", StringComparison.Ordinal)], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dos_marcadores_del_mismo_partido_no_rompen_la_ficha()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. de prueba","fechaInicio":"2026-12-01","fechaFin":"2026-12-03",
                 "finInscripcion":"2026-11-20T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],
                 "marcadores":[{"idPartido":7,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=VIEJO","enJuego":true},
                               {"idPartido":7,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=NUEVO","enJuego":true}],
                 "retransmitidos":[7]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/cuadros", """
                [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":null,"titulo":"",
                  "rondas":[{"avance":1,"nombre":"Final","partidos":[
                    {"idPartido":7,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"],"cabezaDeSerie":1},
                     "pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"],"cabezaDeSerie":null},
                     "ganador":null,"resultado":null,"horario":"2026-12-02T10:00:00+01:00","lugar":"Club de prueba","pista":"Central","streamingUrl":null,"streaming":false,"incidencia":null}]}]}]
                """);
        using var web = new FabricaWeb(api);
        var (codigo, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Equal(HttpStatusCode.OK, codigo);
        Assert.Contains("ArbitrajeCtoFep.asp?Id=NUEVO", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ArbitrajeCtoFep.asp?Id=VIEJO", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Un_marcador_que_la_api_no_da_en_juego_no_sale()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Torneo en curso","fechaInicio":"2026-12-01","fechaFin":"2026-12-03",
                 "finInscripcion":"2026-11-20T12:00:00","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "categorias":[],"jueces":[],"documentos":[],
                 "marcadores":[{"idPartido":null,"url":"https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=AYER","enJuego":false}]}
                """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.DoesNotContain("ArbitrajeCtoFep.asp?Id=AYER", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_marcadores_ni_video_ni_retransmisiones_no_hay_directo()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo());
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.DoesNotContain("id=\"directo\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"#directo\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_ficha_pinta_inscritos_cuadros_horarios_y_resultados_filtrables_por_categoria()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo());
        await GetAsync(web, "/torneo?id=31320&handler=inscritos"); // con los inscritos ya en caché (ver el test de la carga aparte)
        var (estado, html) = await GetAsync(web, "/torneo?id=31320");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("href=\"#datos\">Inscritos, cuadros y resultados</a>", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"cp-datos cdr\" id=\"datos\" data-filtrable>", html, StringComparison.Ordinal);
        // Un chip por categoría, con su número de parejas.
        Assert.Contains("data-f-cat=\"absoluta-m\" aria-pressed=\"false\">Absoluta masculina<span class=\"n\">2</span>", html, StringComparison.Ordinal);
        Assert.Contains("data-f-cat=\"alevin-f\" aria-pressed=\"false\">Alevín femenina<span class=\"n\">1</span>", html, StringComparison.Ordinal);
        // Cuadro (diseño de web-fep-002): campeones, sets por pareja con el set ganado marcado y columna de campeones.
        Assert.Contains("id=\"cuadros\"", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"cdr-champion__name\">Ana Prueba / Bea Prueba</p>", html, StringComparison.Ordinal);
        Assert.Contains("Final ante Carlos Prueba / Dani Prueba", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-team__name cdr-team__name--pair\" title=\"Ana Prueba / Bea Prueba\"><span>Ana Prueba</span><span>Bea Prueba</span></span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"is-won\">6</span><span class=\"is-won\">6</span>", html, StringComparison.Ordinal);
        Assert.Contains("<span>4</span><span>3</span>", html, StringComparison.Ordinal);
        Assert.Contains("data-k=\"ana prueba / bea prueba\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Cabeza de serie 1\">1</span>", html, StringComparison.Ordinal);
        Assert.Contains("cdr-col cdr-col--final", html, StringComparison.Ordinal);
        Assert.Contains("is-champ-in", html, StringComparison.Ordinal);
        // Horario por día, una fila por partido: hora, cuadro y ronda, parejas con el marcador entre medias y la pista.
        Assert.Contains("id=\"horarios\"", html, StringComparison.Ordinal);
        Assert.Contains("Domingo 13 de diciembre", html, StringComparison.Ordinal);
        Assert.Contains("<b class=\"cdr-fila__h\">11:30</b>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-fila__s\">6-4 6-3</span>", html, StringComparison.Ordinal);
        Assert.Contains("Club de prueba · Pista 2", html, StringComparison.Ordinal);
        Assert.DoesNotContain("cdr-match__ctx", html, StringComparison.Ordinal);
        // Días y cuadros plegables, con su resumen y el botón «Ver»; ya jugado todo, ninguno sale abierto.
        Assert.Contains("<details class=\"cdr-plega\" data-grupo>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<details class=\"cdr-plega\" data-grupo open", html, StringComparison.Ordinal);
        Assert.Matches("<b>Domingo 13 de diciembre</b>\\s*<small><span data-grupo-n>1</span> partido · 11:30</small>", html);
        Assert.Contains("<span class=\"cdr-plega__btn\" aria-hidden=\"true\"></span>", html, StringComparison.Ordinal);
        // Cuadro de honor (sin la lista repetida de partidos jugados ni las cabezas de serie); inscritos con federación y ranking.
        Assert.Contains("id=\"resultados\"", html, StringComparison.Ordinal);
        Assert.Contains("<b>Ana Prueba / Bea Prueba</b><span>Final ante Carlos Prueba / Dani Prueba</span>", html, StringComparison.Ordinal);
        Assert.Contains("id=\"h-honor\"><span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Partidos jugados", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Cabezas de serie", html, StringComparison.Ordinal);
        // El horario de cada enfrentamiento sale en el cuadro, también si ya se ha jugado.
        Assert.Contains("</svg>dom 13 dic · 11:30 · Club de prueba · Pista 2</span>", html, StringComparison.Ordinal);
        Assert.Contains("id=\"inscritos\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-insc__j\">Ana Prueba</span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-jug__cat\">12º</span>", html, StringComparison.Ordinal);
        Assert.Contains("<small class=\"cdr-par__fed\">Madrid</small>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("se consultan, de momento, en la web actual", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_selector_cambia_de_cuadro_y_los_huecos_libres_salen_como_exentos()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo());
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        // Dos cuadros de la misma categoría: el selector «Cuadro» enlaza el de consolación; se enseña el primero.
        Assert.Contains("aria-label=\"Cuadro\"", html, StringComparison.Ordinal);
        var consola = System.Text.RegularExpressions.Regex.Match(html, "href=\"torneo\\?id=31320&amp;cuadro=([a-z0-9-]+)#cuadros\" aria-current=\"[^\"]*\">[^<]*Consolaci");
        Assert.False(consola.Success); // el de consolación no es el elegido
        var enlace = System.Text.RegularExpressions.Regex.Match(html, "class=\"cdr-chip\" href=\"torneo\\?id=31320&amp;cuadro=([a-z0-9-]+)#cuadros\">[^<]*Consolaci");
        Assert.True(enlace.Success, "falta el enlace al cuadro de consolación");
        Assert.DoesNotContain("Gil Prueba", html, StringComparison.Ordinal);

        var (_, otro) = await GetAsync(web, $"/torneo?id=31320&cuadro={enlace.Groups[1].Value}");
        Assert.Contains("Gil Prueba", otro, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-team__tbd\">Exento</span>", otro, StringComparison.Ordinal);
        Assert.Contains("is-bye", otro, StringComparison.Ordinal);
        Assert.DoesNotContain("BYE", otro, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_coach_salen_al_final_de_los_inscritos_en_dos_columnas_y_con_su_acceso_en_el_menu()
    {
        var api = ConDatosDelTorneo().Responde("/api/v1/competicion/torneos/31320/inscritos", """
            {"idTorneo":31320,"categorias":[
              {"categoria":"ABSOLUTA","genero":"M","nombre":null,"parejas":[
                {"idPareja":1,"jugadores":[{"nombre":"ANA PRUEBA","federacion":"MADRID","ranking":null,"puntos":null},{"nombre":"BEA PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":350}]}],
             "coaches":[{"nombre":"ÁLVARO COACH PRUEBA","aceptaClausulas":true},{"nombre":"ZOE TÉCNICA PRUEBA","aceptaClausulas":false,"insc":9002},{"nombre":" ","aceptaClausulas":true}]}
            """);
        using var web = new FabricaWeb(api);
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=2");

        var coach = seccion.IndexOf("<div class=\"cdr-coach\" id=\"coach\" data-coach data-coach-n=\"2\">", StringComparison.Ordinal);
        Assert.True(coach > seccion.IndexOf("Ana Prueba", StringComparison.Ordinal), "los coach van después de las parejas");
        var bloque = seccion[coach..];
        bloque = bloque[..bloque.IndexOf("cdr-coach__nota", StringComparison.Ordinal)];
        Assert.Contains("Coach <small>2</small>", bloque, StringComparison.Ordinal);
        // Resumen con su barra y el filtro por estado de las cláusulas.
        Assert.Contains("<b>1</b> de 2 han aceptado las cláusulas", bloque, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"50 % han aceptado las cláusulas\"><i style=\"width:50%\"></i>", bloque, StringComparison.Ordinal);
        Assert.Contains("data-coach-f=\"ok\" aria-pressed=\"false\">Aceptadas <span>1</span>", bloque, StringComparison.Ordinal);
        Assert.Contains("data-coach-f=\"pend\" aria-pressed=\"false\">Pendientes <span>1</span>", bloque, StringComparison.Ordinal);
        // Tabla en dos columnas (Nº · Coach · Cláusulas), una con cada coach.
        Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(bloque, "<table class=\"cdr-table cdr-coach__t\">").Count);
        Assert.Matches(@"<tr data-coach-fila data-est=""ok"" data-q=""Álvaro Coach Prueba"">\s*<td class=""cdr-coach__n"">1</td>[\s\S]*?<span class=""cdr-coach__nom"">Álvaro Coach Prueba</span>[\s\S]*?✓ Aceptadas", bloque);
        // Quien no las ha aceptado, mientras se puede firmar, enlaza su firma (con la clave de su licencia de técnico).
        Assert.Matches(@"<tr data-coach-fila data-est=""pend"" data-q=""Zoe Técnica Prueba"">\s*<td class=""cdr-coach__n"">2</td>[\s\S]*?href=""firmar-responsable\?rol=coach-pareja&amp;insc=9002"" aria-label=""Aceptar las cláusulas de Zoe Técnica Prueba"">Firmar</a>", bloque);
        // No entran en el filtro ni en el buscador de inscritos.
        Assert.DoesNotContain("data-item", bloque, StringComparison.Ordinal);

        // Con los inscritos ya cargados, el menú de cuadros, horarios e inscritos lleva su acceso «Coach».
        var (_, ficha) = await GetAsync(web, "/torneo?id=31320");
        var menu = ficha[ficha.IndexOf("<nav class=\"cp-subnav\"", StringComparison.Ordinal)..];
        menu = menu[..menu.IndexOf("</nav>", StringComparison.Ordinal)];
        Assert.Contains("<a href=\"#inscritos\">Inscritos <span class=\"n\">1</span></a>", menu, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#coach\">Coach <span class=\"n\">2</span></a>", menu, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_la_API_aun_no_da_inscritos_ni_cuadros_la_ficha_enlaza_a_la_web_actual()
    {
        using var web = new FabricaWeb(ConCompeticion());
        // Primera visita: los inscritos aún se están pidiendo; la sección aparte enlaza a la web actual.
        var (_, primera) = await GetAsync(web, "/torneo?id=31320");
        Assert.Contains("Cargando el listado de inscritos", primera, StringComparison.Ordinal);
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=2");
        Assert.Contains("Ver los inscritos en la web actual", seccion, StringComparison.Ordinal);

        // Ya sabido que la API no da ni inscritos ni cuadros: la ficha lo dice y enlaza la web actual.
        var (_, html) = await GetAsync(web, "/torneo?id=31320");
        Assert.Contains("se consultan, de momento, en la web actual", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-filtrable", html, StringComparison.Ordinal);
    }

    /// <summary>Un cuadro con un partido: el torneo ya está sorteado (la FEP lo sortea en SFEP tras el cierre).</summary>
    private const string Sorteo = """
        [{"categoria":"ABSOLUTO","genero":"M","nivel":1,"fase":null,"titulo":"","observaciones":null,
          "rondas":[{"avance":1,"nombre":"Final","partidos":[
            {"idPartido":9,"posicion":1,"pareja1":{"idPareja":555,"jugadores":["ANA FIRMADA","LUIS SINFIRMAR"],"cabezaDeSerie":null},
             "pareja2":{"idPareja":null,"jugadores":["BYE"],"cabezaDeSerie":null},
             "ganador":null,"resultado":null,"horario":null,"lugar":null,"pista":null,"streamingUrl":null,"incidencia":null}]}],
          "campeon":null,"finalista":null}]
        """;

    [Theory]
    [InlineData("2026-07-31T23:45:00", "2027-01-27", true, true, true)]    // cerrada y sorteada: firmar o certificado, como Camp_Equipos_Integrantes.asp
    [InlineData("2026-07-31T23:45:00", "2027-01-27", false, true, false)]  // cerrada sin sortear: firmar sí, certificado aún no
    [InlineData("2026-12-31T23:45:00", "2027-01-27", false, false, false)]  // abierta (el reloj de las pruebas es el 02/12/2026): todavía nada
    [InlineData("2026-11-30T23:45:00", "2026-12-03", true, false, true)]   // empieza mañana: la firma cerró hoy a las 00:00 (24 h antes)
    public async Task Con_la_inscripcion_cerrada_cada_integrante_enlaza_su_certificado_o_la_firma_de_las_autorizaciones(
        string cierre, string inicio, bool conCertificado, bool conFirmar, bool sorteado)
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28854", $$"""
                {"id":28854,"federacion":0,"nombre":"Copa de prueba por equipos","fechaInicio":"{{inicio}}","fechaFin":"2027-01-29",
                 "finInscripcion":"{{cierre}}","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"VETERANOS",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/equipos", """
                {"idTorneo":28854,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                    {"id":1,"nombre":"Equipo de prueba","club":null,"comunidad":null,"puntos":10,"jugadores":[
                      {"nombre":"ANA FIRMADA","federacion":null,"ranking":null,"puntos":0,"idInscripcion":2295043,"firmado":true},
                      {"nombre":"LUIS SINFIRMAR","federacion":null,"ranking":null,"puntos":0,"idInscripcion":2295044,"firmado":false},
                      {"nombre":"OSCAR SINNUMERO","federacion":null,"ranking":null,"puntos":0}]}]}]}
                """);
        if (sorteado)
        {
            api.Responde("/api/v1/competicion/torneos/28854/cuadros", Sorteo);
        }
        using var web = new FabricaWeb(api);
        _ = await GetAsync(web, "/torneo?id=28854");
        var (_, seccion) = await GetAsync(web, "/torneo?id=28854&handler=inscritos&n=2");

        const string certificado = "<a class=\"cdr-jug__btn\" href=\"certificado?id=2295043\" aria-label=\"Certificado de participación de Ana Firmada\">Certificado</a>";
        const string firmar = "href=\"firmar-autorizaciones?id=2295044\"";
        Assert.Equal(conCertificado, seccion.Contains(certificado, StringComparison.Ordinal));
        Assert.Equal(conFirmar, seccion.Contains(firmar, StringComparison.Ordinal));
        Assert.DoesNotContain("certificado?id=2295044", seccion, StringComparison.Ordinal);   // sin firmar, no hay certificado
        Assert.Contains("<span>Oscar Sinnumero</span></td>", seccion, StringComparison.Ordinal);
        // Con la inscripción cerrada, la tabla lleva la columna de autorizaciones (sin número, sin enlaces: «—») y el resumen.
        var cerrada = !cierre.StartsWith("2026-12-31", StringComparison.Ordinal);
        Assert.Equal(cerrada, seccion.Contains("<th scope=\"col\">Autorizaciones</th>", StringComparison.Ordinal));
        Assert.Equal(cerrada, seccion.Contains("<span class=\"cdr-insc__res\"> · 1 de 2 han firmado</span>", StringComparison.Ordinal));
        Assert.Equal(cerrada, seccion.Contains("<span class=\"cdr-jug__est cdr-jug__est--ok\">✓ Firmadas</span>", StringComparison.Ordinal));
        Assert.Equal(cerrada, seccion.Contains("<td class=\"cdr-jug__aut\" data-l=\"Autorizaciones\">—</td>", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("2026-07-31T23:45:00", "2027-01-27", true, true, true)]    // cerrada y sorteada: certificado de quien firmó, «Firmar» de quien no
    [InlineData("2026-07-31T23:45:00", "2027-01-27", false, true, false)]  // cerrada sin sortear: aún sin certificado
    [InlineData("2026-12-31T23:45:00", "2027-01-27", false, false, false)]  // abierta: todavía nada
    [InlineData("2026-11-30T23:45:00", "2026-12-03", true, false, true)]   // empieza mañana: ya no se puede firmar
    [InlineData("2026-11-30T23:45:00", "2026-12-03", false, false, true, " (cancelado)")]   // cancelado: sin certificado aunque se sorteara
    public async Task En_parejas_cada_jugador_enlaza_su_certificado_o_la_firma_de_las_clausulas(
        string cierre, string inicio, bool conCertificado, bool conFirmar, bool sorteado, string aviso = "")
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31321", $$"""
                {"id":31321,"federacion":0,"nombre":"Cto. de prueba por parejas{{aviso}}","fechaInicio":"{{inicio}}","fechaFin":"2027-01-29",
                 "finInscripcion":"{{cierre}}","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/31321/inscritos", """
                {"idTorneo":31321,"categorias":[
                  {"categoria":"ABSOLUTO","genero":"M","nombre":null,"parejas":[
                    {"idPareja":555,"jugadores":[{"nombre":"ANA FIRMADA","federacion":null,"ranking":null,"puntos":null,"firmado":true},
                                                 {"nombre":"LUIS SINFIRMAR","federacion":null,"ranking":null,"puntos":null,"firmado":false}],"puntos":10}]}]}
                """);
        if (sorteado)
        {
            api.Responde("/api/v1/competicion/torneos/31321/cuadros", Sorteo);
        }
        using var web = new FabricaWeb(api);
        _ = await GetAsync(web, "/torneo?id=31321");
        var (_, seccion) = await GetAsync(web, "/torneo?id=31321&handler=inscritos&n=2");

        const string certificado = "<a class=\"cdr-jug__btn\" href=\"certificado?pareja=555&amp;torneo=31321\" aria-label=\"Certificado de participación de Ana Firmada\">Certificado</a>";
        const string firmar = "href=\"firmar-autorizaciones?pareja=555&amp;torneo=31321\" aria-label=\"Firmar las autorizaciones de Luis Sinfirmar\"";
        Assert.Equal(conCertificado, seccion.Contains(certificado, StringComparison.Ordinal));
        Assert.Equal(conFirmar, seccion.Contains(firmar, StringComparison.Ordinal));
        Assert.DoesNotContain("Certificado de participación de Luis", seccion, StringComparison.Ordinal);
        // Con la inscripción abierta, la pareja se puede eliminar (con su código de inscripción).
        Assert.Equal(cierre.StartsWith("2026-12-31", StringComparison.Ordinal),
            seccion.Contains("href=\"eliminar-inscripcion?pareja=555\" aria-label=\"Eliminar o modificar la inscripción de Ana Firmada y Luis Sinfirmar\"", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("2026-12-31T23:45:00", true)]
    [InlineData("2026-07-31T23:45:00", false)]   // cerrada: ya no se paga
    public async Task Las_parejas_de_un_premium_de_menores_sin_pagar_salen_en_los_inscritos(string cierre, bool salen)
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31321", $$"""
                {"id":31321,"federacion":0,"nombre":"TyC Premium de prueba","fechaInicio":"2027-01-27","fechaFin":"2027-01-29",
                 "finInscripcion":"{{cierre}}","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"MENORES",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/31321/inscritos", """{"idTorneo":31321,"categorias":[]}""")
            .Responde("/api/v1/competicion/inscripciones/parejas/torneos/31321/pendientes", """
                [{"idInscripcion":61,"categoria":"Alevín masculina","jugadores":["HUGO PRUEBA","IVAN PRUEBA"],"plaza":"TYC","importe":38,"llamar":false},
                 {"idInscripcion":62,"categoria":"Infantil femenina","jugadores":["JULIA PRUEBA","EVA PRUEBA"],"plaza":null,"importe":38,"llamar":true}]
                """);
        using var web = new FabricaWeb(api);
        _ = await GetAsync(web, "/torneo?id=31321");
        var (_, seccion) = await GetAsync(web, "/torneo?id=31321&handler=inscritos&n=2");

        Assert.Equal(salen, seccion.Contains("Pendientes de pago <small>2</small>", StringComparison.Ordinal));
        Assert.Equal(salen, seccion.Contains("href=\"pagar-inscripcion?torneo=31321&amp;pareja=61\" aria-label=\"Pagar la inscripción de Hugo Prueba y Ivan Prueba\"", StringComparison.Ordinal));
        Assert.Equal(salen, seccion.Contains("Llama a la FEP", StringComparison.Ordinal));
        Assert.DoesNotContain("pareja=62", seccion, StringComparison.Ordinal);   // a esa hay que llamar
    }

    [Theory]
    [InlineData("2026-12-31T23:45:00", true)]
    [InlineData("2026-07-31T23:45:00", false)]   // cerrada: solo quedan las pagadas, como en Camp_Parejas_Copa_Inscritos.asp
    public async Task Las_parejas_de_la_Copa_sin_pagar_salen_en_los_inscritos_con_su_federacion(string cierre, bool salen)
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/31322", $$"""
                {"id":31322,"federacion":0,"nombre":"Copa de prueba","fechaInicio":"2027-01-27","fechaFin":"2027-01-29",
                 "finInscripcion":"{{cierre}}","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[],"inscripcionWeb":true,"copaParejas":true}
                """)
            .Responde("/api/v1/competicion/torneos/31322/inscritos", """{"idTorneo":31322,"categorias":[]}""")
            .Responde("/api/v1/competicion/inscripciones/parejas/torneos/31322/pendientes", """
                [{"idInscripcion":71,"categoria":"Absoluta masculina","jugadores":["HUGO PRUEBA","IVAN PRUEBA"],"plaza":null,"importe":44,"llamar":false,"federacion":"FEDERACION DE PRUEBA"}]
                """);
        using var web = new FabricaWeb(api);
        var (_, ficha) = await GetAsync(web, "/torneo?id=31322");
        Assert.Equal(salen, ficha.Contains("podéis pagar desde <a class=\"cp-link\" href=\"#inscritos\">", StringComparison.Ordinal));
        Assert.Contains("id=\"inscritos\"", ficha, StringComparison.Ordinal);
        var (_, seccion) = await GetAsync(web, "/torneo?id=31322&handler=inscritos&n=2");

        Assert.Equal(salen, seccion.Contains("A estas parejas las ha inscrito su federación", StringComparison.Ordinal));
        Assert.Equal(salen, seccion.Contains("La inscribe: FEDERACION DE PRUEBA", StringComparison.Ordinal));
        Assert.Equal(salen, seccion.Contains("href=\"pagar-inscripcion?torneo=31322&amp;pareja=71\"", StringComparison.Ordinal));
        Assert.Equal(salen, seccion.Contains("ninguna pareja con la inscripción pagada", StringComparison.Ordinal));
        Assert.DoesNotContain("tienen plaza", seccion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_por_equipos_cada_equipo_lleva_sus_coach_y_hay_acceso_y_tabla_de_coach()
    {
        // Como Camp_Equipos_Integrantes.asp: los coach de cada equipo con licencia del año, registro de técnicos y firma.
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28855", """
                {"id":28855,"federacion":0,"nombre":"Campeonato de prueba por equipos","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-07-31T23:45:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28855/equipos", """
                {"idTorneo":28855,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                    {"id":1,"nombre":"CLUB UNO","club":"Club Uno","comunidad":null,"puntos":10,
                     "jugadores":[{"nombre":"ANA PRUEBA","federacion":null,"ranking":null,"puntos":5}],
                     "coaches":[{"nombre":"LUISA COACH","licenciaAlDia":true,"registroTecnicos":true,"firmado":true},
                                {"nombre":"PEPE SINREGISTRO","licenciaAlDia":true,"registroTecnicos":false,"firmado":false}]},
                    {"id":2,"nombre":"CLUB DOS","club":"Club Dos","comunidad":null,"puntos":5,
                     "jugadores":[{"nombre":"LUIS EJEMPLO","federacion":null,"ranking":null,"puntos":1}],"coaches":[]}]}]}
                """);
        using var web = new FabricaWeb(api);

        var (estado, seccion) = await GetAsync(web, "/torneo?id=28855&handler=inscritos&n=2");
        Assert.Equal(HttpStatusCode.OK, estado);
        // En el equipo: el número en el resumen y su tabla, con ✓ y ✗.
        Assert.Contains("<summary>Integrantes (1)<span class=\"cdr-insc__res\"> · 2 coach</span></summary>", seccion, StringComparison.Ordinal);
        Assert.Contains("<caption class=\"cdr-eqcoach__tit\">Coach <small>2</small></caption>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span>Luisa Coach</span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-eqcoach__c\" data-l=\"Registro de técnicos\"><span class=\"cdr-jug__est cdr-jug__est--no\">✗ No</span></td>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-eqcoach__c\" data-l=\"Autorizaciones\"><span class=\"cdr-jug__est cdr-jug__est--ok\">✓ Firmadas</span></td>", seccion, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(seccion, "cdr-eqcoach__tit"));   // el que no tiene coach, sin tabla
        // La tabla de coach de todo el torneo: con su equipo, si han firmado y el aviso si no pueden ejercer.
        Assert.Contains("id=\"coach\" data-coach data-coach-n=\"2\"", seccion, StringComparison.Ordinal);
        Assert.Contains("<b>1</b> de 2 han firmado las autorizaciones", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-coach__nom\">Luisa Coach<small class=\"cdr-coach__eq\">CLUB UNO</small></span>", seccion, StringComparison.Ordinal);
        Assert.Contains("Pepe Sinregistro<small class=\"cdr-coach__eq\">CLUB UNO</small><small class=\"cdr-coach__aviso\"", seccion, StringComparison.Ordinal);
        Assert.Contains("Salen los coach que ha inscrito cada equipo.", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("han aceptado las cláusulas", seccion, StringComparison.Ordinal);

        // Ya en caché: el acceso «Coach» en el menú de cuadros, horarios e inscritos.
        var (_, ficha) = await GetAsync(web, "/torneo?id=28855");
        Assert.Contains("<a href=\"#coach\">Coach <span class=\"n\">2</span></a>", ficha, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_torneo_por_equipos_los_inscritos_son_los_equipos_por_categoria_con_comunidad_e_integrantes()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28854", """
                {"id":28854,"federacion":0,"nombre":"Copa de prueba por equipos","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-07-31T23:45:00","finInscripcionJugadores":null,"tipo":"EQUIPOS","modalidad":"VETERANOS",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28854/equipos", """
                {"idTorneo":28854,"grupos":[
                  {"genero":"M","categoria":"Primera categoría","nombre":"Masculino · Primera categoría","equipos":[
                    {"id":1,"nombre":"CLUB DE PRUEBA . SHOT","club":"Club Internacional","comunidad":"MADRID","puntos":236,"capitan":"CAPITANA DE PRUEBA",
                     "jugadores":[{"nombre":"ANA PRUEBA","federacion":"MAD","ranking":null,"puntos":3770,"licencia":123456,"categoria":"CAT35"}]},
                    {"id":2,"nombre":"PADEL EJEMPLO","club":"Padel Ejemplo","comunidad":"BALEARES","puntos":0,
                     "jugadores":[{"nombre":"LUIS EJEMPLO","federacion":"EJEMPLO","ranking":null,"puntos":0}]}]},
                  {"genero":"F","categoria":"Primera categoría","nombre":"Femenino · Primera categoría","equipos":[
                    {"id":3,"nombre":"Femenino Uno","club":null,"comunidad":null,"puntos":5,"jugadores":[]}]}]}
                """);
        using var web = new FabricaWeb(api);

        var (_, ficha) = await GetAsync(web, "/torneo?id=28854");
        Assert.Contains("Cargando el listado de inscritos", ficha, StringComparison.Ordinal);
        // Con la inscripción cerrada, sin el botón «Clubes preinscritos».
        Assert.DoesNotContain("clubes-preinscritos?torneo=28854", ficha, StringComparison.Ordinal);

        var (estado, seccion) = await GetAsync(web, "/torneo?id=28854&handler=inscritos&n=2");
        Assert.Equal(HttpStatusCode.OK, estado);
        // Sin plazo de inscripción de equipos abierto, los equipos no se pueden eliminar.
        Assert.DoesNotContain("eliminar-equipo", seccion, StringComparison.Ordinal);
        Assert.Contains("Masculino · Primera categoría <small data-grupo-n>2</small>", seccion, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\">Comunidad</th>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-insc__com\">MADRID</td>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-insc__com\">—</td>", seccion, StringComparison.Ordinal);
        Assert.Contains("CLUB DE PRUEBA . SHOT<small>Club Internacional</small>", seccion, StringComparison.Ordinal);
        Assert.Contains("<summary>Integrantes (1)</summary>", seccion, StringComparison.Ordinal);
        // Cada integrante con sus puntos (como en la web actual); la federación no se repite si es la del equipo.
        // En una tabla: iniciales, nombre y federación, licencia, categoría y puntos con su barra.
        Assert.Contains("<th scope=\"col\" class=\"cdr-jug__nom\">Jugador/a</th><th scope=\"col\">Licencia</th><th scope=\"col\">Categoría</th>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-jug__av\" aria-hidden=\"true\">AP</span><span>Ana Prueba<small>Mad</small></span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-jug__lic\" data-l=\"Licencia\">123456</td>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-jug__cat\">CAT35</span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<b class=\"cdr-insc__pts\" title=\"Puntos\">3.770</b><span class=\"cdr-jug__bar\" aria-hidden=\"true\"><i style=\"width:100%\"></i></span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span>Luis Ejemplo</span></td>", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("Autorizaciones</th>", seccion, StringComparison.Ordinal);   // sin números de inscripción
        // El club no se repite si ya va en el nombre del equipo.
        Assert.Contains("<span class=\"cdr-insc__j\">PADEL EJEMPLO</span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<td class=\"cdr-table__pts\">236</td>", seccion, StringComparison.Ordinal);
        // Sin pedir las parejas: el torneo es por equipos.
        Assert.DoesNotContain("Pareja</th>", seccion, StringComparison.Ordinal);
        // Filtro propio: desplegable con cada género y categoría (y su número) y buscador de equipo, club o jugador/a.
        Assert.Contains("data-insc=\"equipos\"", seccion, StringComparison.Ordinal);
        Assert.Contains("<option value=\"\">Todas las categorías (3)</option>", seccion, StringComparison.Ordinal);
        Assert.Matches("<option value=\"[^\"]+\">Masculino · Primera categoría \\(2\\)</option>", seccion);
        Assert.Contains("placeholder=\"Buscar equipo, club o jugador/a\"", seccion, StringComparison.Ordinal);

        // Ya en caché: dentro de la ficha, con el número de equipos en el acceso.
        var (_, despues) = await GetAsync(web, "/torneo?id=28854");
        Assert.DoesNotContain("Cargando el listado de inscritos", despues, StringComparison.Ordinal);
        Assert.Contains("<a href=\"#inscritos\">Inscritos <span class=\"n\">3</span></a>", despues, StringComparison.Ordinal);
        // Y sin «data-cargar» (ni vacío): el script pediría la propia página y cambiaría la sección por otra.
        Assert.DoesNotContain("data-cargar", despues, StringComparison.Ordinal);

        // Orden por puntos y descarga en Excel de lo elegido.
        Assert.Contains("<select data-insc-orden>", seccion, StringComparison.Ordinal);
        Assert.Contains("data-pts=\"236\"", seccion, StringComparison.Ordinal);
        // Plazo de inscripción ya cerrado: por defecto, por puntos (y así se descarga).
        Assert.Contains("<option value=\"desc\" selected=\"selected\">Puntos: de mayor a menor</option>", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?handler=excel&amp;id=28854&amp;orden=desc\"", seccion, StringComparison.Ordinal);
        var clave = System.Text.RegularExpressions.Regex.Match(seccion, "<option value=\"([^\"]+)\">Masculino · Primera categoría").Groups[1].Value;

        using var cliente = web.CreateClient();
        var xls = await cliente.GetAsync(new Uri($"/torneo?handler=excel&id=28854&cat={clave}&orden=asc", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, xls.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xls.Content.Headers.ContentType?.MediaType);
        Assert.EndsWith(".xlsx", xls.Content.Headers.ContentDisposition?.FileNameStar ?? xls.Content.Headers.ContentDisposition?.FileName?.Trim('"'), StringComparison.Ordinal);
        using var zip = new System.IO.Compression.ZipArchive(await xls.Content.ReadAsStreamAsync());
        using var lector = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var hoja = await lector.ReadToEndAsync();
        // Como la maqueta de la federación: recuadro con el logo (C2:G9), título, categoría y, de cada equipo, capitán/a y
        // la tabla Num, Licencia, Jugador/a, Categoría (la «Cat Fecha» de la web actual, porque hay jugadores con ella) y
        // Puntos desde la columna C.
        foreach (var texto in new[]
        {
            "<mergeCell ref=\"C2:G9\"/>", "<mergeCell ref=\"C10:G10\"/>", "<mergeCell ref=\"C12:H12\"/>", "<drawing r:id=\"rId1\"/>",
            "Capitán/a: CAPITANA DE PRUEBA", ">Num<", ">Licencia<", ">Jugador/a<", ">Categoría<", ">CAT35<", ">Puntos equipo<", "Ana Prueba", "<v>123456</v>", "<v>3770</v>",
        })
        {
            Assert.Contains(texto, hoja, StringComparison.Ordinal);
        }
        Assert.NotNull(zip.GetEntry("xl/media/image1.png"));
        // Solo la categoría elegida, de menos a más puntos (Padel Ejemplo, 0, antes que el de 236).
        Assert.DoesNotContain("Femenino Uno", hoja, StringComparison.Ordinal);
        Assert.True(hoja.IndexOf("PADEL EJEMPLO", StringComparison.Ordinal) < hoja.IndexOf("CLUB DE PRUEBA", StringComparison.Ordinal));

        var (noHay, _) = await GetAsync(web, "/torneo?handler=excel&id=28854&cat=no-existe");
        Assert.Equal(HttpStatusCode.NotFound, noHay);
    }

    [Fact]
    public async Task Un_torneo_por_parejas_con_fecha_de_inscripcion_de_jugadores_no_oculta_sus_inscritos()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28856", """
                {"id":28856,"federacion":0,"nombre":"Open de prueba por parejas","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-07-31T23:45:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28856/inscritos", """
                {"idTorneo":28856,"categorias":[
                  {"categoria":"ABSOLUTO","genero":"M","nombre":null,"parejas":[
                    {"idPareja":556,"jugadores":[{"nombre":"ANA PAREJA","federacion":null,"ranking":null,"puntos":null,"firmado":false},
                                                 {"nombre":"LUIS PAREJA","federacion":null,"ranking":null,"puntos":null,"firmado":false}],"puntos":10}]}]}
                """);
        using var web = new FabricaWeb(api);

        var (_, seccion) = await GetAsync(web, "/torneo?id=28856&handler=inscritos&n=2");
        Assert.DoesNotContain("¿Qué deseas hacer?", seccion, StringComparison.Ordinal);
        Assert.Contains("data-insc=\"parejas\"", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-insc__j\">Ana Pareja</span>", seccion, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"CLUBES\"", "\"2099-07-31T14:00:00\"", true, false)]
    [InlineData("\"CLUBES\"", "\"2020-07-31T14:00:00\"", false, true)]   // plazo terminado: no se ofrece y se dice cuándo acabó
    [InlineData("\"CLUBES\"", "null", false, false)]
    [InlineData("\"AUTONOMICA\"", "null", false, false)]                 // a las federaciones las da de alta la FEP
    [InlineData("null", "null", true, false)]                            // API anterior, que no lo dice
    public async Task Que_deseas_hacer_solo_ofrece_preinscribir_el_club_por_clubes_y_en_plazo(string clase, string fin, bool ofrece, bool avisa)
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28857", $$"""
                {"id":28857,"federacion":0,"nombre":"Campeonato de prueba por equipos","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-07-31T14:00:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[],"claseEquipos":{{clase}},"finPreinscripcionClub":{{fin}}}
                """)
            .Responde("/api/v1/competicion/torneos/28857/equipos", """
                {"idTorneo":28857,"grupos":[{"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                  {"id":742,"nombre":"Club Ejemplo - Equipo 1","club":"Club Ejemplo","comunidad":null,"puntos":0,"jugadores":[]}]}]}
                """);
        using var web = new FabricaWeb(api);

        foreach (var ruta in new[] { "/torneo?id=28857&handler=inscritos&n=2", "/torneo?id=28857" })   // la sección suelta y dentro de la ficha
        {
            var (_, html) = await GetAsync(web, ruta);

            Assert.Contains("¿Qué deseas hacer?", html, StringComparison.Ordinal);
            Assert.Equal(ofrece, html.Contains("href=\"preinscribir-club?torneo=28857\"", StringComparison.Ordinal));
            Assert.Equal(avisa, html.Contains("La preinscripción de clubes terminó el 31 de julio a las 14:00.", StringComparison.Ordinal));
            Assert.Contains("href=\"equipos-club?torneo=28857\"", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Sin_ningun_equipo_todavia_la_ficha_sigue_llevando_a_que_deseas_hacer()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28858", """
                {"id":28858,"federacion":0,"nombre":"Campeonato recién publicado","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-07-31T14:00:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28858/equipos", """{"idTorneo":28858,"grupos":[]}""");
        using var web = new FabricaWeb(api);
        var (_, seccion) = await GetAsync(web, "/torneo?id=28858&handler=inscritos&n=2");   // la lista vacía queda en caché
        Assert.Contains("href=\"preinscribir-club?torneo=28858\"", seccion, StringComparison.Ordinal);

        var (_, ficha) = await GetAsync(web, "/torneo?id=28858");

        Assert.Contains("handler=inscritos&amp;id=28858", ficha, StringComparison.Ordinal);   // la sección, que pide el navegador
    }

    [Fact]
    public async Task Con_la_inscripcion_de_equipos_abierta_sale_que_deseas_hacer_y_cada_equipo_con_su_boton()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28855", """
                {"id":28855,"federacion":0,"nombre":"Campeonato de prueba por equipos","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-07-31T23:45:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28855/equipos", """
                {"idTorneo":28855,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                    {"id":741,"nombre":"Club Ejemplo - Equipo 2","club":"Club Ejemplo","comunidad":null,"puntos":0,"jugadores":[],"fechaInscripcion":"2099-06-16T10:05:00"},
                    {"id":742,"nombre":"Club Otro","club":"Club Otro","comunidad":"MADRID","puntos":0,"jugadores":[]}]}]}
                """);
        using var web = new FabricaWeb(api);

        // La cabecera, aún sin los equipos en caché: «Inscribirme» va a «¿Qué deseas hacer?».
        var (_, antes) = await GetAsync(web, "/torneo?id=28855");
        Assert.Contains("href=\"torneo?id=28855#que-hacer\">Inscribirme</a>", antes, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(antes, "id=\"que-hacer\""));   // mientras carga, también hay adónde ir

        // Qué equipos hay es público (como en la web actual); para entrar en cada uno hace falta su código.
        var (_, seccion) = await GetAsync(web, "/torneo?id=28855&handler=inscritos&n=2");
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(seccion, "id=\"que-hacer\""));
        Assert.Contains("Club Ejemplo - Equipo 2", seccion, StringComparison.Ordinal);
        // Como la actual: su número en el grupo y la fecha de inscripción (si consta).
        Assert.Contains("<span class=\"eqi__num\"><span class=\"sr\">Nº </span>1</span>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"eqi__num\"><span class=\"sr\">Nº </span>2</span>", seccion, StringComparison.Ordinal);
        Assert.Contains("Inscrito el <time datetime=\"2099-06-16\">16/06/2099</time>", seccion, StringComparison.Ordinal);
        Assert.Contains("<small>MADRID</small>", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"modificar-equipo?equipo=741\"", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"crear-equipo?torneo=28855\"", seccion, StringComparison.Ordinal);
        Assert.Contains("data-insc-q", seccion, StringComparison.Ordinal);   // con más de un equipo, el buscador
        Assert.Contains("¿Qué deseas hacer?", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"equipos-club?torneo=28855\"", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"clubes-preinscritos?torneo=28855\"", seccion, StringComparison.Ordinal);

        // Ni en Excel.
        var (excel, _) = await GetAsync(web, "/torneo?handler=excel&id=28855");
        Assert.Equal(HttpStatusCode.NotFound, excel);

        // Ya en caché: dentro de la ficha también.
        var (_, ficha) = await GetAsync(web, "/torneo?id=28855");
        // Con la inscripción abierta, el botón «Clubes preinscritos».
        Assert.Contains("href=\"clubes-preinscritos?torneo=28855\">Clubes preinscritos</a>", ficha, StringComparison.Ordinal);
        Assert.Contains("href=\"modificar-equipo?equipo=741\"", ficha, StringComparison.Ordinal);
        Assert.Contains("href=\"equipos-club?torneo=28855\"", ficha, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_listado_de_inscritos_en_la_api_la_seccion_sigue_saliendo_con_el_enlace_a_la_web_actual()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo()
            .Responde("/api/v1/competicion/torneos/31320/inscritos", "{}", HttpStatusCode.NotFound));
        await GetAsync(web, "/torneo?id=31320");
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=3");
        Assert.Contains("Todavía no hay inscritos publicados aquí", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("data-insc-q", seccion, StringComparison.Ordinal);

        // Con el 404 ya en caché, la ficha no pierde la sección ni su acceso: los vuelve a pedir y salen con el aviso.
        var (_, despues) = await GetAsync(web, "/torneo?id=31320");
        Assert.Contains("<a href=\"#inscritos\">Inscritos</a>", despues, StringComparison.Ordinal);
        Assert.Contains("data-cargar=\"torneo?handler=inscritos&amp;id=31320", despues, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_inscritos_no_frenan_la_ficha_se_piden_aparte_y_despues_salen_dentro()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo());
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        // La ficha sale sin esperar a los inscritos, con la dirección para pedirlos.
        Assert.Contains("data-cargar=\"torneo?handler=inscritos&amp;id=31320&amp;n=", html, StringComparison.Ordinal);
        Assert.Contains("Cargando el listado de inscritos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<span class=\"cdr-insc__j\">Ana Prueba</span>", html, StringComparison.Ordinal);

        // La sección sola, con sus parejas.
        var (estado, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=4");
        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.StartsWith("<section class=\"cp-sec\" id=\"inscritos\"", seccion.TrimStart(), StringComparison.Ordinal);
        Assert.Contains("<h2 class=\"cp-h\" id=\"h-inscritos\"><span>04</span>Inscritos</h2>", seccion, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-insc__j\">Ana Prueba</span>", seccion, StringComparison.Ordinal);
        Assert.DoesNotContain("<html", seccion, StringComparison.Ordinal);

        // Ya en caché: la ficha los pinta dentro, con los chips de categoría y su número de parejas.
        var (_, despues) = await GetAsync(web, "/torneo?id=31320");
        Assert.DoesNotContain("Cargando el listado de inscritos", despues, StringComparison.Ordinal);
        Assert.Contains("<span class=\"cdr-insc__j\">Ana Prueba</span>", despues, StringComparison.Ordinal);
        Assert.Contains("<small class=\"cdr-par__fed\">Madrid</small>", despues, StringComparison.Ordinal);
        Assert.Contains("data-f-cat=\"alevin-f\" aria-pressed=\"false\">Alevín femenina<span class=\"n\">1</span>", despues, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Calendario_y_campeonatos_llevan_a_los_datos_de_cada_torneo()
    {
        using var web = new FabricaWeb(ConCompeticion());
        var (_, calendario) = await GetAsync(web, "/calendario");
        var (_, campeonatos) = await GetAsync(web, "/campeonatos");

        // Silla, con la inscripción abierta: sus inscritos.
        Assert.Contains("<a href=\"torneo?id=31320#inscritos\">Inscritos</a>", calendario, StringComparison.Ordinal);
        Assert.Contains("<a href=\"torneo?id=31320#inscritos\">Inscritos</a>", campeonatos, StringComparison.Ordinal);
        // Los ya jugados: resultados y cuadros.
        var jugados = campeonatos[campeonatos.IndexOf("id=\"jugados\"", StringComparison.Ordinal)..];
        Assert.Matches("torneo\\?id=\\d+#resultados\">Resultados</a><a href=\"torneo\\?id=\\d+#cuadros\">Cuadros</a><a href=\"torneo\\?id=\\d+#inscritos\">Inscritos</a>", jugados);
    }

    [Fact]
    public async Task Los_campeonatos_ya_jugados_van_agrupados_por_meses_del_mas_reciente_al_mas_antiguo()
    {
        var api = ConCompeticion().Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
            {"total":3,"pagina":1,"limite":100,"items":[
              {"id":1,"federacion":0,"nombre":"Octubre uno","fechaInicio":"2026-10-02","fechaFin":"2026-10-04","finInscripcion":"2026-09-25T12:00:00","tipo":"PAREJAS","grupos":["menores"]},
              {"id":2,"federacion":0,"nombre":"Noviembre uno","fechaInicio":"2026-11-06","fechaFin":"2026-11-08","finInscripcion":"2026-10-30T12:00:00","tipo":"PAREJAS","grupos":["menores"]},
              {"id":3,"federacion":0,"nombre":"Noviembre dos","fechaInicio":"2026-11-20","fechaFin":"2026-11-22","finInscripcion":"2026-11-13T12:00:00","tipo":"EQUIPOS","grupos":["veteranos"]}]}
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/campeonatos");

        var jugados = html[html.IndexOf("id=\"jugados\"", StringComparison.Ordinal)..];
        var noviembre = jugados.IndexOf("<h3 class=\"cp-mes-h\">Noviembre de 2026 <small data-grupo-n>2 pruebas</small></h3>", StringComparison.Ordinal);
        var octubre = jugados.IndexOf("<h3 class=\"cp-mes-h\">Octubre de 2026 <small data-grupo-n>1 prueba</small></h3>", StringComparison.Ordinal);
        Assert.True(noviembre > 0 && octubre > noviembre, "los meses van del más reciente al más antiguo");
        // Dentro del mes, del más reciente al más antiguo.
        Assert.True(jugados.IndexOf("Noviembre dos", StringComparison.Ordinal) < jugados.IndexOf("Noviembre uno", StringComparison.Ordinal));
        Assert.True(jugados.IndexOf("Noviembre uno", StringComparison.Ordinal) < octubre);
    }

    [Fact]
    public async Task Con_la_inscripcion_cerrada_la_ficha_empieza_por_lo_que_se_juega_y_los_inscritos_van_por_puntos()
    {
        var api = ConDatosDelTorneo()
            .Responde("/api/v1/competicion/torneos/31320", """
                {"id":31320,"federacion":0,"nombre":"Cto. España en Silla de prueba","fechaInicio":"2026-11-27","fechaFin":"2026-11-29",
                 "finInscripcion":"2026-11-20T12:00:00","finInscripcionJugadores":null,"tipo":"PAREJAS","modalidad":"ABSOLUTO",
                 "ciudad":"Arroyomolinos","provincia":28,"club":null,"cartelUrl":null,"pagoTpv":true,"wildcard":false,"entrenadores":0,
                 "infoAdicional":"Información de prueba","infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[{"id":"1","nombre":"Absoluta","genero":"M","cuota":25,"anioNacimientoDesde":0,"anioNacimientoHasta":0,
                   "rankingDesde":0,"rankingHasta":0,"exigeLicenciaRenovada":false}],
                 "jueces":[],"documentos":[{"nombre":"Normativa","url":"https://www.padelfederacion.es/docs/normativa.pdf"}]}
                """)
            .Responde("/api/v1/competicion/torneos/31320/inscritos", """
                {"idTorneo":31320,"categorias":[
                  {"categoria":"ABSOLUTA","genero":"M","nombre":null,"parejas":[
                    {"idPareja":1,"jugadores":[{"nombre":"ANA PRUEBA","federacion":"MADRID","ranking":null,"puntos":null},{"nombre":"BEA PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":350},
                    {"idPareja":2,"jugadores":[{"nombre":"CARLOS PRUEBA","federacion":null,"ranking":null,"puntos":null},{"nombre":"DANI PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":900}]}]}
                """);
        using var web = new FabricaWeb(api);
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=4");
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        // Cuadro de honor, documentos, cuadros, horarios, inscritos y, al final, categorías e información.
        int En(string s) => html.IndexOf(s, StringComparison.Ordinal);
        var orden = new[] { En("id=\"h-honor\""), En("id=\"h-docs\""), En("id=\"h-cuadros\""), En("id=\"h-horarios\""), En("id=\"h-inscritos\""), En("id=\"h-cat\""), En("id=\"h-info\"") };
        Assert.All(orden, i => Assert.True(i > 0));
        Assert.Equal(orden.Order(), orden);
        Assert.Contains("<span>01</span>Cuadro de honor", html, StringComparison.Ordinal);
        Assert.Contains("<span>02</span>Documentos", html, StringComparison.Ordinal);
        // Sin club en la ficha: el lugar lleva a Google Maps buscando la ciudad.
        Assert.Contains("https://www.google.com/maps/search/?api=1&amp;query=Arroyomolinos", html, StringComparison.Ordinal);

        // Inscritos por puntos: Carlos (900) delante de Ana (350), que se inscribió antes (data-i para volver a ese orden).
        foreach (var pagina in new[] { html, seccion })
        {
            Assert.True(pagina.IndexOf("Carlos Prueba", pagina.IndexOf("id=\"h-inscritos\"", StringComparison.Ordinal), StringComparison.Ordinal)
                < pagina.IndexOf("Ana Prueba", pagina.IndexOf("id=\"h-inscritos\"", StringComparison.Ordinal), StringComparison.Ordinal));
            Assert.Contains("<option value=\"desc\" selected=\"selected\">", pagina, StringComparison.Ordinal);
            Assert.Matches("data-i=\"1\" data-pts=\"900\"[^>]*>\\s*<tr>\\s*<td class=\"cdr-par__n\" rowspan=\"2\"><span class=\"cdr-pos\">1</span>", pagina);
        }
    }

    [Fact]
    public async Task Con_la_inscripcion_abierta_los_inscritos_van_por_fecha_de_inscripcion()
    {
        using var web = new FabricaWeb(ConDatosDelTorneo());
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=4");

        Assert.Contains("<option value=\"\" selected=\"selected\">Orden de inscripción</option>", seccion, StringComparison.Ordinal);
        Assert.Contains("href=\"torneo?handler=excel&amp;id=31320\"", seccion, StringComparison.Ordinal);
        // La ficha abierta sigue con categorías e información antes que los inscritos.
        var (_, html) = await GetAsync(web, "/torneo?id=31320");
        Assert.True(html.IndexOf("id=\"h-cat\"", StringComparison.Ordinal) < html.IndexOf("id=\"h-inscritos\"", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Con_la_inscripcion_abierta_la_ultima_pareja_inscrita_sale_primero_con_su_fecha()
    {
        static string Pareja(int id, string nombre, int puntos, string fecha) => $$"""
            {"idPareja":{{id}},"jugadores":[{"nombre":"{{nombre}} PRUEBA","federacion":null,"ranking":null,"puntos":null}],"puntos":{{puntos}},"fechaInscripcion":{{fecha}}}
            """;
        // La API las manda por puntos: Ana (4900), Bea y Carla (500, empatadas: antes la primera inscrita) y Diana, sin fecha.
        using var web = new FabricaWeb(ConDatosDelTorneo().Responde("/api/v1/competicion/torneos/31320/inscritos", $$"""
            {"idTorneo":31320,"categorias":[{"categoria":"ABSOLUTA","genero":"F","nombre":null,"parejas":[
              {{Pareja(7, "ANA", 4900, "\"2026-11-02T10:00:00\"")}},{{Pareja(5, "BEA", 500, "\"2026-11-01T09:00:00\"")}},
              {{Pareja(9, "CARLA", 500, "\"2026-11-03T18:05:00\"")}},{{Pareja(3, "DIANA", 100, "null")}}]}]}
            """));
        var (_, seccion) = await GetAsync(web, "/torneo?id=31320&handler=inscritos&n=4");

        var nombres = System.Text.RegularExpressions.Regex.Matches(seccion, "data-f=\"(\\d)\" data-i=\"(\\d)\"[^>]*data-q=\"(\\w+)").Select(m => $"{m.Groups[3].Value} {m.Groups[1].Value}/{m.Groups[2].Value}");
        Assert.Equal(["Carla 1/2", "Ana 2/0", "Bea 3/1", "Diana 4/3"], nombres);
        Assert.Contains("<time class=\"cdr-par__fi\" datetime=\"2026-11-03T18:05\">03/11/2026 18:05</time>", seccion, StringComparison.Ordinal);
        Assert.Contains("<b class=\"cdr-table__pts\">4.900</b>", seccion, StringComparison.Ordinal);

        // El Excel sale en el mismo orden que se ve.
        using var cliente = web.CreateClient();
        await using var libro = await cliente.GetStreamAsync(new Uri("/torneo?handler=excel&id=31320", UriKind.Relative));
        using var copia = new MemoryStream();
        await libro.CopyToAsync(copia);
        using var zip = new System.IO.Compression.ZipArchive(copia);
        using var hoja = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var xml = await hoja.ReadToEndAsync();
        var puestos = new[] { "Carla", "Ana Prueba", "Bea", "Diana" }.Select(n => xml.IndexOf(n, StringComparison.Ordinal)).ToList();
        Assert.All(puestos, p => Assert.True(p > 0));
        Assert.Equal(puestos.Order(), puestos);
    }

    [Fact]
    public async Task Una_liguilla_lleva_su_clasificacion_debajo_de_las_jornadas()
    {
        var api = ConCompeticion().Responde("/api/v1/competicion/torneos/31320/cuadros", """
            [{"categoria":"ABSOLUTA","genero":"M","nivel":1,"fase":"Grupo A","titulo":"","observaciones":null,
              "rondas":[
                {"avance":1,"nombre":"Jornada 1","partidos":[
                  {"idPartido":1,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"]},"pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"]},
                   "ganador":1,"resultado":"6/2-6/3","horario":"2026-12-11T10:00:00+01:00","lugar":null,"pista":"1"}]},
                {"avance":2,"nombre":"Jornada 2","partidos":[
                  {"idPartido":2,"posicion":1,"pareja1":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"]},"pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"]},
                   "ganador":1,"resultado":"6/3-4/6-10/8","horario":"2026-12-11T12:00:00+01:00","lugar":null,"pista":"1"}]},
                {"avance":3,"nombre":"Jornada 3","partidos":[
                  {"idPartido":3,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"]},"pareja2":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"]},
                   "ganador":2,"resultado":"6/4-7/5","horario":"2026-12-12T10:00:00+01:00","lugar":null,"pista":"1"}]}],
              "campeon":null,"finalista":null}]
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var clasif = html[html.IndexOf("class=\"cdr-clasif\"", StringComparison.Ordinal)..];
        Assert.True(html.IndexOf("Partido 3", StringComparison.Ordinal) < html.IndexOf("class=\"cdr-clasif\"", StringComparison.Ordinal));
        // Eva/Fe 2-0, Ana/Bea 1-1 y Carlos/Dani 0-2, con sets y juegos.
        var eva = clasif.IndexOf("Eva Prueba / Fe Prueba", StringComparison.Ordinal);
        var ana = clasif.IndexOf("Ana Prueba / Bea Prueba", StringComparison.Ordinal);
        var carlos = clasif.IndexOf("Carlos Prueba / Dani Prueba", StringComparison.Ordinal);
        Assert.True(eva > 0 && eva < ana && ana < carlos);
        Assert.Matches("Eva Prueba / Fe Prueba</span></td>\\s*<td>2</td>\\s*<td><b>2</b></td>\\s*<td>0</td>\\s*<td>4-1</td>\\s*<td>33-26</td>", clasif);
        Assert.Contains("<tr class=\"is-first\">", clasif, StringComparison.Ordinal);
        // Y el horario de cada partido, ya jugado, en su tarjeta.
        Assert.Contains("</svg>vie 11 dic · 10:00 · Pista 1</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_una_liguilla_el_marcador_va_primero_con_la_pareja_1_aunque_gane_la_2()
    {
        // Como las escribe la gestión (31292): «3/6-4/6» y gana la pareja 2. El último está al revés de lo normal: manda el ganador.
        static string Partido(int id, int a, int b, int ganador, string marcador) => $$"""
            {"avance":{{id}},"nombre":"Jornada {{id}}","partidos":[{"idPartido":{{id}},"posicion":1,
              "pareja1":{"idPareja":{{a}},"jugadores":["UNO{{a}} PRUEBA","DOS{{a}} PRUEBA"]},"pareja2":{"idPareja":{{b}},"jugadores":["UNO{{b}} PRUEBA","DOS{{b}} PRUEBA"]},
              "ganador":{{ganador}},"resultado":"{{marcador}}"}]}
            """;
        using var web = new FabricaWeb(ConCompeticion().Responde("/api/v1/competicion/torneos/31320/cuadros", $$"""
            [{"categoria":"JUNIOR","genero":"M","nivel":1,"fase":"Liguilla","titulo":"","observaciones":null,"rondas":[
              {{Partido(1, 1, 2, 2, "3/6-4/6")}},{{Partido(2, 3, 2, 2, "4/6-6/0-8/10")}},{{Partido(3, 1, 3, 2, "6/1-6/2")}}],"campeon":null,"finalista":null}]
            """));
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var clasif = html[html.IndexOf("class=\"cdr-clasif\"", StringComparison.Ordinal)..];
        string Fila(int pareja, string resto) => $"Uno{pareja} Prueba / Dos{pareja} Prueba</span></td>\\s*{resto}";
        Assert.Matches(Fila(2, "<td>2</td>\\s*<td><b>2</b></td>\\s*<td>0</td>\\s*<td>4-1</td>\\s*<td>28-25</td>"), clasif);
        Assert.Matches(Fila(3, "<td>2</td>\\s*<td><b>1</b></td>\\s*<td>1</td>\\s*<td>3-2</td>\\s*<td>30-19</td>"), clasif);
        Assert.Matches(Fila(1, "<td>2</td>\\s*<td><b>0</b></td>\\s*<td>2</td>\\s*<td>0-4</td>\\s*<td>10-24</td>"), clasif);
    }

    [Fact]
    public async Task Una_liguilla_a_dos_vueltas_separa_la_ida_y_la_vuelta_y_lee_el_marcador_desde_la_pareja_1()
    {
        // En las liguillas la gestión escribe primero la pareja 1, gane quien gane; en las eliminatorias, primero quien gana.
        const string ana = """{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"]}""";
        const string carlos = """{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"]}""";
        const string eva = """{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"]}""";
        static string Jornada(int n, string p1, string p2, int gana, string sets) =>
            $$$"""{"avance":{{{n}}},"nombre":"Jornada {{{n}}}","partidos":[{"idPartido":{{{n}}},"posicion":1,"pareja1":{{{p1}}},"pareja2":{{{p2}}},"ganador":{{{gana}}},"resultado":"{{{sets}}}"}]}""";
        string Cuadro(string fase, params string[] rondas) =>
            $$$"""[{"categoria":"ABSOLUTA","genero":"F","nivel":1,"fase":"{{{fase}}}","titulo":"","observaciones":null,"rondas":[{{{string.Join(',', rondas)}}}],"campeon":null,"finalista":null}]""";

        var api = ConCompeticion().Responde("/api/v1/competicion/torneos/31320/cuadros", Cuadro("Liguilla",
            Jornada(1, carlos, ana, 1, "6/0-6/0"), Jornada(2, ana, eva, 2, "3/6-4/6"), Jornada(3, eva, carlos, 1, "6/0-6/1"),
            Jornada(4, ana, carlos, 2, "3/6-4/6"), Jornada(5, eva, ana, 1, "6/3-6/3"), Jornada(6, carlos, eva, 2, "2/6-3/6")));
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var puestos = new[] { ">Partidos de ida<", ">Partido 1<", ">Partido 3<", ">Partidos de vuelta<", ">Partido 4<", ">Partido 6<", "class=\"cdr-clasif\"" }
            .Select(x => html.IndexOf(x, StringComparison.Ordinal)).ToList();
        Assert.All(puestos, p => Assert.True(p > 0));
        Assert.Equal(puestos.Order(), puestos);
        var clasif = html[puestos[^1]..];
        Assert.Matches("Eva Prueba / Fe Prueba</span></td>\\s*<td>4</td>\\s*<td><b>4</b></td>\\s*<td>0</td>\\s*<td>8-0</td>\\s*<td>48-19</td>", clasif);
        Assert.Matches("Ana Prueba / Bea Prueba</span></td>\\s*<td>4</td>\\s*<td><b>0</b></td>\\s*<td>4</td>\\s*<td>0-8</td>", clasif);

        // A una vuelta, sin esos títulos.
        using var otra = new FabricaWeb(ConCompeticion().Responde("/api/v1/competicion/torneos/31320/cuadros", Cuadro("Liguilla",
            Jornada(1, carlos, ana, 1, "6/0-6/0"), Jornada(2, ana, eva, 2, "3/6-4/6"), Jornada(3, eva, carlos, 1, "6/0-6/1"))));
        Assert.DoesNotContain("Partidos de ida", (await GetAsync(otra, "/torneo?id=31320")).Item2, StringComparison.Ordinal);
    }

    [Fact]
    public async Task En_un_grupo_los_partidos_de_la_misma_jornada_van_juntos()
    {
        // Como en el Máster de menores: la API da cada partido de la jornada como una ronda aparte con el mismo nombre.
        var api = ConCompeticion().Responde("/api/v1/competicion/torneos/31320/cuadros", """
            [{"categoria":"INFANTIL","genero":"M","nivel":1,"fase":"GrupoA","titulo":"","observaciones":null,
              "rondas":[
                {"avance":1,"nombre":"Jornada 1","partidos":[
                  {"idPartido":1,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"]},"pareja2":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"]},"ganador":1,"resultado":"6/2-6/3"}]},
                {"avance":1,"nombre":"Jornada 1","partidos":[
                  {"idPartido":2,"posicion":2,"pareja1":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"]},"pareja2":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"]},"ganador":2,"resultado":"6/3-6/4"}]},
                {"avance":2,"nombre":"Jornada 2","partidos":[
                  {"idPartido":3,"posicion":1,"pareja1":{"idPareja":1,"jugadores":["ANA PRUEBA","BEA PRUEBA"]},"pareja2":{"idPareja":3,"jugadores":["EVA PRUEBA","FE PRUEBA"]},"ganador":1,"resultado":"6/1-6/1"}]},
                {"avance":2,"nombre":"Jornada 2","partidos":[
                  {"idPartido":4,"posicion":2,"pareja1":{"idPareja":2,"jugadores":["CARLOS PRUEBA","DANI PRUEBA"]},"pareja2":{"idPareja":4,"jugadores":["GIL PRUEBA","HUGO PRUEBA"]},"ganador":1,"resultado":"7/5-6/4"}]}],
              "campeon":null,"finalista":null}]
            """);
        using var web = new FabricaWeb(api);
        var (_, html) = await GetAsync(web, "/torneo?id=31320");

        var dias = html[html.IndexOf("class=\"cdr-days\"", StringComparison.Ordinal)..html.IndexOf("class=\"cdr-clasif\"", StringComparison.Ordinal)];
        Assert.Equal(1, Regex.Count(dias, ">Partido 1</h4>"));
        Assert.Equal(1, Regex.Count(dias, ">Partido 2</h4>"));
        Assert.Equal(2, Regex.Count(dias, "class=\"cdr-rounds__grid\""));   // una línea por jornada, con sus dos partidos
        Assert.DoesNotContain("ornada", dias, StringComparison.Ordinal);
        Assert.Contains("<small>4 parejas</small>", html, StringComparison.Ordinal);   // como en la web de siempre, sin recuento
        Assert.Contains("aria-label=\"Partido 1, partido 2\"", dias, StringComparison.Ordinal);
    }

    [Fact]
    public void Una_prueba_sin_torneo_se_empareja_con_el_de_sus_fechas_si_no_hay_empate()
    {
        DateOnly d(int m, int dia) => new(2026, m, dia);
        PruebaCalendarioDto P(int id, string nombre, DateOnly a, DateOnly b) => new(id, a, b, nombre, null, null, ["menores"]);
        TorneoResumenDto T(int id, string nombre, DateOnly a, DateOnly b, string? cartel = null) =>
            new(id, nombre, a, b, null, null, Club: "REGAL PADEL CLUB", CartelUrl: cartel);

        var (parejas, carteles) = CalendarioPagina.Emparejar(
            [P(1, "Cto. España Veteranos", d(6, 26), d(6, 28)),
             P(2, "Cto. España Equipos Junior e Infantil", d(11, 6), d(11, 8)),
             P(3, "TyC 1", d(2, 6), d(2, 8))],
            [T(10, "CAMPEONATO DE ESPAÑA DE VETERANOS 2026", d(6, 26), d(6, 28)),
             T(20, "CAMPEONATO DE ESPAÑA POR EQUIPOS DE MENORES CAT. INFANTIL", d(11, 6), d(11, 8)),
             T(21, "CAMPEONATO DE ESPAÑA POR EQUIPOS DE MENORES CAT. JUNIOR", d(11, 6), d(11, 8), "cartel-junior-e-infantil.jpg"),
             T(30, "TYC 1 (cancelado)", d(2, 6), d(2, 8)),
             T(31, "TyC 1", d(2, 13), d(2, 15))]);

        Assert.Equal(10, parejas[1]);
        Assert.False(parejas.ContainsKey(2)); // infantil y junior empatan: sin enlace…
        Assert.Equal("cartel-junior-e-infantil.jpg", carteles[2]); // …pero con el cartel oficial de la cita (misma sede)
        Assert.Equal(30, parejas[3]);         // el de otras fechas no cuenta
        Assert.False(carteles.ContainsKey(1));
    }

    [Fact]
    public void Una_prueba_de_todo_el_anio_va_a_fecha_por_confirmar()
    {
        var cal = new CalendarioDto(0, 2026,
        [
            new PruebaCalendarioDto(1, new(2026, 1, 1), new(2026, 12, 31), "Cto. España Absoluto", "En Licitación", null, ["absoluto"]),
            new PruebaCalendarioDto(2, new(2026, 3, 6), new(2026, 3, 8), "Prueba de marzo", null, null, ["menores"]),
        ]);
        var p = CalendarioPagina.Construir(cal, [2026], new DateOnly(2026, 3, 7));

        Assert.Single(p.PorConfirmar);
        Assert.Equal("Marzo 2026", Assert.Single(p.Meses).Nombre);
        Assert.Equal("en-juego", p.Meses[0].Pruebas[0].Estado);
        Assert.Equal(1, p.Pendientes);
    }

    // ---------- Calendarios territoriales, de menores y de veteranos FFAA ----------

    /// <summary>Dos federaciones territoriales (Andalucía, 6, y Aragón, 11) con su calendario de 2026.</summary>
    private static ApiFalsa ConTerritoriales() => ConCompeticion()
        .Responde("/api/v1/federacion/federaciones", """
            [{"id":0,"nombre":"FEDERACION ESPAÑOLA DE PADEL","abreviatura":"ESPAÑOLA","web":null,"banderaUrl":null},
             {"id":11,"nombre":"FEDERACION ARAGONESA DE PADEL","abreviatura":"ARAGONESA","web":"https://www.arapadel.com","banderaUrl":null},
             {"id":6,"nombre":"FEDERACION ANDALUZA DE PADEL","abreviatura":"ANDALUZA","web":"https://www.fap.es","banderaUrl":"https://www.padelfederacion.es/refs/images/6.jpg"}]
            """)
        .Responde("/api/v1/competicion/calendario/anios?federacion=6", "[2026,2025]")
        .Responde("/api/v1/competicion/calendario/anios?federacion=11", "[2026]")
        .Responde("/api/v1/competicion/calendario?federacion=6&anio=2026", """
            {"federacion":6,"anio":2026,"documentos":null,"solicitudOrganizacionAbierta":true,"pruebas":[
             {"id":5010,"fechaInicio":"2026-12-11","fechaFin":"2026-12-13","campeonato":"8ª Prueba Circuito Andaluz de Menores (Puntuable RK FEP)","idCategoria":3,"categoria":"Menores","sede":"Club Andaluz","idTorneo":null,"grupos":["menores"]},
             {"id":5011,"fechaInicio":"2026-12-18","fechaFin":"2026-12-20","campeonato":"Circuito Andaluz de Veteranos","idCategoria":6,"categoria":"Veteranos","sede":"Club Huelva","idTorneo":null,"grupos":["veteranos"]},
             {"id":5012,"fechaInicio":"2026-11-06","fechaFin":"2026-11-08","campeonato":"Provincial Absoluto Almería","idCategoria":1,"categoria":"Absoluta","sede":"Club Almería","idTorneo":null,"grupos":["absoluto"]}]}
            """)
        .Responde("/api/v1/competicion/calendario?federacion=11&anio=2026", """
            {"federacion":11,"anio":2026,"documentos":null,"solicitudOrganizacionAbierta":false,"pruebas":[
             {"id":6001,"fechaInicio":"2026-12-12","fechaFin":"2026-12-13","campeonato":"CAM 10 - Ciclo 3 /RK-FEP","idCategoria":3,"categoria":"Menores","sede":"Padel Plaza","idTorneo":null,"grupos":["menores"]},
             {"id":6002,"fechaInicio":"2026-10-02","fechaFin":"2026-10-04","campeonato":"Absoluto y Veteranos de Aragón","idCategoria":9,"categoria":"Absoluta y Veteranos","sede":"Stadium Casablanca","idTorneo":null,"grupos":["absoluto","veteranos"]}]}
            """);

    [Fact]
    public async Task Los_calendarios_territoriales_sin_federacion_listan_las_federaciones_con_sus_pruebas()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (estado, html) = await GetAsync(web, "/calendario-territorial");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Elige tu federación", html, StringComparison.Ordinal);
        // Por territorio y con el nombre oficial bien escrito; la FEP no sale.
        Assert.Contains("<b>Andalucía</b>", html, StringComparison.Ordinal);
        Assert.Contains("<small>Federación Aragonesa de Pádel</small>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"calendario-territorial?fed=6&amp;anio=2026\"", html, StringComparison.Ordinal);
        Assert.Contains("3 pruebas", html, StringComparison.Ordinal);
        Assert.DoesNotContain("ESPAÑOLA", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("<b>Andalucía</b>", StringComparison.Ordinal) < html.IndexOf("<b>Aragón</b>", StringComparison.Ordinal));
        // Las cuatro pestañas de calendarios, con esta marcada.
        Assert.Contains("<a href=\"calendario-territorial\" aria-current=\"page\">Calendarios Fed. Territoriales</a>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"calendario-menores-ffaa\">Calendario menores FFAA</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_calendario_de_una_federacion_pinta_sus_pruebas_sin_la_licitacion_de_la_FEP()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (estado, html) = await GetAsync(web, "/calendario-territorial?fed=6&ano=2026");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Andalucía · 2026", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"6\" selected=\"selected\">Andalucía</option>", html, StringComparison.Ordinal);
        Assert.Contains("Web de la federación", html, StringComparison.Ordinal);
        Assert.Contains("Circuito Andaluz de Veteranos", html, StringComparison.Ordinal);
        Assert.Contains("Noviembre 2026", html, StringComparison.Ordinal);
        Assert.Contains("Puntuable FEP", html, StringComparison.Ordinal);
        // La licitación y los PDF son del calendario de la FEP.
        Assert.DoesNotContain("¿Quieres organizar una prueba?", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Calendario oficial</b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_calendario_de_menores_FFAA_junta_las_pruebas_de_menores_de_todas_las_federaciones()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (estado, html) = await GetAsync(web, "/calendario-menores-ffaa");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Calendario menores FFAA", html, StringComparison.Ordinal);
        Assert.Contains("8ª Prueba Circuito Andaluz de Menores", html, StringComparison.Ordinal);
        Assert.Contains("CAM 10 - Ciclo 3 /RK-FEP", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Circuito Andaluz de Veteranos", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Provincial Absoluto", html, StringComparison.Ordinal);
        // Cada prueba con su federación, chips por federación y la normativa de las puntuables.
        Assert.Contains("<span class=\"tag cp-tag-fed\">Aragón</span>", html, StringComparison.Ordinal);
        Assert.Contains("data-f-fed=\"11\"", html, StringComparison.Ordinal);
        Assert.Contains("data-fed=\"6\"", html, StringComparison.Ordinal);
        Assert.Contains("Pruebas puntuables para el ranking de Menores FEP", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("cp-tag-punt").Length - 1);
    }

    [Fact]
    public async Task El_calendario_de_veteranos_FFAA_incluye_las_pruebas_de_absoluto_y_veteranos()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (_, html) = await GetAsync(web, "/calendario-veteranos-ffaa");

        Assert.Contains("Circuito Andaluz de Veteranos", html, StringComparison.Ordinal);
        Assert.Contains("Absoluto y Veteranos de Aragón", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Circuito Andaluz de Menores", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"calendario-veteranos-ffaa\" aria-current=\"page\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_calendario_FIP_avisa_de_que_se_esta_preparando_y_va_tras_el_FEP_en_las_pestanas()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (estado, html) = await GetAsync(web, "/calendario-fip");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("Estamos preparando el calendario FIP", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"calendario-fip\" aria-current=\"page\">Calendario FIP</a>", html, StringComparison.Ordinal);
        var fep = html.IndexOf("<a href=\"calendario\">Calendario FEP</a>", StringComparison.Ordinal);
        var fip = html.IndexOf("<a href=\"calendario-fip\" aria-current=\"page\">", StringComparison.Ordinal);
        var territorial = html.IndexOf("<a href=\"calendario-territorial\">Calendarios Fed. Territoriales</a>", html.IndexOf("aria-label=\"Calendarios\"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(fep >= 0 && fep < fip && fip < territorial);
    }

    [Fact]
    public async Task Otro_grupo_de_calendario_FFAA_da_404()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (estado, _) = await GetAsync(web, "/calendario-silla-ffaa");

        Assert.Equal(HttpStatusCode.NotFound, estado);
    }

    [Fact]
    public async Task El_menu_separa_los_cuatro_calendarios_campeonatos_y_rankings()
    {
        using var web = new FabricaWeb(ConTerritoriales());
        var (_, html) = await GetAsync(web, "/campeonatos");

        foreach (var enlace in new[] { "calendario\">Calendario FEP", "calendario-fip\">Calendario FIP", "calendario-territorial\">Calendarios Fed. Territoriales",
            "calendario-menores-ffaa\">Calendario menores FFAA", "calendario-veteranos-ffaa\">Calendario veteranos FFAA", "campeonatos\">Campeonatos</a>" })
        {
            Assert.Contains(enlace, html, StringComparison.Ordinal);
        }
        Assert.Contains("<title>Campeonatos 2026 · FEP</title>", html, StringComparison.Ordinal);
        // Campeonatos va aparte: sin las pestañas de los calendarios en su cabecera.
        Assert.DoesNotContain("aria-label=\"Calendarios\"", html, StringComparison.Ordinal);
    }

    /// <summary>Lo anterior más Madrid (1), que no ha cargado pruebas de 2026 en la FEP pero tiene web.</summary>
    private static ApiFalsa ConUnaSinCalendario() => ConTerritoriales()
        .Responde("/api/v1/federacion/federaciones", """
            [{"id":11,"nombre":"FEDERACION ARAGONESA DE PADEL","abreviatura":"ARAGONESA","web":"https://www.arapadel.com","banderaUrl":null},
             {"id":6,"nombre":"FEDERACION ANDALUZA DE PADEL","abreviatura":"ANDALUZA","web":"https://www.fap.es","banderaUrl":null},
             {"id":1,"nombre":"FEDERACION MADRILEÑA DE PADEL","abreviatura":"MADRILEÑA","web":"https://www.fmpadel.com","banderaUrl":null}]
            """)
        .Responde("/api/v1/competicion/calendario/anios?federacion=1", "[2015]")
        .Responde("/api/v1/competicion/calendario?federacion=1&anio=2026", """{"federacion":1,"anio":2026,"pruebas":[]}""")
        .Responde("/api/v1/competicion/calendario?federacion=1&anio=2015", """{"federacion":1,"anio":2015,"pruebas":[]}""");

    [Fact]
    public async Task Una_federacion_sin_pruebas_cargadas_lleva_a_su_web()
    {
        using var web = new FabricaWeb(ConUnaSinCalendario());

        var (_, lista) = await GetAsync(web, "/calendario-territorial");
        Assert.Contains("<a href=\"https://www.fmpadel.com\" rel=\"noopener\">", lista, StringComparison.Ordinal);
        Assert.Contains("Calendario en su web ↗", lista, StringComparison.Ordinal);
        // Las que tienen pruebas siguen yendo a su calendario en esta web.
        Assert.Contains("href=\"calendario-territorial?fed=6&amp;anio=2026\"", lista, StringComparison.Ordinal);

        var (_, madrid) = await GetAsync(web, "/calendario-territorial?fed=1&anio=2026");
        Assert.Contains("no ha cargado todavía sus pruebas de 2026", madrid, StringComparison.Ordinal);
        Assert.Contains("Ver el calendario en su web ↗", madrid, StringComparison.Ordinal);

        // En menores FFAA, Madrid (y Aragón no: tiene pruebas de menores) va en «Calendario en su web».
        var (_, menores) = await GetAsync(web, "/calendario-menores-ffaa");
        var caja = menores[menores.IndexOf("cp-sincal", StringComparison.Ordinal)..];
        caja = caja[..caja.IndexOf("</div>", StringComparison.Ordinal)];
        Assert.Contains("<a href=\"https://www.fmpadel.com\" rel=\"noopener\">Madrid", caja, StringComparison.Ordinal);
        Assert.DoesNotContain("Aragón", caja, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1ª prueba (Puntuable RK FEP) 30*", true)]
    [InlineData("I Torneo Menores Asturias Ciclo 1 /RK-FEP", true)]
    [InlineData("V CVM Puntuable", true)]
    [InlineData("Campeonato Provincial Absoluto", false)]
    [InlineData("Torneo PARKFEP", false)]
    [InlineData("CAM 5 NO PUNTUABLE", false)]
    public void Una_prueba_es_puntuable_si_lo_dice_su_nombre(string nombre, bool puntuable) =>
        Assert.Equal(puntuable, CalendarioPagina.EsPuntuable(nombre));

    [Fact]
    public async Task Equipos_de_un_torneo_cancelado_queda_la_lista_sin_jugadores_y_sin_que_deseas_hacer()
    {
        var api = ConCompeticion()
            .Responde("/api/v1/competicion/torneos/28855", """
                {"id":28855,"federacion":0,"nombre":"Campeonato de prueba por equipos (cancelado)","fechaInicio":"2099-11-27","fechaFin":"2099-11-29",
                 "finInscripcion":"2099-07-31T23:45:00","finInscripcionJugadores":"2099-09-30T23:45:00","tipo":"EQUIPOS","modalidad":"ABSOLUTO",
                 "ciudad":"Zaragoza","provincia":50,"club":null,"cartelUrl":null,"pagoTpv":false,"wildcard":false,"entrenadores":0,
                 "infoAdicional":null,"infoInscripcion":null,"observaciones":null,"infoImagen":null,"infoSeguridad":null,
                 "categorias":[],"jueces":[],"documentos":[]}
                """)
            .Responde("/api/v1/competicion/torneos/28855/equipos", """
                {"idTorneo":28855,"grupos":[
                  {"genero":"M","categoria":null,"nombre":"Masculino","equipos":[
                    {"id":741,"nombre":"Club Ejemplo - Equipo 2","club":"Club Ejemplo","comunidad":null,"puntos":0,"jugadores":[{"nombre":"ROSA PRUEBA"}]}]}]}
                """);
        using var web = new FabricaWeb(api);

        var (_, seccion) = await GetAsync(web, "/torneo?id=28855&handler=inscritos&n=2");
        var (_, ficha) = await GetAsync(web, "/torneo?id=28855");   // ya en caché: la sección va dentro
        foreach (var html in new[] { seccion, ficha })
        {
            Assert.Contains("Club Ejemplo - Equipo 2", html, StringComparison.Ordinal);
            Assert.Contains("no se admiten equipos nuevos ni pagos", html, StringComparison.Ordinal);
            Assert.Contains("href=\"modificar-equipo?equipo=741\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("¿Qué deseas hacer?", html, StringComparison.Ordinal);
            Assert.DoesNotContain("crear-equipo?torneo=28855", html, StringComparison.Ordinal);
            Assert.DoesNotContain("preinscribir-club?torneo=28855", html, StringComparison.Ordinal);
            Assert.DoesNotContain("ROSA PRUEBA", html, StringComparison.Ordinal);   // los jugadores, tras el cierre
        }

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(web, "/torneo?handler=excel&id=28855")).Item1);
    }
}
