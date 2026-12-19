using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>
/// Nombres de las federaciones territoriales para la web: la API los da en mayúsculas y a veces sin tildes
/// («FEDERACION ANDALUZA DE PADEL»). Aquí, el nombre oficial bien escrito y el de su territorio, para listas y chips.
/// Una federación nueva que no esté en la tabla sale con su nombre de la API en formato título.
/// </summary>
internal static class Federaciones
{
    private static readonly Dictionary<int, (string Territorio, string Nombre)> Conocidas = new()
    {
        [1] = ("Madrid", "Federación Madrileña de Pádel"),
        [2] = ("Cataluña", "Federació Catalana de Pàdel"),
        [3] = ("País Vasco", "Federación Vasca de Pádel"),
        [6] = ("Andalucía", "Federación Andaluza de Pádel"),
        [7] = ("Asturias", "Federación de Pádel del Principado de Asturias"),
        [8] = ("Galicia", "Federación Gallega de Pádel"),
        [9] = ("Melilla", "Federación Melillense de Pádel"),
        [10] = ("Navarra", "Federación Navarra de Pádel"),
        [11] = ("Aragón", "Federación Aragonesa de Pádel"),
        [12] = ("Extremadura", "Federación Extremeña de Pádel"),
        [13] = ("Cantabria", "Federación Cántabra de Pádel"),
        [14] = ("C. Valenciana", "Federación de Pádel de la Comunitat Valenciana"),
        [15] = ("Murcia", "Federación de Pádel de la Región de Murcia"),
        [16] = ("Ceuta", "Federación de Pádel de Ceuta"),
        [17] = ("Illes Balears", "Federación de Pádel de les Illes Balears"),
        [18] = ("Canarias", "Federación Canaria de Pádel"),
        [19] = ("La Rioja", "Federación Riojana de Pádel"),
        [21] = ("Castilla y León", "Federación de Pádel de Castilla y León"),
        [22] = ("Castilla-La Mancha", "Federación de Pádel de Castilla-La Mancha"),
    };

    /// <summary>Territorio («Andalucía»); si no se conoce, la abreviatura o el nombre en formato título.</summary>
    public static string NombreCorto(FederacionDto f) =>
        Conocidas.TryGetValue(f.Id, out var c) ? c.Territorio : Titulo(f.Abreviatura ?? f.Nombre);

    /// <summary>Territorio de una federación por su id («Andalucía») o, si no se conoce, el nombre que se da.</summary>
    public static string Territorio(int? id, string nombre) => id is { } i && Conocidas.TryGetValue(i, out var c) ? c.Territorio : nombre;

    /// <summary>Nombre oficial («Federación Andaluza de Pádel»).</summary>
    public static string Nombre(FederacionDto f) =>
        Conocidas.TryGetValue(f.Id, out var c) ? c.Nombre : Titulo(f.Nombre);

    /// <summary>Nombre oficial por id (0 = FEP); si no se conoce, el que da la API en formato título.</summary>
    public static string Nombre(int id, string nombre) =>
        id == 0 ? "Federación Española de Pádel" : Conocidas.TryGetValue(id, out var c) ? c.Nombre : Titulo(nombre);

    /// <summary>
    /// Un dato de la ficha (presidencia, dirección, localidad) en formato título si la BD lo guarda todo en mayúsculas;
    /// si ya trae minúsculas, tal cual.
    /// </summary>
    public static string? SinMayusculas(string? texto) =>
        texto is null || texto.Any(char.IsLower) ? texto
            : string.Join(' ', Titulo(texto).Split(' ').Select((p, i) => i > 0 && Menores.Contains(p) ? p.ToLowerInvariant() : p));

    /// <summary>Palabras que van en minúscula dentro de un nombre o una dirección («Calle de la Paz»).</summary>
    private static readonly HashSet<string> Menores = new(StringComparer.Ordinal) { "De", "Del", "La", "Las", "Los", "El", "Y", "E" };

    private static string Titulo(string texto) =>
        CultureInfo.GetCultureInfo("es-ES").TextInfo.ToTitleCase(Formato.Texto(texto).ToLowerInvariant());
}
