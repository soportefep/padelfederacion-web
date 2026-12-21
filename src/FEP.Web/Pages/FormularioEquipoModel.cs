using System.Globalization;
using FEP.Web.Certificados;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Formulario de un equipo (Pages/Shared/_FormularioEquipo.cshtml): capitán/a, técnicos/as, jugadores/as y contacto. Lo
/// comparten «Crear un equipo» y «Modificar un equipo»; las licencias las comprueba siempre FEP.Api.
/// </summary>
public abstract class FormularioEquipoModel : PageModel
{
    /// <summary>Filas de jugador del formulario si el torneo no dice su máximo (como la web actual).</summary>
    public const int FilasSinMaximo = 25;

    [BindProperty] public string? TipoLicenciaCapitan { get; set; }

    [BindProperty] public string? LicenciaCapitan { get; set; }

    [BindProperty] public string? Telefono { get; set; }

    [BindProperty] public string? Email { get; set; }

    [BindProperty] public string? Observaciones { get; set; }

    [BindProperty] public List<string?> Tecnicos { get; set; } = [];

    [BindProperty] public List<string?> Jugadores { get; set; } = [];

    /// <summary>Selección: la opción de cada fila de jugador/a (<see cref="OpcionesSeleccion"/>), en el mismo orden.</summary>
    [BindProperty] public List<string?> Opciones { get; set; } = [];

    /// <summary>Selección de menores: la categoría en la que juega cada fila (JUN, CAD, INF o ALE).</summary>
    [BindProperty] public List<string?> CategoriasJuego { get; set; } = [];

    /// <summary>Copa: el club del equipo (<c>IdClub</c>), uno de los de <see cref="Copa"/>.</summary>
    [BindProperty] public string? ClubCopa { get; set; }

    /// <summary>Copa: la categoría del equipo (1 a 6).</summary>
    [BindProperty] public string? CategoriaCopa { get; set; }

    /// <summary>Copa: el nombre del equipo.</summary>
    [BindProperty] public string? NombreEquipoCopa { get; set; }

    /// <summary>Resultado de la última comprobación o guardado.</summary>
    public ResultadoModificacionWeb? Resultado { get; protected set; }

    public string? Error { get; protected set; }

    /// <summary>Cómo se llama dar de alta al club o a la federación en este torneo, y de quién son los equipos.</summary>
    public Competicion.AltaClub Alta { get; protected set; } = Competicion.AltaClub.ConPreinscripcion;

    /// <summary>Licencias que no son un número (antes de llamar a la API).</summary>
    public List<string> ErroresFormulario { get; } = [];

    /// <summary>El equipo tal como está inscrito; <c>null</c> si es nuevo.</summary>
    public virtual EquipoEdicionWeb? Inscrito => null;

    /// <summary>El capitán/a tiene que ser técnico/a.</summary>
    public abstract bool CapitanEsTecnico { get; }

    /// <summary>Selección autonómica: cada jugador/a con su opción; <c>null</c> en el resto.</summary>
    public abstract SeleccionEquipoWeb? Seleccion { get; }

    /// <summary>
    /// Circuito de silla de ruedas (Camp_Equipos_SillaNuevo.asp): los jugadores/as van con su licencia de silla, sin categoría y
    /// con los puntos del ranking de silla.
    /// </summary>
    public virtual bool Silla => false;

    /// <summary>Copa: los clubes y categorías que puede elegir la federación; <c>null</c> en el resto.</summary>
    public virtual CopaEquipoWeb? Copa => null;

    /// <summary>La categoría de la Copa elegida, como número; <c>null</c> si no hay.</summary>
    protected int? CategoriaCopaElegida => Numero(CategoriaCopa);

    /// <summary>El club de la Copa elegido; <c>null</c> si no hay.</summary>
    protected string? ClubCopaElegido => string.IsNullOrWhiteSpace(ClubCopa) ? null : ClubCopa.Trim();

    /// <summary>Mínimo de jugadores para participar, si lo hay. Solo se avisa, como en la web actual.</summary>
    public virtual int? MinJugadores => null;

    /// <summary>Máximo de jugadores por equipo del torneo, si lo hay.</summary>
    public abstract int? MaxJugadores { get; }

    /// <summary>Filas de jugador del formulario: el máximo del torneo (o 25), y nunca menos de las que ya hay.</summary>
    public int FilasJugadores => Math.Max(MaxJugadores is > 0 and var m ? m : FilasSinMaximo, Jugadores.Count);

    public int JugadoresEscritos => Jugadores.Count(j => !string.IsNullOrWhiteSpace(j));

    public int TecnicosEscritos => Tecnicos.Count(t => !string.IsNullOrWhiteSpace(t));

    /// <summary>El nombre que sale junto a la licencia: el de la última comprobación o el del equipo.</summary>
    public (string? Nombre, string? Categoria, decimal? Puntos, string? Error, bool Nuevo) Jugador(string? licencia) =>
        int.TryParse(licencia, NumberStyles.None, CultureInfo.InvariantCulture, out var l)
            ? Resultado?.Jugadores.FirstOrDefault(j => j.Licencia == l) is { } r ? (r.Nombre, r.Categoria, r.Puntos, r.Error, r.Nuevo)
            : Inscrito?.Jugadores.FirstOrDefault(j => j.Licencia == l) is { } j ? (j.Nombre, j.Categoria, j.Puntos, null, false)
            : (null, null, null, null, true)
            : (null, null, null, null, false);

    /// <summary>El nombre (o el error) de un técnico/a de la última comprobación o del equipo.</summary>
    public (string? Nombre, string? Error) Tecnico(string? licencia) =>
        int.TryParse(licencia, NumberStyles.None, CultureInfo.InvariantCulture, out var l)
            ? Resultado?.Tecnicos.FirstOrDefault(t => t.Licencia == l) is { } r ? (r.Nombre, r.Error)
            : (Inscrito?.Tecnicos.FirstOrDefault(t => t.Licencia == l)?.Nombre, null)
            : (null, null);

    /// <summary>Las iniciales (dos) de un nombre, para el círculo de cada persona.</summary>
#pragma warning disable CA1822 // se usa desde la vista
    public string Iniciales(string nombre) =>
        string.Concat(nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
#pragma warning restore CA1822

    /// <summary>Las licencias escritas, como números; <c>null</c> (con el motivo en <see cref="ErroresFormulario"/>) si alguna no lo es.</summary>
    protected (int? Capitan, List<int> Tecnicos, List<int> Jugadores)? LeerLicencias()
    {
        var tecnicos = Licencias(Tecnicos, "técnico/a");
        var jugadores = Licencias(Jugadores, "jugador/a");
        int? capitan = null;
        if (!string.IsNullOrWhiteSpace(LicenciaCapitan))
        {
            capitan = Numero(LicenciaCapitan);
            if (capitan is null)
            {
                ErroresFormulario.Add($"La licencia del capitán/a «{LicenciaCapitan.Trim()}» no es un número.");
            }
        }
        return ErroresFormulario.Count > 0 ? null : (capitan, tecnicos, jugadores);
    }

    /// <summary>Las opciones de una selección, como Camp_Equipos_Selecciones.asp (<c>opcN</c>): valor que se guarda y texto.</summary>
    public static IReadOnlyList<(string Valor, string Texto)> OpcionesSeleccion(string anios) =>
        [("Licencia_36_meses", $"Licencia años {anios}"), ("Nacido_Comunidad", "Nacido/a en la comunidad"), ("Residente", "Residente los últimos 12 meses")];

    /// <summary>Las categorías de juego de una selección de menores (<c>catN</c>).</summary>
    public static IReadOnlyList<(string Valor, string Texto)> CategoriasDeJuego { get; } =
        [("JUN", "Junior"), ("CAD", "Cadete"), ("INF", "Infantil"), ("ALE", "Alevín")];

    /// <summary>
    /// La opción y la categoría de juego de cada licencia escrita, en el orden de <see cref="LeerLicencias"/>: solo las filas con
    /// licencia. Fuera de las selecciones, <c>null</c>, y la API no las pide.
    /// </summary>
    protected (List<string?> Opciones, List<string?> Categorias)? LeerSeleccion()
    {
        if (Seleccion is null)
        {
            return null;
        }

        List<string?> opciones = [], categorias = [];
        for (var i = 0; i < Jugadores.Count; i++)
        {
            if (!string.IsNullOrWhiteSpace(Jugadores[i]))
            {
                opciones.Add(Valor(Opciones, i));
                categorias.Add(Seleccion.ConCategoriaJuego ? Valor(CategoriasJuego, i) : null);
            }
        }
        return (opciones, categorias);
    }

    private static string? Valor(List<string?> lista, int i) => i < lista.Count && !string.IsNullOrWhiteSpace(lista[i]) ? lista[i]!.Trim() : null;

    private List<int> Licencias(List<string?> valores, string quien)
    {
        List<int> licencias = [];
        foreach (var v in valores.Where(v => !string.IsNullOrWhiteSpace(v)))
        {
            if (Numero(v) is { } l)
            {
                licencias.Add(l);
            }
            else
            {
                ErroresFormulario.Add($"La licencia de {quien} «{v!.Trim()}» no es un número.");
            }
        }
        return licencias;
    }

    private static int? Numero(string? v) =>
        int.TryParse(v?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0 ? n : null;
}
