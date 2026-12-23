namespace FEP.Web.Competicion;

/// <summary>
/// Fases previas del Campeonato de España de Menores de 2021 (la página CEM-2021 de la web del circuito): el único año que se
/// jugó así. La API no las da en el listado, como Campeonatos.asp (son las del torneo ligado 19721), pero su ficha sí se abre.
/// </summary>
public static class FasesPreviasMenores
{
    public const int Anio = 2021;

    /// <summary>Torneo del que colgaban todas; no tiene ficha propia.</summary>
    public const int TorneoPadre = 19721;

    public const string Pagina = "circuito-menores?anio=2021#fases-previas";

    public static IReadOnlyList<(int Id, string Nombre, string Lugar, string Fechas)> Todas { get; } =
    [
        (19725, "Andalucía y Ceuta", "Alcalá de Guadaíra", "5-11 jul"),
        (19730, "Aragón", "Zaragoza", "5-11 jul"),
        (19726, "Asturias", "Oviedo", "5-11 jul"),
        (19736, "Baleares", "Es Pont d'Inca", "5-11 jul"),
        (19737, "Canarias", "Las Palmas", "5-11 jul"),
        (19732, "Cantabria", "Santa Cruz de Bezana", "5-11 jul"),
        (19740, "Castilla-La Mancha", "Albacete", "5-11 jul"),
        (19739, "Castilla y León", "Ávila", "5-11 jul"),
        (19723, "Cataluña", "Barcelona", "5-11 jul"),
        (19733, "Comunidad Valenciana", "Castellón de la Plana", "5-11 jul"),
        (19731, "Extremadura", "Badajoz", "5-11 jul"),
        (19727, "Galicia", "Narón", "5-11 jul"),
        (19722, "Madrid", "Madrid", "5-11 jul"),
        (19728, "Melilla", "Melilla", "5-11 jul"),
        (19734, "Región de Murcia", "Murcia", "5-11 jul"),
        (19729, "Navarra y La Rioja", "Pamplona", "28 jun-4 jul"),
        (19724, "País Vasco", "Getxo", "5-11 jul"),
    ];
}
