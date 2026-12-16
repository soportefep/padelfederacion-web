using System.Text.RegularExpressions;
using FEP.Web.Api;

namespace FEP.Web.Competicion;

/// <summary>Marcador on-line de un partido, con el partido al que corresponde si se sabe.</summary>
/// <param name="Url">Página del marcador en directo (iframe de la web actual: <c>ArbitrajeCtoFep.asp?Id=…</c>).</param>
/// <param name="Partido">Su partido en los cuadros, si el <c>idPartido</c> lleva a uno solo.</param>
public sealed record MarcadorDirecto(string Url, PartidoFila? Partido)
{
    public string Titulo => Partido is { } p ? DirectoTorneo.Enfrentamiento(p) : "Partido sin identificar";

    public string? Ancla => Partido?.IdPartido is { } id ? $"marcador-{id}" : null;
}

/// <summary>Estado de un partido en la programación de la retransmisión.</summary>
public enum EstadoEmision
{
    /// <summary>Se está jugando: tiene marcador on-line y aún no tiene resultado.</summary>
    EnJuego,

    /// <summary>Por jugar.</summary>
    Proximo,

    /// <summary>Ya jugado (se puede ver la grabación en el canal).</summary>
    Emitido,
}

/// <summary>Partido de la programación de la retransmisión, con su estado y su marcador si lo tiene.</summary>
public sealed record EmisionPartido(PartidoFila Partido, EstadoEmision Estado, MarcadorDirecto? Marcador)
{
    public string Titulo => DirectoTorneo.Enfrentamiento(Partido);

    public string Dia => Partido.Horario?.ToString("ddd d MMM", Formato.Es).Replace(".", "") ?? "Por confirmar";

    public string? Hora => Partido.Horario?.ToString("HH:mm", Formato.Es);

    /// <summary>Marcador desde la pareja 1 («6-3 6-4»), o el resultado tal cual.</summary>
    public string? Resultado => Partido.Juegos1 is { } j1 && Partido.Juegos2 is { } j2
        ? string.Join(" ", j1.Zip(j2, (a, b) => $"{a.Valor}-{b.Valor}"))
        : Partido.Jugado ? Partido.Resultado : null;
}

/// <summary>
/// Sección «Directo» de la ficha (antes «Marcadores on-line» de Camp_Parejas, Camp_Equipos y Camp_Silla, más los vídeos que
/// se ponían a mano): el reproductor (vídeo del torneo o el canal de YouTube de la FEP), la programación de los partidos
/// retransmitidos (<c>VS</c> de los horarios) con su estado, y los marcadores en directo.
/// </summary>
/// <param name="VideoId">Vídeo de YouTube del torneo (de la gestión), si lo hay.</param>
/// <param name="Programa">Partidos retransmitidos: primero los que se juegan, luego los próximos por hora y al final los emitidos.</param>
public sealed partial record DirectoTorneo(string? VideoId, IReadOnlyList<MarcadorDirecto> Marcadores, IReadOnlyList<EmisionPartido> Programa)
{
    /// <summary>Canal de YouTube de la FEP; <c>/live</c> lleva a la emisión en directo si la hay.</summary>
    public const string Canal = "https://www.youtube.com/@FedEspPadel";

    public static readonly DirectoTorneo Vacio = new(null, [], []);

    /// <summary>Torneo ya terminado: la sección y el botón dicen «Retransmitido», no «Directo», y no se ofrece el directo.</summary>
    public bool Finalizado { get; init; }

    /// <summary>«Directo» mientras se juega; «Retransmitido» con el torneo terminado.</summary>
    public string Titulo => Finalizado ? "Retransmitido" : "Directo";

    public bool HayAlgo => Principal is not null || Marcadores.Count > 0 || Programa.Count > 0;

    /// <summary>Marcadores de partidos que aún no tienen resultado (lo que está «en juego»).</summary>
    public int EnJuego => Marcadores.Count(m => m.Partido is not { Jugado: true });

    /// <summary>Próximo partido retransmitido (el primero por jugar).</summary>
    public EmisionPartido? Siguiente => Programa.FirstOrDefault(e => e.Estado == EstadoEmision.Proximo);

    public string? VideoUrl => Principal is { } v ? Ver(v) : null;

    /// <summary>
    /// Vídeo del reproductor: la retransmisión del partido que se está jugando; si no, el vídeo del torneo; si no, la del
    /// siguiente partido (emisión programada) o la del último emitido.
    /// </summary>
    public string? Principal => DestacadoPartido?.Partido.VideoId ?? VideoId;

    /// <summary>Partido cuya retransmisión sale en el reproductor (<c>null</c> si sale el vídeo del torneo o ninguno).</summary>
    public EmisionPartido? DestacadoPartido =>
        Programa.FirstOrDefault(e => e.Estado == EstadoEmision.EnJuego && e.Partido.VideoId is not null)
        ?? (VideoId is not null ? null
            : Programa.FirstOrDefault(e => e.Estado == EstadoEmision.Proximo && e.Partido.VideoId is not null)
              ?? Programa.FirstOrDefault(e => e.Estado == EstadoEmision.Emitido && e.Partido.VideoId is not null));

    /// <summary>Texto sobre la carátula del reproductor.</summary>
    public string RotuloPrincipal => DestacadoPartido is { } d
        ? (d.Estado switch { EstadoEmision.EnJuego => "En directo · ", EstadoEmision.Proximo => "Próxima emisión · ", _ => "Grabación · " }) + d.Titulo
        : "Vídeo del torneo";

    /// <summary>Carátula del vídeo (la sirve YouTube para cualquier vídeo público).</summary>
    public string? Caratula => Principal is { } v ? CaratulaDe(v) : null;

    /// <summary>Carátula de respaldo (no todos los vídeos tienen la de alta resolución).</summary>
    public string? CaratulaRespaldo => Principal is { } v ? $"https://i.ytimg.com/vi/{v}/hqdefault.jpg" : null;

    /// <summary>Reproductor sin cookies hasta que se pulsa (se carga al pulsar la carátula).</summary>
    public string? Reproductor => Principal is { } v ? Embed(v) : null;

    public static string Ver(string id) => $"https://www.youtube.com/watch?v={id}";

    public static string CaratulaDe(string id) => $"https://i.ytimg.com/vi/{id}/maxresdefault.jpg";

    public static string Embed(string id) => $"https://www.youtube-nocookie.com/embed/{id}?autoplay=1&rel=0";

    /// <summary>
    /// Programación por días, en orden (viernes, sábado, domingo…), con los partidos de cada día por hora; los que no
    /// tienen horario, al final («Por confirmar»).
    /// </summary>
    public IReadOnlyList<DiaEmision> PorDias => [.. Programa
        .GroupBy(e => e.Partido.Horario is { } h ? DateOnly.FromDateTime(h.DateTime) : (DateOnly?)null)
        .OrderBy(g => g.Key ?? DateOnly.MaxValue)
        .Select(g => new DiaEmision(g.Key, [.. g.OrderBy(e => e.Partido.Horario?.ToUnixTimeSeconds() ?? long.MaxValue)
            .ThenBy(e => e.Partido.Cuadro, StringComparer.Ordinal).ThenBy(e => e.Partido.Posicion)]))];

    /// <summary>«Pareja 1 vs Pareja 2» (o «Por decidir»).</summary>
    public static string Enfrentamiento(PartidoFila p) =>
        string.Join(" vs ", new[] { p.Pareja1, p.Pareja2 }.Select(x => x?.Nombres ?? "Por decidir"));

    /// <param name="cancelado">Torneo cancelado: no hay directo.</param>
    /// <param name="hoy">Hoy (Madrid): un partido de un día pasado ya se emitió aunque no tenga resultado.</param>
    internal static DirectoTorneo Construir(TorneoDetalleDto? torneo, DatosTorneo datos, bool cancelado = false, DateOnly? hoy = null)
    {
        if (cancelado || torneo is null)
        {
            return Vacio;
        }

        var partidos = (datos.Cuadros ?? []).SelectMany(c => c.Rondas).SelectMany(r => r.Partidos).ToList();
        var porId = partidos.Where(p => p.IdPartido is not null).GroupBy(p => p.IdPartido!.Value)
            .Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
        var marcadores = (torneo.Marcadores ?? [])
            .Where(m => Uri.TryCreate(m.Url, UriKind.Absolute, out var u) && u.Scheme == "https")
            .Select(m => new MarcadorDirecto(m.Url, m.IdPartido is { } id ? porId.GetValueOrDefault(id) : null))
            .Where(m => m.Partido is not { Jugado: true })   // con resultado ya no está en juego
            // Un partido puede tener varios marcadores (la gestión lo creó dos veces): uno por partido, el último creado.
            .DistinctBy(m => m.Url)
            .GroupBy(m => (object?)m.Partido ?? m.Url, ReferenceEqualityComparer.Instance)
            .Select(g => g.Last())
            .ToList();
        var marcadorDe = marcadores.Where(m => m.Partido is not null).ToDictionary<MarcadorDirecto, PartidoFila, MarcadorDirecto>(m => m.Partido!, m => m, ReferenceEqualityComparer.Instance);

        var programa = partidos.Where(p => p.Streaming && !p.Exento)
            .Select(p =>
            {
                var m = marcadorDe.GetValueOrDefault(p);
                var pasado = hoy is { } d && p.Horario is { } h && DateOnly.FromDateTime(h.DateTime) < d;
                var estado = p.Jugado || pasado ? EstadoEmision.Emitido : m is not null ? EstadoEmision.EnJuego : EstadoEmision.Proximo;
                return new EmisionPartido(p, estado, m);
            })
            .OrderBy(e => e.Estado)
            .ThenBy(e => e.Estado == EstadoEmision.Emitido ? -(e.Partido.Horario?.ToUnixTimeSeconds() ?? 0) : e.Partido.Horario?.ToUnixTimeSeconds() ?? long.MaxValue)
            .ThenBy(e => e.Partido.Cuadro, StringComparer.Ordinal).ThenBy(e => e.Partido.Posicion)
            .ToList();
        return new(Id(torneo.VideoUrl), marcadores, programa);
    }

    /// <summary>Id de un enlace de YouTube (watch, youtu.be, live, shorts o embed).</summary>
    internal static string? Id(string? url) =>
        string.IsNullOrWhiteSpace(url) || IdYoutube().Match(url) is not { Success: true } m ? null : m.Groups[1].Value;

    [GeneratedRegex(@"(?:youtube(?:-nocookie)?\.com/(?:embed/|watch\?(?:[^""'\s]*&)?v=|live/|shorts/)|youtu\.be/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase)]
    private static partial Regex IdYoutube();
}

/// <summary>Un día de la programación de la retransmisión.</summary>
/// <param name="Fecha">El día (<c>null</c>: partidos sin horario).</param>
public sealed record DiaEmision(DateOnly? Fecha, IReadOnlyList<EmisionPartido> Partidos)
{
    /// <summary>«Viernes 11 de diciembre» (o «Por confirmar»).</summary>
    public string Titulo => Fecha is { } f
        ? Formato.Es.TextInfo.ToTitleCase(f.ToString("dddd", Formato.Es)) + f.ToString(" d 'de' MMMM", Formato.Es)
        : "Por confirmar";
}
