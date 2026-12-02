using FEP.Web.Api;
using FEP.Web.Portada;

namespace FEP.Web.Tests;

/// <summary>Buscador «¿Qué estás buscando?» (menú de la BD) y barra de inscripciones de la portada.</summary>
public sealed class BuscadorPortadaTests
{
    private static async Task<string> PortadaAsync(FabricaWeb web)
    {
        using var cliente = web.CreateClient();
        return await cliente.GetStringAsync(new Uri("/", UriKind.Relative));
    }

    [Fact]
    public async Task El_menu_de_la_BD_llega_al_buscador()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());
        var html = await PortadaAsync(web);

        Assert.Contains("window.FEP_MENU = [", html, StringComparison.Ordinal);
        Assert.Contains("{\"t\":\"Calendario FEP\",\"u\":\"https://www.padelfederacion.es/CalendarioFEP\",\"g\":\"Competici\\u00F3n\"}",
            html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_API_el_buscador_se_queda_con_el_menu_de_la_pagina()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });

        Assert.DoesNotContain("window.FEP_MENU", await PortadaAsync(web), StringComparison.Ordinal);
    }

    [Fact]
    public void Solo_entran_las_opciones_con_enlace_agrupadas_por_su_opcion_madre()
    {
        OpcionMenuDto Op(int id, string texto, string? enlace, params OpcionMenuDto[] hijos) => new(id, texto, enlace, hijos);
        var menu = new[]
        {
            Op(1, "Inicio", "https://www.padelfederacion.es/Home"),
            Op(3, "Competición", null,
                Op(20, "Calendario FEP", "https://www.padelfederacion.es/CalendarioFEP"),
                Op(99, "Página &amp; nueva", "https://www.padelfederacion.es/Nueva"),
                Op(98, "Sin enlace", "#"),
                Op(97, "Repetida", "https://www.padelfederacion.es/home")),
        };

        Assert.Equal(
            [new DestinoBuscador("Inicio", "https://www.padelfederacion.es/Home", "Menú"),
             new DestinoBuscador("Calendario FEP", "https://www.padelfederacion.es/CalendarioFEP", "Competición"),
             new DestinoBuscador("Página & nueva", "https://www.padelfederacion.es/Nueva", "Competición")],
            DestinoBuscador.DesdeMenu(menu));
    }

    /// <summary>El trozo del card «Cursos de formación».</summary>
    private static string CardCursos(string html)
    {
        var inicio = html.IndexOf("Acciones_Formativas\"><span class=\"fs-n\">02", StringComparison.Ordinal);
        return html[inicio..html.IndexOf("</a>", inicio, StringComparison.Ordinal)];
    }

    [Fact]
    public async Task El_card_de_cursos_dice_cuantas_inscripciones_hay_abiertas()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());

        Assert.Contains("<span class=\"evc-insc open fs-insc\"><b>3 inscripciones abiertas</b></span>",
            CardCursos(await PortadaAsync(web)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""[{"titulo":"Uno","fechaLimiteInscripcion":"2026-12-10T23:59:00"}]""", "<b>1 inscripción abierta</b>")]
    [InlineData("[]", null)]
    public async Task Con_un_curso_en_singular_y_sin_ninguno_no_sale_el_recuadro(string json, string? esperado)
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos().Responde("/api/v1/formacion/convocatorias", json));
        var card = CardCursos(await PortadaAsync(web));

        if (esperado is null)
        {
            Assert.DoesNotContain("fs-insc", card, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(esperado, card, StringComparison.Ordinal);
        }
    }

    /// <summary>Con n cursos abiertos (los que haya), el card dice «n inscripciones abiertas»; con 1, en singular; con 0, nada.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(7)]
    [InlineData(12)]
    [InlineData(25)]
    [InlineData(100)]
    public async Task El_recuadro_cuenta_los_n_cursos_abiertos(int n)
    {
        var cursos = string.Join(',', Enumerable.Range(1, n).Select(i => $$"""{"titulo":"Curso {{i}}","fechaLimiteInscripcion":"2026-12-20T23:59:00"}"""));
        using var web = new FabricaWeb(ApiFalsa.ConDatos().Responde("/api/v1/formacion/convocatorias", $"[{cursos}]"));
        var card = CardCursos(await PortadaAsync(web));

        var esperado = n switch
        {
            0 => null,
            1 => "<b>1 inscripción abierta</b>",
            _ => $"<b>{n} inscripciones abiertas</b>",
        };
        if (esperado is null)
        {
            Assert.DoesNotContain("fs-insc", card, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(esperado, card, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Sin_API_el_card_de_cursos_sale_sin_recuadro()
    {
        using var web = new FabricaWeb(new ApiFalsa { Caida = true });

        Assert.DoesNotContain("fs-insc", CardCursos(await PortadaAsync(web)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Con_inscripciones_abiertas_la_barra_se_ve()
    {
        using var web = new FabricaWeb(ApiFalsa.ConDatos());

        Assert.Contains("<section class=\"insc\" id=\"insc\" aria-label=\"Inscripciones abiertas\">", await PortadaAsync(web), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_ninguna_inscripcion_abierta_la_barra_sale_oculta()
    {
        var api = ApiFalsa.ConDatos()
            .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&inscripcion=abierta&limite=100",
                """{"total":0,"pagina":1,"limite":100,"items":[]}""");
        using var web = new FabricaWeb(api);

        Assert.Contains("<section class=\"insc\" id=\"insc\" aria-label=\"Inscripciones abiertas\" hidden=\"hidden\">", await PortadaAsync(web), StringComparison.Ordinal);
    }
}
