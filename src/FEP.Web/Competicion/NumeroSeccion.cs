using System.Globalization;

namespace FEP.Web.Competicion;

/// <summary>
/// Numeración de las secciones de la ficha de un torneo («01», «02»…), compartida entre la página y sus parciales: el
/// orden de las secciones cambia según el momento del torneo y cada una toma el siguiente número.
/// </summary>
public sealed class NumeroSeccion
{
    private int n;

    /// <summary>El siguiente número («01»).</summary>
    public string Siguiente() => (++n).ToString("00", CultureInfo.InvariantCulture);

    /// <summary>El número que tomará la siguiente sección.</summary>
    public int Proximo => n + 1;
}
