using FEP.Web.Competicion;

namespace FEP.Web.Tests;

/// <summary>«Quién puede inscribirse»: comunidad o provincia que se admite, con los nombres como están en la base de datos.</summary>
public sealed class RequisitosTests
{
    [Theory]
    [InlineData("ARAGÓN", "Aragón")]
    [InlineData("LA RIOJA", "La Rioja")]
    [InlineData("C.VALENCIANA", "la Comunidad Valenciana")]
    [InlineData("CASTILLA LA MANCHA", "Castilla-La Mancha")]
    [InlineData("CASTILLA LEÓN", "Castilla y León")]
    [InlineData("PAIS VASCO ", "País Vasco")]
    [InlineData("Madrid", "Madrid")]
    public void La_comunidad_sale_bien_escrita_aunque_este_en_mayusculas(string enLaBase, string sale) =>
        Assert.Equal([$"El club de la licencia tiene que ser de {sale}; hay que residir en {sale}."],
            RequisitoTerritorio.Lineas([new("Absoluta", enLaBase, enLaBase, null, null)]));

    [Theory]
    [InlineData("STA CRUZ DE TENERIFE", "Santa Cruz de Tenerife")]
    [InlineData("A CORUÑA", "A Coruña")]
    [InlineData("LAS PALMAS", "Las Palmas")]
    [InlineData("JAEN", "Jaén")]
    public void La_provincia_tambien(string enLaBase, string sale) =>
        Assert.Equal([$"Hay que residir en la provincia de {sale}."], RequisitoTerritorio.Lineas([new("Absoluta", null, null, enLaBase, null)]));

    [Fact]
    public void Sin_restriccion_no_dice_nada() => Assert.Empty(RequisitoTerritorio.Lineas([new("Absoluta", null, " ", null, null)]));
}
