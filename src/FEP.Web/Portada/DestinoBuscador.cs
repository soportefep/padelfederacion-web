using System.Text.Json;
using FEP.Web.Api;

namespace FEP.Web.Portada;

/// <summary>
/// Página a la que puede llevar el buscador «¿Qué estás buscando?», con la forma que lee <c>assets/js/main.js</c>
/// (<c>window.FEP_MENU</c>): título, dirección y grupo (la opción del menú de la que cuelga).
/// </summary>
public sealed record DestinoBuscador(string T, string U, string G)
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Todas las opciones del menú de la BD (<c>SFEP_Web_Menu</c>) que llevan a algún sitio, en su orden y sin repetir
    /// dirección. Las de primer nivel van en el grupo «Menú»; las demás, en el de su opción madre. Las que no enlazan a
    /// nada («#», vacías o <c>javascript:</c>) no se incluyen.
    /// </summary>
    internal static IReadOnlyList<DestinoBuscador> DesdeMenu(IEnumerable<OpcionMenuDto> menu)
    {
        var destinos = new List<DestinoBuscador>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Recorrer(IEnumerable<OpcionMenuDto> opciones, string grupo)
        {
            foreach (var o in opciones)
            {
                var texto = CompeticionPortada.Texto(o.Texto);
                if (Enlace(o.Enlace) is { } u && texto.Length > 0 && vistos.Add(u))
                {
                    destinos.Add(new DestinoBuscador(texto, u, grupo));
                }
                Recorrer(o.Hijos ?? [], texto.Length > 0 ? texto : grupo);
            }
        }
        Recorrer(menu, "Menú");
        return destinos;
    }

    private static string? Enlace(string? enlace)
    {
        var e = enlace?.Trim();
        return string.IsNullOrEmpty(e) || e == "#" || e.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ? null : e;
    }
}
