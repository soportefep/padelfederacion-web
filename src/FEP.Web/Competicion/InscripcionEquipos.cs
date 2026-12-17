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

        var sinPreinscripcion = t.FinPreinscripcionClub is { } alta && alta != t.FinInscripcion;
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

/// <summary>Una opción de «¿Qué deseas hacer?» (molécula <c>_OpcionEquipos</c>).</summary>
/// <param name="Icono">Nombre en <see cref="Formularios.IconoFormulario"/>.</param>
public sealed record OpcionEquipos(string Icono, string Titulo, string Ayuda, string Enlace);

/// <summary>«¿Qué deseas hacer?» de un torneo por equipos con la inscripción abierta (organismo <c>_QueDeseasHacer</c>).</summary>
/// <param name="FinPreinscripcion">Cuándo terminó la preinscripción de clubes, si ya no se ofrece.</param>
public sealed record MenuEquipos(IReadOnlyList<OpcionEquipos> Opciones, DateTime? FinPreinscripcion)
{
    /// <summary>Las opciones de la ficha actual (Camp_Equipos.asp); la primera, solo en plazo.</summary>
    internal static MenuEquipos De(int idTorneo, bool preinscribir, DateTime? finPreinscripcion)
    {
        var id = idTorneo.ToString(CultureInfo.InvariantCulture);
        OpcionEquipos[] siempre =
        [
            new("lista", "Ver los clubes preinscritos", "Comprueba que tu club ya está y si le hemos mandado la clave.", $"clubes-preinscritos?torneo={id}"),
            new("mas", "Crear un equipo nuevo", "Con la clave del club para este campeonato podrás crear equipos nuevos.", $"crear-equipo?torneo={id}"),
            new("lapiz", "Modificar, eliminar o pagar un equipo", "Busca el equipo en la lista y entra con su código, el que mandamos al responsable del club y al capitán/a.", $"torneo?id={id}#equipos-inscritos"),
        ];
        return preinscribir
            ? new([new("club", "Preinscribir el club", "Lo primero: el pago de la inscripción. Recibirás la clave del club para crear los equipos.", $"preinscribir-club?torneo={id}"), .. siempre], null)
            : new(siempre, finPreinscripcion);
    }
}

/// <summary>Lista de equipos con la inscripción abierta (organismo <c>_EquiposInscritos</c>): qué equipos hay, sin jugadores ni puntos.</summary>
/// <param name="Disponible">La API ha respondido; si no, una lista vacía no quiere decir que no haya equipos.</param>
public sealed record ListaEquipos(int IdTorneo, DatosTorneo Datos, bool Disponible);
