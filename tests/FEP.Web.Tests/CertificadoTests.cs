using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FEP.Web.Certificados;

namespace FEP.Web.Tests;

/// <summary>Certificado de participación de los torneos por equipos: clave personal, autorizaciones y PDF.</summary>
public sealed partial class CertificadoTests
{
    private const string RutaApi = "/api/v1/competicion/certificados/equipos/2295043";

    private const string Datos = """
        {"id":2295043,"jugador":"Rosa Firmada Prueba","dni":"00000001R","licencia":990201,"idTorneo":7201,
         "torneo":"Cto. de España por Equipos de Veteranos (prueba)","temporada":2026,"lugar":"Club de Pádel Ejemplo (Madrid)",
         "fechaInicio":"2026-12-18","fechaFin":"2026-12-20"}
        """;

    private static CertificadoWeb Certificado(string? dni = "00000001R", string? lugar = "Club Ejemplo (Madrid)") =>
        new(2295043, "Rosa Firmada Prueba", dni, 990201, 7201, "Cto. Equipos (prueba)", 2026, lugar, new DateOnly(2026, 12, 18), new DateOnly(2026, 12, 20));

    private static async Task<(HttpStatusCode Estado, string Html)> GetAsync(HttpClient cliente, string ruta)
    {
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    /// <summary>Abre la página (cookie y token antifalsificación) y envía la clave.</summary>
    private static async Task<HttpResponseMessage> PostAsync(HttpClient cliente, string clave, string ruta = "/certificado?id=2295043")
    {
        var (_, html) = await GetAsync(cliente, ruta);
        var token = Token().Match(html);
        Assert.True(token.Success, "La página no lleva el token antifalsificación.");
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Clave"] = clave, ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token.Groups[1].Value),
        });
        return await cliente.PostAsync(new Uri(ruta, UriKind.Relative), cuerpo);
    }

    [Theory]
    [InlineData("/certificado?id=2295043")]
    [InlineData("/Camp_Equipos_Certificado_Acceso.asp?Id=2295043")]   // la dirección de la web actual
    public async Task La_pagina_pide_la_clave_y_enlaza_la_firma_de_las_autorizaciones_sin_llamar_a_la_api(string ruta)
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/Camp_Equipos_Firmar_Acceso.asp?Id=2295043\"", html, StringComparison.Ordinal);
        Assert.Contains("Licencias_SolicitaClave.asp", html, StringComparison.Ordinal);
        Assert.Contains("<meta name=\"robots\" content=\"noindex\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);   // ningún trozo de Razor pintado como texto
        Assert.DoesNotContain(api.Peticiones, p => p.Ruta.Contains("certificados", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Con_la_clave_buena_descarga_el_pdf_sin_cache()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi, Datos);
        using var web = new FabricaWeb(api);
        using var r = await PostAsync(web.CreateClient(), " ClaveR1 ");
        var pdf = await r.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
        Assert.Equal("certificado-participacion-990201.pdf", r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName);
        Assert.True(r.Headers.CacheControl?.NoStore);
        Assert.StartsWith("%PDF-1.4", Encoding.ASCII.GetString(pdf, 0, 8), StringComparison.Ordinal);

        var peticion = Assert.Single(api.Peticiones, p => p.Ruta == RutaApi);
        Assert.Equal("POST", peticion.Metodo);
        Assert.Equal(" ClaveR1 ", JsonDocument.Parse(peticion.Cuerpo!).RootElement.GetProperty("clave").GetString());
        Assert.False(string.IsNullOrEmpty(peticion.Ip));
    }

    [Fact]
    public async Task Sin_las_autorizaciones_firmadas_lo_explica_y_destaca_el_enlace_para_firmarlas()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"title":"No disponible","status":409,"detail":"Antes de descargar el certificado de participación tienes que firmar las autorizaciones de la inscripción.","motivo":"sin-firmar"}""",
            HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);
        using var r = await PostAsync(web.CreateClient(), "ClaveT2");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Equal("text/html", r.Content.Headers.ContentType?.MediaType);
        Assert.Contains("tienes que firmar las autorizaciones", html, StringComparison.Ordinal);
        Assert.Contains(">Firma aquí las autorizaciones</a>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/certificado?pareja=555&torneo=31321")]
    [InlineData("/Camp_Parejas_DescargarCertificado.asp?idinscripcion=555&id=31321")]   // las direcciones de la web actual
    [InlineData("/Camp_Parejas_DescargarCertificado?idinscripcion=555&id=31321")]
    public async Task En_parejas_pide_licencia_y_clave_y_enlaza_la_firma_de_las_clausulas(string ruta)
    {
        var api = new ApiFalsa();
        using var web = new FabricaWeb(api);
        var (estado, html) = await GetAsync(web.CreateClient(), ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("name=\"Licencia\"", html, StringComparison.Ordinal);
        Assert.Contains("name=\"Clave\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.padelfederacion.es/Camp_Parejas_AccesoClausulas.asp?id=31321&amp;idinscripcion=555\"", html, StringComparison.Ordinal);
        Assert.Contains("action=\"certificado?pareja=555&amp;torneo=31321\"", html, StringComparison.Ordinal);
        Assert.Contains("si aún no lo has hecho: <a href=", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Model.", html, StringComparison.Ordinal);   // ningún trozo de Razor pintado como texto
    }

    [Fact]
    public async Task En_parejas_con_su_licencia_y_su_clave_descarga_el_pdf()
    {
        const string ruta = "/api/v1/competicion/certificados/parejas/555";
        var api = new ApiFalsa().Responde(HttpMethod.Post, ruta, Datos.Replace("2295043", "555", StringComparison.Ordinal));
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        var (_, html) = await GetAsync(cliente, "/certificado?pareja=555&torneo=31321");
        using var cuerpo = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Licencia"] = "990201", ["Clave"] = "ClaveR1",
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(Token().Match(html).Groups[1].Value),
        });
        using var r = await cliente.PostAsync(new Uri("/certificado?pareja=555&torneo=31321", UriKind.Relative), cuerpo);

        Assert.Equal("application/pdf", r.Content.Headers.ContentType?.MediaType);
        var peticion = JsonDocument.Parse(Assert.Single(api.Peticiones, p => p.Ruta == ruta).Cuerpo!).RootElement;
        Assert.Equal((990201, "ClaveR1"), (peticion.GetProperty("licencia").GetInt32(), peticion.GetProperty("clave").GetString()));
    }

    [Fact]
    public async Task Fuera_del_plazo_de_firma_da_el_mensaje_y_no_destaca_el_enlace_para_firmar()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"title":"No disponible","status":409,"detail":"No firmaste las autorizaciones de la inscripción y el plazo para firmarlas terminó 24 horas antes del inicio del torneo, así que no se puede descargar el certificado de participación.","motivo":"plazo-firma-cerrado"}""",
            HttpStatusCode.Conflict);
        using var web = new FabricaWeb(api);
        using var r = await PostAsync(web.CreateClient(), "ClaveT2");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Contains("el plazo para firmarlas terminó 24 horas antes del inicio", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Firma aquí las autorizaciones", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-12-01T23:59:59", true)]    // empieza el 3: se firma hasta el 1 a las 23:59
    [InlineData("2026-12-02T00:00:00", false)]
    public void El_plazo_de_firma_acaba_24_horas_antes_del_dia_de_inicio(string ahora, bool abierta)
    {
        Assert.Equal(abierta, FEP.Web.Pages.CertificadoModel.FirmaAbierta(new DateOnly(2026, 12, 3),
            DateTime.Parse(ahora, System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(FEP.Web.Pages.CertificadoModel.FirmaAbierta(null, DateTime.MaxValue));   // sin fecha, no se cierra
    }

    [Fact]
    public async Task Con_una_clave_equivocada_da_el_mensaje_de_la_api_y_no_el_pdf()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"title":"Clave incorrecta","status":403,"detail":"La clave no es la de la licencia de este jugador."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        using var r = await PostAsync(web.CreateClient(), "mala");
        var html = await r.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Contains("La clave no es la de la licencia de este jugador.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Firma aquí las autorizaciones", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cada_visitante_tiene_un_limite_de_intentos_por_minuto()
    {
        var api = new ApiFalsa().Responde(HttpMethod.Post, RutaApi,
            """{"title":"Clave incorrecta","status":403,"detail":"La clave no es la de la licencia de este jugador."}""", HttpStatusCode.Forbidden);
        using var web = new FabricaWeb(api);
        var cliente = web.CreateClient();
        for (var i = 0; i < LimiteCertificados.PorMinuto; i++)
        {
            using var _ = await PostAsync(cliente, $"mala{i}");
        }

        using var r = await PostAsync(cliente, "otra");
        Assert.Contains("muchos intentos seguidos", await r.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(LimiteCertificados.PorMinuto, api.Peticiones.Count(p => p.Ruta == RutaApi));
    }

    [Fact]
    public void El_texto_es_el_de_la_web_antigua_con_el_nombre_en_mayusculas_y_las_fechas_largas()
    {
        Assert.Equal(
            "Que el/la deportista ROSA FIRMADA PRUEBA, con DNI 00000001R y licencia federativa en vigor nº 990201, participa en la " +
            "actividad federada oficial de ámbito estatal denominada Cto. Equipos (prueba) en la Temporada 2026, la cual tiene previsto " +
            "desarrollarse en Club Ejemplo (Madrid), del viernes, 18 de diciembre de 2026 al domingo, 20 de diciembre de 2026.",
            PdfCertificado.TextoCertificado(Certificado()));
        Assert.Contains("deportista ROSA FIRMADA PRUEBA y licencia", PdfCertificado.TextoCertificado(Certificado(dni: null)), StringComparison.Ordinal);
        Assert.EndsWith("tiene previsto desarrollarse del viernes, 18 de diciembre de 2026 al domingo, 20 de diciembre de 2026.",
            PdfCertificado.TextoCertificado(Certificado(lugar: null)), StringComparison.Ordinal);
        Assert.Equal("miércoles, 2 de diciembre de 2026", PdfCertificado.FechaLarga(new DateOnly(2026, 12, 2)));
    }

    [Fact]
    public void El_pdf_tiene_las_referencias_bien_las_dos_imagenes_y_el_texto()
    {
        var pdf = PdfCertificado.Crear(Certificado(), new DateOnly(2026, 12, 2));
        var texto = Encoding.Latin1.GetString(pdf);

        // Cada entrada de la tabla xref apunta al principio de su objeto.
        var xref = int.Parse(Regex.Match(texto, @"startxref\n(\d+)\n%%EOF\n$").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        var entradas = Regex.Matches(texto[xref..], @"(\d{10}) 00000 n ").Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(9, entradas.Count);
        for (var i = 0; i < entradas.Count; i++)
        {
            Assert.StartsWith($"{i + 1} 0 obj", texto[entradas[i]..], StringComparison.Ordinal);
        }
        Assert.Equal(2, Regex.Matches(texto, "/Filter /DCTDecode").Count);
        Assert.Equal(2, Regex.Matches(texto, @"/Width [1-9]\d* /Height [1-9]\d* /ColorSpace /Device").Count);

        // El contenido de la página (comprimido): el nombre, el DNI, la fecha de expedición y «nº» en WinAnsi.
        var inicio = texto.IndexOf("/FlateDecode", StringComparison.Ordinal);
        var desde = texto.IndexOf("stream\n", inicio, StringComparison.Ordinal) + 7;
        var hasta = texto.IndexOf("\nendstream", desde, StringComparison.Ordinal);
        using var z = new ZLibStream(new MemoryStream(pdf, desde, hasta - desde), CompressionMode.Decompress);
        using var lector = new StreamReader(z, Encoding.ASCII);
        // Las líneas del párrafo se escriben por separado: se juntan para buscar frases.
        var contenido = string.Join(" ", Regex.Matches(lector.ReadToEnd(), @"\(((?:\\.|[^\\)])*)\) Tj").Select(m => m.Groups[1].Value));
        Assert.Contains("ROSA FIRMADA PRUEBA", contenido, StringComparison.Ordinal);
        Assert.Contains("00000001R", contenido, StringComparison.Ordinal);
        Assert.Contains("C E R T I F I C A:", contenido, StringComparison.Ordinal);
        Assert.Contains("mi\\351rcoles, 2 de diciembre de 2026", contenido, StringComparison.Ordinal);
        Assert.Contains("n\\272 990201", contenido, StringComparison.Ordinal);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
