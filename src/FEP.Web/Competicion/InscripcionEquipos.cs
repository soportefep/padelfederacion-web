using System.Globalization;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Plazo de un torneo tal como sale en la ficha.</summary>
/// <param name="Nombre">En «Datos clave» («Preinscripción de clubes»).</param>
/// <param name="Cuenta">Delante de la cuenta atrás («La preinscripción de clubes cierra en»).</param>
/// <param name="Cerrado">En lugar de la cuenta atrás, al llegar a cero.</param>
/// <param name="Fin">Hora de cierre, en hora de Madrid.</param>
public sealed record PlazoFicha(string Nombre, string Cuenta, string Cerrado, DateTime Fin)
{
    public string Texto => Formato.Plazo(Fin);

    /// <summary>
    /// Plazos de un torneo, por orden. En los de parejas hay uno. En los de equipos, el de la preinscripción
    /// (<c>FechaPreInscripcion</c>) y el de crear y cambiar los equipos (<c>FechaInscripcion</c>). Sin preinscripción, los
    /// clubes se dan de alta hasta el cierre de los equipos y su fecha no se enseña: no vale para nada. Tampoco en una liga.
    /// </summary>
    internal static IReadOnlyList<PlazoFicha> De(TorneoDetalleDto t)
    {
        var plazos = new List<PlazoFicha>();
        if (!string.Equals(t.Tipo?.Trim(), "EQUIPOS", StringComparison.OrdinalIgnoreCase))
        {
            if (t.FinInscripcion is { } fin)
            {
                plazos.Add(new("Fin de la inscripción", "La inscripción cierra en", "Inscripción cerrada", fin));
            }
            return plazos;
        }

        var alta = AltaClub.De(t);
        var sinPreinscripcion = alta == AltaClub.SinPreinscripcion;
        if (!sinPreinscripcion && alta != AltaClub.Liga && t.FinInscripcion is { } pre)
        {
            var que = t.FinPreinscripcionClub is null || alta.DeFederaciones ? "Preinscripción" : "Preinscripción de clubes";
            plazos.Add(new(que, $"La {char.ToLowerInvariant(que[0])}{que[1..]} cierra en", $"{que} cerrada", pre));
        }
        if (t.FinInscripcionJugadores is { } equipos)
        {
            plazos.Add(new("Inscripción de equipos", "La inscripción de equipos cierra en", "Inscripción de equipos cerrada", equipos));
        }
        return plazos;
    }
}

/// <summary>De quién son los equipos de un torneo, con las palabras que cambian en los textos (átomo de texto).</summary>
/// <param name="Nombre">«club» o «federación».</param>
/// <param name="Plural">«clubes» o «federaciones».</param>
/// <param name="El">«el club» o «la federación».</param>
/// <param name="Del">«del club» o «de la federación».</param>
/// <param name="Los">«los clubes» o «las federaciones».</param>
public sealed record TitularEquipos(string Nombre, string Plural, string El, string Del, string Los)
{
    public static TitularEquipos Club { get; } = new("club", "clubes", "el club", "del club", "los clubes");

    public static TitularEquipos Federacion { get; } = new("federación", "federaciones", "la federación", "de la federación", "las federaciones");

    /// <summary>Por <c>ClaseEquipos</c>, como la API; si no lo dice (versión anterior), clubes.</summary>
    internal static TitularEquipos De(string? claseEquipos) =>
        claseEquipos?.Trim().ToUpperInvariant() is "AUTONOMICA" or "PROVINCIAL" ? Federacion : Club;
}

/// <summary>
/// Cómo se llama dar de alta un club en un torneo por equipos. Con preinscripción (<c>Preinscripcion = S</c>), el club se
/// preinscribe; sin ella, paga sus equipos hasta el cierre de la inscripción. El proceso es el mismo (pago y clave del club):
/// solo cambian los textos, como en Camp_Equipos.asp y Camp_Equipos_Clubes.asp.
/// </summary>
/// <param name="Inscripcion">«preinscripción» o «inscripción».</param>
/// <param name="Inscribir">«preinscribir» o «inscribir».</param>
/// <param name="Inscritos">«preinscritos» o «inscritos».</param>
/// <param name="Accion">La pantalla del alta y su opción en la ficha.</param>
/// <param name="Ayuda">Debajo de la opción.</param>
/// <param name="Listado">La opción del listado de clubes.</param>
public sealed record AltaClub(string Inscripcion, string Inscribir, string Inscritos, string Accion, string Ayuda, string Listado)
{
    public static AltaClub ConPreinscripcion { get; } = new("preinscripción", "preinscribir", "preinscritos", "Preinscribir el club",
        "Lo primero: el pago de la inscripción. Recibirás la clave del club para crear los equipos.", "Ver los clubes preinscritos");

    public static AltaClub SinPreinscripcion { get; } = new("inscripción", "inscribir", "inscritos", "Realizar el pago de los equipos del club",
        "Es lo primero: al pagarlos recibirás la clave del club para crear los equipos.", "Ver los clubes que han realizado el pago");

    /// <summary>Torneo de federaciones: a ellas las da de alta la FEP y les manda la clave; en la web no se preinscriben.</summary>
    public static AltaClub Federaciones { get; } = ConPreinscripcion with
    {
        Inscritos = "preinscritas", Listado = "Ver las federaciones preinscritas", Titular = TitularEquipos.Federacion,
    };

    /// <summary>
    /// Selecciones autonómicas: federaciones, con su propio formulario (Camp_Equipos_Selecciones*.asp): cada jugador/a con su
    /// opción (licencia, nacido/a o residente). Se crean y se modifican aquí; la API dice que es una selección.
    /// </summary>
    public static AltaClub Selecciones { get; } = Federaciones with { Equipos = "Las selecciones autonómicas" };

    /// <summary>
    /// Copa de España de Ligas Autonómicas: los equipos son de clubes, pero los crea y los paga su federación. Se crean y se
    /// modifican aquí (la federación elige club, categoría y nombre); no se eliminan desde ninguna de las dos webs.
    /// </summary>
    public static AltaClub Copa { get; } = Federaciones with { EsCopa = true, ConListado = false, Equipos = "Los equipos de la Copa" };

    /// <summary>Liga de federaciones: no hay preinscripción, solo crear los equipos y modificarlos, eliminarlos o pagarlos.</summary>
    public static AltaClub Liga { get; } = Federaciones with { ConListado = false };

    /// <summary>De quién son los equipos: clubes o federaciones.</summary>
    public TitularEquipos Titular { get; init; } = TitularEquipos.Club;

    /// <summary>Los equipos se crean y se modifican en la web actual.</summary>
    public bool EnWebActual { get; init; }

    /// <summary>Con <see cref="EnWebActual"/>, qué equipos son, para decirlo en el aviso («Las selecciones autonómicas»).</summary>
    public string Equipos { get; init; } = "Los equipos de este torneo";

    /// <summary>Cada federación paga sus equipos juntos (pago-copa) y no se eliminan desde la web.</summary>
    public bool EsCopa { get; init; }

    /// <summary>Tiene listado de clubes o federaciones preinscritos (clubes-preinscritos).</summary>
    public bool ConListado { get; init; } = true;

    public bool DeFederaciones => Titular == TitularEquipos.Federacion;

    /// <summary>«Clubes preinscritos», «Clubes inscritos» o «Federaciones preinscritas».</summary>
    public string TituloListado => $"{char.ToUpperInvariant(Titular.Plural[0])}{Titular.Plural[1..]} {Inscritos}";

    /// <summary>«Preinscripción» o «Inscripción».</summary>
    public string Titulo => char.ToUpperInvariant(Inscripcion[0]) + Inscripcion[1..];

    /// <summary>
    /// Sin preinscripción, la API da como fin del alta el cierre de los equipos y no <c>FechaPreInscripcion</c>. Si no lo dice
    /// (versión anterior, o no es de clubes) o no se sabe el torneo, los textos de siempre.
    /// </summary>
    internal static AltaClub De(TorneoDetalleDto? t) =>
        t?.Copa == true ? Copa
        : t is not null && Formato.CatDeTorneo(t.Modalidad, null) == "sel" ? Selecciones
        : TitularEquipos.De(t?.ClaseEquipos) == TitularEquipos.Federacion ? t!.Liga ? Liga : Federaciones
        : t?.FinPreinscripcionClub is { } fin && fin != t.FinInscripcion ? SinPreinscripcion : ConPreinscripcion;
}

/// <summary>Una opción de «¿Qué deseas hacer?» (molécula <c>_OpcionEquipos</c>).</summary>
/// <param name="Icono">Nombre en <see cref="Formularios.IconoFormulario"/>.</param>
/// <param name="Externa">Lleva a la web actual: se avisa con la flecha.</param>
public sealed record OpcionEquipos(string Icono, string Titulo, string Ayuda, string Enlace, bool Externa = false);

/// <summary>«¿Qué deseas hacer?» de un torneo por equipos con la inscripción abierta (organismo <c>_QueDeseasHacer</c>).</summary>
/// <param name="FinPreinscripcion">Cuándo terminó la preinscripción de clubes, si ya no se ofrece.</param>
public sealed record MenuEquipos(IReadOnlyList<OpcionEquipos> Opciones, DateTime? FinPreinscripcion)
{
    /// <summary>
    /// Las opciones de la ficha actual (Camp_Equipos.asp): preinscribir, solo en plazo; y el listado de preinscritos, solo en
    /// los torneos de clubes.
    /// </summary>
    internal static MenuEquipos De(int idTorneo, bool preinscribir, DateTime? finPreinscripcion, AltaClub alta)
    {
        var id = idTorneo.ToString(CultureInfo.InvariantCulture);
        var ayudaCrear = $"Con la clave {alta.Titular.Del} para este campeonato podrás crear equipos nuevos.";
        OpcionEquipos[] equipos =
        [
            alta.EnWebActual
                ? new("mas", "Crear un equipo nuevo", $"{ayudaCrear} De momento se hace en la web actual.", Formato.EnlaceCrearEquipoWebActual(idTorneo), Externa: true)
                : new("mas", "Crear un equipo nuevo", ayudaCrear, $"crear-equipo?torneo={id}"),
            new("lapiz", alta.EsCopa ? "Modificar un equipo" : "Modificar, eliminar o pagar un equipo", $"Busca el equipo en la lista y entra con su código, el que mandamos al responsable {alta.Titular.Del} y al capitán/a.", $"torneo?id={id}#equipos-inscritos"),
        ];
        if (alta.EsCopa)
        {
            return new([.. equipos, new("tarjeta", "Pagar los equipos de una federación",
                "Elige la federación, marca sus equipos y págalos juntos, con tarjeta o por transferencia.", $"pago-copa?torneo={id}"),
                new("documento", "Mandar el Excel de posibles clasificados",
                    "Antes de tener a los clasificados, manda a la FEP con la clave de tu federación el Excel con los posibles equipos.", $"excel-copa?torneo={id}")], null);
        }

        if (alta.DeFederaciones)
        {
            return new(equipos, null);
        }

        OpcionEquipos[] siempre = [new("lista", alta.Listado, "Comprueba que tu club ya está y si le hemos mandado la clave.", $"clubes-preinscritos?torneo={id}"), .. equipos];
        return preinscribir
            ? new([new("club", alta.Accion, alta.Ayuda, $"preinscribir-club?torneo={id}"), .. siempre], null)
            : new(siempre, finPreinscripcion);
    }
}

/// <summary>Lista de equipos con la inscripción abierta (organismo <c>_EquiposInscritos</c>): qué equipos hay, sin jugadores ni puntos.</summary>
/// <param name="Disponible">La API ha respondido; si no, una lista vacía no quiere decir que no haya equipos.</param>
/// <param name="Alta">De quién son los equipos y cómo se pagan.</param>
/// <param name="Cancelado">Torneo cancelado: la lista se queda, pero ya no se admiten equipos ni pagos.</param>
public sealed record ListaEquipos(int IdTorneo, DatosTorneo Datos, bool Disponible, AltaClub Alta, bool Cancelado = false)
{
    public TitularEquipos Titular => Alta.Titular;
}
