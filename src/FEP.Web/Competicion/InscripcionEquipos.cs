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
    /// clubes se dan de alta hasta el cierre de los equipos y su fecha no se enseña: no vale para nada.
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

        var sinPreinscripcion = AltaClub.De(t) == AltaClub.SinPreinscripcion;
        if (!sinPreinscripcion && t.FinInscripcion is { } pre)
        {
            var que = t.FinPreinscripcionClub is null ? "Preinscripción" : "Preinscripción de clubes";
            plazos.Add(new(que, $"La {char.ToLowerInvariant(que[0])}{que[1..]} cierra en", $"{que} cerrada", pre));
        }
        if (t.FinInscripcionJugadores is { } equipos)
        {
            plazos.Add(new("Inscripción de equipos", "La inscripción de equipos cierra en", "Inscripción de equipos cerrada", equipos));
        }
        return plazos;
    }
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

    /// <summary>«Preinscripción» o «Inscripción».</summary>
    public string Titulo => char.ToUpperInvariant(Inscripcion[0]) + Inscripcion[1..];

    /// <summary>
    /// Sin preinscripción, la API da como fin del alta el cierre de los equipos y no <c>FechaPreInscripcion</c>. Si no lo dice
    /// (versión anterior, o no es de clubes) o no se sabe el torneo, los textos de siempre.
    /// </summary>
    internal static AltaClub De(TorneoDetalleDto? t) =>
        t?.FinPreinscripcionClub is { } fin && fin != t.FinInscripcion ? SinPreinscripcion : ConPreinscripcion;
}

/// <summary>Una opción de «¿Qué deseas hacer?» (molécula <c>_OpcionEquipos</c>).</summary>
/// <param name="Icono">Nombre en <see cref="Formularios.IconoFormulario"/>.</param>
public sealed record OpcionEquipos(string Icono, string Titulo, string Ayuda, string Enlace);

/// <summary>«¿Qué deseas hacer?» de un torneo por equipos con la inscripción abierta (organismo <c>_QueDeseasHacer</c>).</summary>
/// <param name="FinPreinscripcion">Cuándo terminó la preinscripción de clubes, si ya no se ofrece.</param>
public sealed record MenuEquipos(IReadOnlyList<OpcionEquipos> Opciones, DateTime? FinPreinscripcion)
{
    /// <summary>Las opciones de la ficha actual (Camp_Equipos.asp); la primera, solo en plazo.</summary>
    internal static MenuEquipos De(int idTorneo, bool preinscribir, DateTime? finPreinscripcion, AltaClub alta)
    {
        var id = idTorneo.ToString(CultureInfo.InvariantCulture);
        OpcionEquipos[] siempre =
        [
            new("lista", alta.Listado, "Comprueba que tu club ya está y si le hemos mandado la clave.", $"clubes-preinscritos?torneo={id}"),
            new("mas", "Crear un equipo nuevo", "Con la clave del club para este campeonato podrás crear equipos nuevos.", $"crear-equipo?torneo={id}"),
            new("lapiz", "Modificar, eliminar o pagar un equipo", "Busca el equipo en la lista y entra con su código, el que mandamos al responsable del club y al capitán/a.", $"torneo?id={id}#equipos-inscritos"),
        ];
        return preinscribir
            ? new([new("club", alta.Accion, alta.Ayuda, $"preinscribir-club?torneo={id}"), .. siempre], null)
            : new(siempre, finPreinscripcion);
    }
}

/// <summary>Lista de equipos con la inscripción abierta (organismo <c>_EquiposInscritos</c>): qué equipos hay, sin jugadores ni puntos.</summary>
/// <param name="Disponible">La API ha respondido; si no, una lista vacía no quiere decir que no haya equipos.</param>
public sealed record ListaEquipos(int IdTorneo, DatosTorneo Datos, bool Disponible);
