using System.Text.RegularExpressions;
using FEP.Web.Api;
using FEP.Web.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Ficha de un club (antes <c>Club.asp?id=</c>): contacto, cómo llegar, pistas, servicios e imágenes. La web antigua
/// enseñaba además la lista de sus jugadores con licencia; aquí no, porque son datos personales.
/// </summary>
public sealed partial class ClubModel(ContenidoCompeticion contenido) : PageModel
{
    /// <summary>Código del club (<c>?id=</c>, como en la web antigua).</summary>
    [BindProperty(SupportsGet = true)] public string? Id { get; set; }

    public ClubDetalleDto? Club { get; private set; }

    /// <summary>La API no ha respondido.</summary>
    public bool SinApi { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var id = Id?.Trim();
        if (id is null || !CodigoClub().IsMatch(id))
        {
            return NotFound();
        }

        Id = id;
        var (club, resultado) = await contenido.ClubAsync(id, ct);
        if (resultado == ResultadoFicha.NoExiste)
        {
            return NotFound();
        }
        Club = club;
        SinApi = resultado == ResultadoFicha.Error;
        return Page();
    }

    /// <summary>La web del club con esquema (en la BD suele estar sin él, como «www.club.es»).</summary>
    public static string? Web(string? web) =>
        string.IsNullOrWhiteSpace(web) ? null
        : web.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase) ? web.Trim() : "https://" + web.Trim();

    /// <summary>Letras y números, como mucho 10 (lo que admite la API).</summary>
    [GeneratedRegex("^[A-Za-z0-9]{1,10}$")]
    private static partial Regex CodigoClub();
}
