using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// La página de una dirección que no existe. Sin ella el navegador enseñaba una pantalla en blanco: también en una noticia,
/// un club, una federación o una galería que ya no están.
/// </summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NoEncontradaModel : PageModel
{
    private static readonly object ClavePedida = new();

    /// <summary>La dirección que se había pedido.</summary>
    public string Pedida => HttpContext.Items[ClavePedida] as string ?? Request.PathBase + Request.Path;

    public void OnGet() => Response.StatusCode = StatusCodes.Status404NotFound;

    /// <summary>
    /// Solo cuando alguien abre una página: una imagen, un script o una petición de la propia web siguen con su 404 sin texto.
    /// </summary>
    public static bool EsDePagina(HttpContext contexto) =>
        (HttpMethods.IsGet(contexto.Request.Method) || HttpMethods.IsHead(contexto.Request.Method))
        && contexto.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    /// <summary>Un 404 sin contenido, con esta página en su lugar; los demás errores no cambian.</summary>
    public static async Task Ensenar(HttpContext contexto, RequestDelegate siguiente)
    {
        await siguiente(contexto);
        if (contexto.Response.HasStarted || contexto.Response.StatusCode != StatusCodes.Status404NotFound
            || contexto.Response.ContentLength is > 0 || !string.IsNullOrEmpty(contexto.Response.ContentType) || !EsDePagina(contexto))
        {
            return;
        }

        var (ruta, consulta) = (contexto.Request.Path, contexto.Request.QueryString);
        contexto.Items[ClavePedida] = contexto.Request.PathBase.Add(ruta).ToUriComponent() + consulta.ToUriComponent();
        contexto.SetEndpoint(null);
        contexto.Request.RouteValues.Clear();
        (contexto.Request.Path, contexto.Request.QueryString) = ("/no-encontrada", QueryString.Empty);
        try
        {
            await siguiente(contexto);
        }
        finally
        {
            (contexto.Request.Path, contexto.Request.QueryString) = (ruta, consulta);
        }
    }
}
