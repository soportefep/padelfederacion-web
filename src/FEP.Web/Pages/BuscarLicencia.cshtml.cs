using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Buscadores;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// «Busca tu licencia» (Licencias_Buscar de la web actual): número de licencia por nombre o fecha de nacimiento.
/// El formulario va por GET y la búsqueda la hace la API (<c>/api/v1/licencias</c>), que pone las reglas.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BuscarLicenciaModel(ClienteFepApi api, ContenidoPortada contenido, LimiteBusquedas limite, ILogger<BuscarLicenciaModel> log)
    : PageModel
{
    /// <summary>Tipos de licencia del desplegable (valor de la API y texto).</summary>
    public static readonly IReadOnlyList<(string Valor, string Texto)> Tipos =
        [("jugador", "Jugador/a"), ("tecnico", "Técnico/a"), ("arbitro", "Juez-árbitro"), ("silla", "Silla de ruedas")];

    [BindProperty(SupportsGet = true)] public string Tipo { get; set; } = "jugador";
    [BindProperty(SupportsGet = true)] public int? Federacion { get; set; }
    [BindProperty(SupportsGet = true)] public string? Texto { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? Nacimiento { get; set; }

    public IReadOnlyList<FederacionWeb> Federaciones { get; private set; } = [];

    /// <summary>Resultado de la búsqueda; <c>null</c> si no se ha buscado o ha fallado.</summary>
    public BusquedaLicenciasDto? Resultado { get; private set; }

    /// <summary>Mensaje para quien busca (dato que falta, demasiadas búsquedas, API caída).</summary>
    public string? Aviso { get; private set; }

    /// <summary>Si se ha enviado el formulario.</summary>
    public bool Buscado { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        Federaciones = await contenido.FederacionesAsync(ct);
        Buscado = Request.Query.ContainsKey("tipo");
        if (!Buscado)
        {
            return;
        }

        if (!limite.Permitir(HttpContext))
        {
            Aviso = "Has hecho muchas búsquedas seguidas. Espera un minuto y vuelve a intentarlo.";
            return;
        }

        try
        {
            (Resultado, Aviso) = await api.BuscarLicenciasAsync(Tipo, Federacion, Texto, Nacimiento, ct);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha respondido al buscador de licencias.");
            Aviso = "El buscador no está disponible ahora mismo. Prueba en unos minutos.";
        }
    }

    /// <summary>Jugadores: su número enlaza a sus estadísticas en la web actual.</summary>
    public string? EnlaceEstadisticas(LicenciaEncontradaDto l) =>
        Tipo == "jugador" ? $"https://www.padelfederacion.es/Estadisticas.asp?Id={l.Licencia}" : null;
}
