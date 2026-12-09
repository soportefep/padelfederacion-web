using FEP.Web.Portada;

namespace FEP.Web.Tests;

/// <summary>Carrusel de la portada: el destacado del Mundial fijo y detrás las últimas noticias con foto.</summary>
public sealed class DestacadosPortadaTests
{
    private static NoticiaWeb Noticia(int id, string fecha, string img = "https://www.padelfederacion.es/n.jpg", bool video = false) =>
        new(id, fecha, "Menores", img, $"Titular {id}", $"Resumen {id}", video, $"https://www.padelfederacion.es/noticia.asp?Idnoticia={id}");

    [Fact]
    public void El_primero_es_el_fijo_y_detras_las_tres_noticias_mas_recientes()
    {
        var d = DestacadosPortada.Desde(
        [
            Noticia(10, "2026-11-01"), Noticia(14, "2026-12-03"), Noticia(12, "2026-12-01"),
            Noticia(13, "2026-12-03"), Noticia(11, "2026-11-20"),
        ]);

        Assert.Equal(4, d.Count);
        Assert.Same(DestacadosPortada.Fijo, d[0]);
        Assert.Equal(["Titular 14", "Titular 13", "Titular 12"], d.Skip(1).Select(x => x.Lineas.Single()));
        Assert.Equal("Menores · 3 dic 2026", d[1].Antetitulo);
        Assert.Equal("Leer la noticia", d[1].Boton);
        Assert.Equal("https://www.padelfederacion.es/n.jpg", d[1].Foto);
        Assert.Null(d[1].FotoRespaldo);
    }

    [Fact]
    public void No_repite_la_noticia_del_fijo_ni_usa_noticias_sin_foto()
    {
        var d = DestacadosPortada.Desde(
        [
            Noticia(2976, "2026-12-04"), Noticia(20, "2026-12-03", img: "assets/img/logo-fep-negativo.svg"),
            Noticia(21, "2026-12-02", video: true),
        ]);

        Assert.Equal(2, d.Count);
        Assert.Equal("Titular 21", d[1].Lineas.Single());
        Assert.Equal("Ver el vídeo", d[1].Boton);
    }

    [Fact]
    public void Sin_noticias_quedan_el_fijo_y_el_respaldo()
    {
        Assert.Equal([DestacadosPortada.Fijo, .. DestacadosPortada.Respaldo], DestacadosPortada.Desde(null));
        Assert.Equal([DestacadosPortada.Fijo, .. DestacadosPortada.Respaldo], DestacadosPortada.Desde([]));
    }

    [Fact]
    public async Task La_portada_pinta_el_fijo_y_la_ultima_noticia_de_la_API()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        using var cliente = web.CreateClient();
        var html = await cliente.GetStringAsync(new Uri("/", UriKind.Relative));

        Assert.Contains("<div class=\"kicker\" id=\"hK\">FIP World Cup · Qatar 2026</div>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"l1\">Histórico doblete</span> <span class=\"l2\">Campeones</span> <span class=\"l3\">del mundo</span>", html, StringComparison.Ordinal);
        // La 3001 tiene foto; la 3000 no (trae el logo) y no entra.
        Assert.Contains("id=\"hTab2\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"oc-tt\">España gana la final de prueba</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"hTab3\"", html, StringComparison.Ordinal);
        Assert.Contains("window.FEP_HERO = [{\"k\":\"FIP World Cup", html, StringComparison.Ordinal);
    }
}
