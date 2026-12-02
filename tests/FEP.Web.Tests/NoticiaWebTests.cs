using FEP.Web.Api;
using FEP.Web.Portada;

namespace FEP.Web.Tests;

public sealed class NoticiaWebTests
{
    [Theory]
    [InlineData("Selección Española", "Selección")]
    [InlineData("SELECCION", "Selección")]
    [InlineData("Circuito de Menores", "Menores")]
    [InlineData("Veteranos +45", "Veteranos")]
    [InlineData("Campeonato Absoluto", "Absoluto")]
    [InlineData("Institucional", "FEP")]
    public void La_categoria_sale_de_las_etiquetas_sin_tildes_ni_mayusculas(string etiqueta, string esperada) =>
        Assert.Equal(esperada, NoticiaWeb.Categoria([etiqueta]));

    [Fact]
    public void Sin_etiquetas_ni_titulo_la_categoria_es_FEP() => Assert.Equal("FEP", NoticiaWeb.Categoria(null));

    /// <summary>Las 24 últimas noticias reales (02/12/2026), todas sin etiquetas: la categoría sale del título.</summary>
    [Theory]
    [InlineData("La Copa de España de Ligas Autonómicas de Veteranos define su cuadro de honor", "Veteranos")]
    [InlineData("Zaragoza acoge la primera edición de la Copa de Ligas Autonómicas de Veteranos", "Veteranos")]
    [InlineData("Primeros campeones de la Copa de España de Ligas Autonómicas Plata HEAD", "Absoluto")]
    [InlineData("El Master Final de Menores corona en Mérida a las mejores parejas del Circuito Nacional", "Menores")]
    [InlineData("Madrid acoge la Copa de España de Ligas Autonómicas Plata HEAD", "Absoluto")]
    [InlineData("Las promesas del pádel español disputan el Máster Final de Menores Babolat", "Menores")]
    [InlineData("Javier Rodríguez Piris presenta al presidente del COE las dos Copas del Mundo", "Selección")]
    [InlineData("El Prat corona a los campeones de la Copa de España de Ligas Autonómicas HEAD", "Absoluto")]
    [InlineData("Barcelona reúne a los mejores equipos de las ligas autonómicas en la VI Copa de España HEAD 2026", "Absoluto")]
    [InlineData("La FEP rompe todos los registros: 45 millones de visualizaciones durante el FIP WORLD CUP 2026", "Selección")]
    [InlineData("El futuro del pádel español brilla en Aragón tras un Campeonato de España Infantil y Junior de récord", "Menores")]
    [InlineData("HISTÓRICO DOBLETE EN QATAR", "Selección")]
    [InlineData("¡Estamos en la Final del FIP World Cup 2026!", "Selección")]
    [InlineData("¡España saluda a las semis!", "FEP")]
    [InlineData("España ya está en cuartos de final del Mundial de Qatar con un doble pleno ante Brasil y Emiratos Árabes", "Selección")]
    [InlineData("España impone su ley en Qatar: doble pleno ante Gran Bretaña y Paraguay", "Selección")]
    [InlineData("10 equipos y 888 deportistas en el Campeonatos de España por equipos Infantil y Junior", "Menores")]
    [InlineData("¡Arrancó el sueño mundialista de España en Qatar con un doble triunfo!", "Selección")]
    [InlineData("La Federación Española presenta su expedición para la FIP World Cup 2026 de Qatar", "Selección")]
    [InlineData("Javi Leal, convocado para el FIP World Cup 2026 de Qatar ante la baja médica de Alejandro Galán", "Selección")]
    [InlineData("La FEP y TacticBo unen fuerzas para llevar la innovación táctica al FIP World Cup de Qatar 2026", "Selección")]
    [InlineData("La Federación Española de Pádel bate su récord histórico de licencias y consolida su liderazgo mundial", "FEP")]
    [InlineData("La Federación Española de Pádel y Aspire Zone Foundation firman un acuerdo de colaboración hasta 2028", "FEP")]
    [InlineData("‘Road to Qatar’: una serie de cuatro episodios que descubre el lado más humano de la Selección", "Selección")]
    public void Sin_etiquetas_la_categoria_sale_del_titulo(string titulo, string esperada) =>
        Assert.Equal(esperada, NoticiaWeb.Categoria([], titulo));

    [Fact]
    public void La_etiqueta_manda_sobre_el_titulo() =>
        Assert.Equal("Menores", NoticiaWeb.Categoria(["Menores"], "La Selección en Qatar"));

    [Theory]
    [InlineData("XXIII Cto. España por Selecciones Autonómicas de Menores", "Menores")]
    [InlineData("XX Cto. de España por Selecciones Autonómicas Absolutas", "Absoluto")]
    [InlineData("La selección española, campeona de Europa", "Selección")]
    public void Las_selecciones_autonomicas_no_son_la_Seleccion_Espanola(string titulo, string esperada) =>
        Assert.Equal(esperada, NoticiaWeb.Categoria(null, titulo));

    [Fact]
    public void Una_etiqueta_de_video_marca_la_noticia_como_video() =>
        Assert.True(NoticiaWeb.EsVideo(["FEP", "Vídeo"]));

    [Fact]
    public void El_enlace_es_el_de_la_API_y_si_no_hay_la_noticia_en_la_web_actual()
    {
        var noticias = NoticiaWeb.DesdeApi(
        [
            new(1, "Externa", null, new DateTime(2026, 12, 1), null, "https://otra.example/n", true, []),
            new(2, "Solo titular", null, new DateTime(2026, 12, 1), null, null, false, []),
        ]);

        Assert.Equal("https://otra.example/n", noticias[0].Url);
        Assert.Equal("https://www.padelfederacion.es/noticia.asp?Idnoticia=2", noticias[1].Url);
        Assert.Equal("assets/img/logo-fep-negativo.svg", noticias[1].Img);
        Assert.Equal("", noticias[1].Resumen);
        Assert.Equal("2026-12-01", noticias[0].Fecha);
    }

    [Fact]
    public void Las_noticias_sin_fecha_no_se_pintan() =>
        Assert.Empty(NoticiaWeb.DesdeApi([new NoticiaResumenDto(1, "Sin fecha", null, null, null, null, false, [])]));
}
