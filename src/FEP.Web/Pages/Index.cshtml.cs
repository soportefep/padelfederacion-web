using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>Portada. Noticias y federaciones vienen de FEP.Api; el resto de bloques sigue con los datos de la maqueta.</summary>
public sealed class IndexModel(ContenidoPortada contenido) : PageModel
{
    /// <summary>Noticias de la API en JSON para <c>window.FEP_NOTICIAS</c>; <c>null</c> = usar <c>noticias.js</c>.</summary>
    public string? NoticiasJson { get; private set; }

    /// <summary>Carrusel de la portada: el destacado fijo y las últimas noticias (o el respaldo sin API).</summary>
    public IReadOnlyList<DestacadoHero> Destacados { get; private set; } = DestacadosPortada.Desde(null);

    /// <summary>Federaciones del selector «Tu federación».</summary>
    public IReadOnlyList<FederacionWeb> Federaciones { get; private set; } = [];

    /// <summary>Calendario FEP de la API en JSON para <c>window.FEP_CALENDARIO_API</c>; <c>null</c> = la API no responde (la página lo avisa).</summary>
    public string? CalendarioJson { get; private set; }

    /// <summary>Campeonatos con la inscripción abierta; <c>null</c> = pintar el bloque escrito a mano.</summary>
    public IReadOnlyList<InscripcionWeb>? Inscripciones { get; private set; }

    /// <summary>Carteles de «Agenda FEP · Eventos»; <c>null</c> = pintar los de la maqueta.</summary>
    public IReadOnlyList<EventoWeb>? Eventos { get; private set; }

    /// <summary>Patrocinadores por franja; <c>null</c> = pintar las barras de la maqueta.</summary>
    public PatrocinadoresPortada? Patrocinadores { get; private set; }

    /// <summary>Último aviso de la FEP para la ventana flotante; <c>null</c> = no hay avisos.</summary>
    public AvisoDto? Aviso { get; private set; }

    /// <summary>Páginas del menú de la BD en JSON para <c>window.FEP_MENU</c> (buscador); <c>null</c> = sin API.</summary>
    public string? MenuJson { get; private set; }

    /// <summary>Cursos de formación con la inscripción abierta; 0 o <c>null</c> = sin recuadro en el card de cursos.</summary>
    public int? CursosAbiertos { get; private set; }

    /// <summary>«1 inscripción abierta», «3 inscripciones abiertas».</summary>
    public static string TextoInscripciones(int n) => n == 1 ? "1 inscripción abierta" : $"{n} inscripciones abiertas";

    public async Task OnGetAsync(CancellationToken ct)
    {
        CursosAbiertos = await contenido.CursosAbiertosAsync(ct);
        var noticias = await contenido.NoticiasAsync(ct);
        if (noticias is { Count: > 0 })
        {
            NoticiasJson = JsonSerializer.Serialize(noticias, NoticiaWeb.Json);
        }
        Destacados = DestacadosPortada.Desde(noticias);
        Federaciones = await contenido.FederacionesAsync(ct);

        if (await contenido.CompeticionAsync(ct) is { } competicion)
        {
            CalendarioJson = JsonSerializer.Serialize(competicion.Calendario, CompeticionPortada.Json);
            Inscripciones = competicion.Inscripciones;
        }
        Eventos = await contenido.EventosAsync(ct);
        Patrocinadores = await contenido.PatrocinadoresAsync(ct);
        Aviso = await contenido.UltimoAvisoAsync(ct);
        if (await contenido.DestinosBuscadorAsync(ct) is { Count: > 0 } destinos)
        {
            MenuJson = JsonSerializer.Serialize(destinos, DestinoBuscador.Json);
        }
    }
}
