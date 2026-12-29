using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>Cuadros de menores partidos en A y B (28612): cada parte con su letra, como en el circuito de menores.</summary>
public class CuadrosPartidosTests
{
    [Theory]
    [InlineData("Final", "1.ª categoría · Cuadro final")]
    [InlineData("FinalA", "1.ª categoría · Cuadro final A")]
    [InlineData("FinalB", "1.ª categoría · Cuadro final B")]
    [InlineData("Consola", "1.ª categoría · Consolación")]
    [InlineData("ConsolaA", "1.ª categoría · Consolación A")]
    [InlineData("ConsolaB", "1.ª categoría · Consolación B")]
    [InlineData("GrupoA", "1.ª categoría · Grupo A")]
    public void Cada_cuadro_lleva_su_nombre(string fase, string esperado) =>
        Assert.Equal(esperado, DatosTorneo.TipoCuadro(1, fase));

    private static Api.ParejaCuadroDto P(int id) => new(id, ["Jugador " + id, "Pareja " + id], null);

    /// <summary>Un cuadro de cuatro parejas: dos partidos jugados y una última ronda con quienes los ganan.</summary>
    private static CuadroTorneo Cuadro(int nivel, string fase, int avance, string? resultado = null, bool falta = false) =>
        Assert.Single(DatosTorneo.Construir(null, [new("ALEVIN", "M", nivel, fase, "ALEVIN - MASCULINO", null,
            [
                new(avance + 1, "Penúltima", [new(null, 1, P(1), P(2), 1, "6/1 6/1", null, null, null, null, null), new(null, 2, P(3), P(4), falta ? null : 2, falta ? null : "1/6 1/6", null, null, null, null, null)]),
                new(avance, "Última", [new(null, 1, P(1), falta ? null : P(4), resultado is null ? null : 1, resultado, null, null, null, null, null)]),
            ], null, null)]).Cuadros!);

    [Theory]
    [InlineData(21, "Final", 3)]
    [InlineData(31, "Final", 3)]
    [InlineData(201, "FinalA", 2)]
    [InlineData(21, "Final", 1)]   // pasan dos parejas: no es una final
    public void En_una_previa_la_ultima_ronda_son_los_clasificados(int nivel, string fase, int avance)
    {
        var c = Cuadro(nivel, fase, avance);

        Assert.Equal("Penúltima", Assert.Single(c.Rondas).Nombre);
        Assert.Equal([1, 4], c.Clasificados.Select(p => p?.Id));
        Assert.Equal((false, 4), (c.ConFinal, c.Parejas));
    }

    [Fact]
    public void En_una_previa_a_medias_la_plaza_libre_esta_por_decidir() =>
        Assert.Equal([1, null], Cuadro(21, "Final", 3, falta: true).Clasificados.Select(p => p?.Id));

    [Theory]
    [InlineData(21, "Consola", null)]   // la consolación de una previa sí tiene final
    [InlineData(1, "Final", null)]
    [InlineData(21, "Final", "6/2 6/2")]   // si se ha jugado, es un partido
    public void Los_demas_cuadros_conservan_su_final(int nivel, string fase, string? resultado)
    {
        var c = Cuadro(nivel, fase, 1, resultado);

        Assert.Equal((2, true, null), (c.Rondas.Count, c.ConFinal, c.Pasan));
        Assert.Empty(c.Clasificados);
    }
}
