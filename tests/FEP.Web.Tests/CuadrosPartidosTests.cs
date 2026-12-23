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
}
