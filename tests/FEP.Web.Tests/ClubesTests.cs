using System.Net;

namespace FEP.Web.Tests;

/// <summary>Buscador de clubes y ficha de club (datos inventados).</summary>
public sealed class ClubesTests
{
    private const string Provincias = """
        [{"id":28,"nombre":"MADRID","idComunidad":13},{"id":4,"nombre":"ALMERÍA","idComunidad":1},{"id":0,"nombre":"—","idComunidad":null}]
        """;

    private const string Busqueda = """
        {"total":2,"pagina":1,"limite":30,"items":[
          {"idClub":"0280001","nombre":"Club Pádel Ejemplo","idProvincia":28,"provincia":"MADRID","localidad":"ALCOBENDAS","direccion":null,
           "codigoPostal":null,"telefono":null,"email":null,"web":null,"latitud":null,"longitud":null,"renovado":true},
          {"idClub":"0280002","nombre":"Club Sin Renovar","idProvincia":28,"provincia":"MADRID","localidad":"MADRID","direccion":null,
           "codigoPostal":null,"telefono":null,"email":null,"web":null,"latitud":null,"longitud":null,"renovado":false}]}
        """;

    private const string Ficha = """
        {"idClub":"0280001","nombre":"Club Pádel Ejemplo","idProvincia":28,"provincia":"MADRID","localidad":"ALCOBENDAS",
         "direccion":"Calle Inventada 1","codigoPostal":"28100","telefonos":["910000001","600-000001"],"emails":["club@ejemplo.test"],
         "web":"www.ejemplo.test","latitud":40.5,"longitud":-3.6,"instalaciones":[{"tipo":"Cristal","pistas":6}],
         "servicios":{"escuela":true,"tpv":false,"reservaWeb":true,"reservaSms":false,"reservaTelefono":false,"organizaPartidos":false},
         "imagenes":[],"logoUrl":null}
        """;

    private static ApiFalsa Api() => ApiFalsa.ConDatos()
        .Responde("/api/v1/territorios/provincias", Provincias)
        .Responde("/api/v1/clubes?pagina=1&limite=30&renovados=true&provincia=28", Busqueda)
        .Responde("/api/v1/clubes?pagina=1&limite=30&renovados=true&federacion=1&texto=p%C3%A1del", Busqueda)
        .Responde("/api/v1/clubes/0280001", Ficha);

    private static async Task<(HttpStatusCode Estado, string Html)> PedirAsync(string ruta, ApiFalsa? api = null)
    {
        using var web = new FabricaWeb(api ?? Api());
        using var cliente = web.CreateClient();
        var r = await cliente.GetAsync(new Uri(ruta, UriKind.Relative));
        return (r.StatusCode, await r.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Sin_filtros_no_busca_y_lo_explica()
    {
        var (estado, html) = await PedirAsync("/clubes");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Clubes federados · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("Elige una federación o una provincia", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"4\">Almería</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<option value=\"0\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Por_provincia_lista_los_clubes_con_enlace_a_su_ficha()
    {
        var (_, html) = await PedirAsync("/clubes?provincia=28");

        Assert.Contains(">2 clubes</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"club?id=0280001\">", html, StringComparison.Ordinal);
        Assert.Contains("<span>Alcobendas · Madrid</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("sin renovar", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"28\" selected=\"selected\">Madrid</option>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_direccion_antigua_con_fed_y_textobuscado_busca_igual_y_solo_ofrece_sus_provincias()
    {
        var (estado, html) = await PedirAsync("/Clubes.asp?fed=1&textobuscado=p%C3%A1del");

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains(">2 clubes</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<option value=\"4\">Almería</option>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<option value=\"28\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_api_avisa_y_lleva_a_la_web_actual()
    {
        var (_, html) = await PedirAsync("/clubes?provincia=28", new ApiFalsa { Caida = true });

        Assert.Contains("Ahora mismo no podemos buscar clubes", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/club?id=0280001")]
    [InlineData("/Club.asp?id=0280001")]
    public async Task La_ficha_da_contacto_mapa_pistas_y_servicios(string ruta)
    {
        var (estado, html) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.OK, estado);
        Assert.Contains("<title>Club Pádel Ejemplo · FEP</title>", html, StringComparison.Ordinal);
        Assert.Contains("<dd>Calle Inventada 1 · 28100 Alcobendas · Madrid</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"tel:600000001\">600-000001</a>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://www.ejemplo.test\"", html, StringComparison.Ordinal);
        Assert.Contains("https://www.google.com/maps/search/?api=1&amp;query=40.5,-3.6", html, StringComparison.Ordinal);
        Assert.Contains("<small>Cristal</small><b>6</b><span>pistas</span>", html, StringComparison.Ordinal);
        Assert.Contains("<li>Escuela de pádel</li>", html, StringComparison.Ordinal);
        Assert.Contains("<li>Reserva por internet</li>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Pago con tarjeta", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/club?id=9999999")]
    [InlineData("/club?id=no%20vale")]
    [InlineData("/club")]
    public async Task Un_club_que_no_existe_o_un_codigo_raro_da_404(string ruta)
    {
        var (estado, _) = await PedirAsync(ruta);

        Assert.Equal(HttpStatusCode.NotFound, estado);
    }

    [Fact]
    public async Task El_menu_lleva_al_buscador_nuevo()
    {
        var (_, html) = await PedirAsync("/");

        Assert.Contains("<a href=\"clubes\">Clubes</a>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("padelfederacion.es/Clubes\"", html, StringComparison.Ordinal);
    }
}
