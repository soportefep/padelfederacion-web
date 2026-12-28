using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>El pago que anuncia la ficha de un torneo en «Datos clave».</summary>
public class PagoFichaTests
{
    private const string Tarjeta = "Con tarjeta al inscribirte", Instrucciones = "Según las instrucciones de la inscripción";

    [Theory]
    [InlineData("abs", "parejas", "20 €", true, Tarjeta)]
    [InlineData("abs", "parejas", "20 €", false, Instrucciones)]
    [InlineData("sil", "parejas", "20 €", true, Instrucciones)]   // Camp_Silla_intro.asp no pasa por la pasarela
    [InlineData("sil", "equipos", "20 €", true, Tarjeta)]
    [InlineData("sil", "parejas", null, true, null)]
    [InlineData("abs", "parejas", null, true, null)]
    [InlineData("abs", "parejas", "0 €", true, null)]
    [InlineData("sil", "parejas", "0 €", true, null)]
    public void El_pago_depende_de_la_cuota_y_de_como_se_inscribe(string cat, string tipo, string? cuota, bool tpv, string? esperado)
    {
        var ficha = new FichaTorneo(1, "Torneo", "Parejas", tipo, cat, "", null, null, null, null, "abierta", null, null, null,
            [new CategoriaFila("Absoluta", "Mixto", cuota, null, null, false)], [], [], [], [], [], tpv, false, 0, true);

        Assert.Equal(esperado, ficha.Pago);
    }

    [Theory]
    [InlineData("25.5", "25,5 €", Tarjeta)]
    [InlineData("0.0000", "0 €", null)]   // como la web actual: «Cuota: 0 euros»
    [InlineData("null", null, null)]
    public void La_cuota_0_se_escribe_y_no_anuncia_ningun_pago(string enApi, string? cuota, string? pago)
    {
        var torneo = JsonSerializer.Deserialize<TorneoDetalleDto>("""{"id":1,"nombre":"Torneo","tipo":"PAREJAS","modalidad":"ABSOLUTO","pagoTpv":true,"categorias":[{"id":"1","nombre":"ABSOLUTO","genero":"F","cuota":CUOTA}]}"""
            .Replace("CUOTA", enApi, StringComparison.Ordinal), JsonSerializerOptions.Web)!;

        var ficha = FichaTorneo.DesdeDetalle(torneo, null, new DateTime(2026, 12, 23));

        Assert.Equal(cuota, Assert.Single(ficha.Categorias).Cuota);
        Assert.Equal(pago, ficha.Pago);
    }

    [Theory]
    [InlineData("20 €", Instrucciones)]   // Camp_Parejas_Inclusivo_intro.asp no pasa por la pasarela
    [InlineData(null, null)]
    public void En_un_torneo_inclusivo_no_se_anuncia_el_pago_con_tarjeta(string? cuota, string? esperado)
    {
        var ficha = new FichaTorneo(1, "Torneo", "Parejas", "parejas", "abs", "", null, null, null, null, "abierta", null, null, null,
            [new CategoriaFila("Inclusivo", "Mixto", cuota, null, null, false)], [], [], [], [], [], true, false, 0, true) { Inclusivo = true };

        Assert.Equal(esperado, ficha.Pago);
    }
}
