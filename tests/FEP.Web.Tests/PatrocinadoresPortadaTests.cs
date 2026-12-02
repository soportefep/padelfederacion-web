namespace FEP.Web.Tests;

/// <summary>Franjas de patrocinadores de la portada, desde la API (columna Nivel).</summary>
public sealed class PatrocinadoresPortadaTests
{
    private static async Task<string> PortadaAsync(FabricaWeb web)
    {
        using var cliente = web.CreateClient();
        return await cliente.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    /// <summary>El trozo de HTML de una franja (de su título al cierre de su lista).</summary>
    private static string Franja(string html, string idTitulo)
    {
        var inicio = html.IndexOf($"id=\"{idTitulo}\"", StringComparison.Ordinal);
        return html[inicio..html.IndexOf("</ul>", inicio, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task Con_niveles_cada_logo_va_a_su_franja_y_los_que_no_tienen_nivel_a_Patrocinadores()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("<a class=\"patro-tile\" href=\"https://principal.example\" target=\"_blank\" rel=\"noopener sponsored\" title=\"Marca Principal\"><img src=\"https://www.padelfederacion.es/refs/images/banners/principal.png\" alt=\"Marca Principal\"",
            Franja(html, "patro-principales-t"), StringComparison.Ordinal);
        // Sin web: solo el logo.
        Assert.Contains("<span class=\"patro-tile\" title=\"Marca Sin Nivel\">", Franja(html, "patro-secundarios-t"), StringComparison.Ordinal);
        Assert.Contains("Césped Homologado", Franja(html, "patro-homologados-t"), StringComparison.Ordinal);
        // Sin logo no se pinta, y las barras recortadas de la maqueta ya no salen.
        Assert.DoesNotContain("Sin Logo", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<image href=\"assets/img/patrocinadores/barrapatro", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_ninguno_tiene_nivel_todavia_siguen_las_barras_de_la_maqueta()
    {
        var api = ApiFalsa.ConDatos().Responde("/api/v1/contenidos/patrocinadores", """
            [{"nombre":"Iberdrola","tipo":"patrocinador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/iberdrola.jpg","enlace":"https://www.iberdrola.com","orden":2}]
            """);
        using var web = new FabricaWeb(api);
        var html = await PortadaAsync(web);

        Assert.Contains("<image href=\"assets/img/patrocinadores/barrapatroa5.jpg\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("iberdrola.jpg", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_API_siguen_las_barras_de_la_maqueta()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });

        Assert.Contains("<image href=\"assets/img/patrocinadores/barrapatroa5.jpg\"", await PortadaAsync(web), StringComparison.Ordinal);
    }
}
