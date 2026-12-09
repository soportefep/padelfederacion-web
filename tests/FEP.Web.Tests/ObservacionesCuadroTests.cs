using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Las observaciones del cuadro llegan de la gestión en HTML: se pintan como texto, con correos y webs enlazados.</summary>
public sealed class ObservacionesCuadroTests
{
    private const string Html = """
        <p>
        	<span style="color: rgb(0, 0, 255);"><em>TODOS LOS/AS JUGADORES/AS DEBER&Aacute;N FIRMAR</em></span></p>
        <p>Correo Juez &Aacute;rbitro Principal: juez.prueba@example.com</p><p>&nbsp;</p><script>alert(1)</script>
        <p>M&aacute;s en www.padelfederacion.es.</p>
        """;

    [Fact]
    public void El_html_de_la_gestion_sale_en_parrafos_de_texto_sin_etiquetas()
    {
        var parrafos = Formato.Parrafos(Html);

        Assert.Equal(["TODOS LOS/AS JUGADORES/AS DEBERÁN FIRMAR", "Correo Juez Árbitro Principal: juez.prueba@example.com", "Más en www.padelfederacion.es."], parrafos);
        Assert.True(Formato.EsAviso(parrafos[0]));
        Assert.False(Formato.EsAviso(parrafos[1]));
    }

    [Fact]
    public void Los_correos_y_las_webs_son_enlaces_y_el_resto_va_codificado()
    {
        Assert.Equal(
            "Correo &lt;b&gt;: <a href=\"mailto:juez.prueba@example.com\">juez.prueba@example.com</a>",
            Formato.ConEnlaces("Correo <b>: juez.prueba@example.com").ToString());
        // (las tildes salen como entidades: se comparan ya decodificadas)
        Assert.Equal(
            "Más en <a href=\"https://www.padelfederacion.es\" target=\"_blank\" rel=\"noopener\">www.padelfederacion.es</a>.",
            System.Net.WebUtility.HtmlDecode(Formato.ConEnlaces("Más en www.padelfederacion.es.").ToString()));
    }
}
