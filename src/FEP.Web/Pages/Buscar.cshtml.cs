using System.Text.Json;
using FEP.Web.Api;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Buscador de la web (los de la cabecera y la portada; antes busqueda.asp, que en la web actual da 404). Secciones de la
/// web que encajan con el texto (las pinta main.js con el mismo índice que las sugerencias de la portada) y las noticias
/// más recientes que lo contienen (FEP.Api, GET contenidos/noticias?q=), con el enlace a todas en «Noticias». Si el texto
/// es un número de licencia, el acceso directo a buscarla.
/// </summary>
public sealed class BuscarModel(ClienteFepApi api, ILogger<BuscarModel> log) : PageModel
{
    /// <summary>Noticias que se enseñan aquí (el resto, en la página de noticias).</summary>
    public const int NoticiasAqui = 6;

    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    /// <summary>Nombre del campo en los formularios de la web actual (busqueda.asp).</summary>
    [BindProperty(SupportsGet = true, Name = "textobusqueda")] public string? TextoAntiguo { get; set; }

    public IReadOnlyList<TarjetaListado> Noticias { get; private set; } = [];

    public int TotalNoticias { get; private set; }

    public string? Aviso { get; private set; }

    public bool SinApi { get; private set; }

    /// <summary>El texto es un número de licencia.</summary>
    public bool EsLicencia => Q is { Length: >= 3 and <= 9 } && Q.All(char.IsAsciiDigit);

    public async Task OnGetAsync(CancellationToken ct)
    {
        Q ??= TextoAntiguo;
        Q = string.IsNullOrWhiteSpace(Q) ? null : string.Join(' ', Q.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (Q is null)
        {
            return;
        }
        if (Q.Length > 100 || !Q.Split(' ').Any(p => p.Length >= 2))
        {
            Aviso = Q.Length > 100 ? "El texto es demasiado largo: escribe como mucho 100 caracteres." : "Escribe al menos una palabra de dos letras.";
            return;
        }
        if (EsLicencia)
        {
            return;   // un número de licencia: el acceso directo, sin buscarlo en las noticias
        }
        try
        {
            var pagina = await api.ListadoNoticiasAsync(Q, null, null, null, 1, NoticiasAqui, ct);
            TotalNoticias = pagina.Total;
            Noticias = [.. pagina.Items.Select(TarjetaListado.De)];
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "FEP.Api no ha devuelto las noticias de la búsqueda.");
            SinApi = true;
        }
    }
}
