using System.Globalization;
using System.Text.Json;
using FEP.Web.Api;
using FEP.Web.Portada;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FEP.Web.Pages;

/// <summary>
/// Todas las noticias (antes Noticias.asp y News.asp, que siguen funcionando): de la más reciente a la más antigua, con
/// buscador de texto (titular, entradilla, cuerpo y temáticas, sin distinguir tildes), filtros por año, mes y temática
/// (los de la web actual) y paginación. Datos: FEP.Api (GET contenidos/noticias, /anios y /etiquetas).
/// </summary>
public sealed class NoticiasModel(ClienteFepApi api, ILogger<NoticiasModel> log) : PageModel
{
    /// <summary>Noticias por página.</summary>
    public const int PorPagina = 12;

    /// <summary>Sección de las noticias del circuito de menores.</summary>
    public const string Menores = "menores";

    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Texto a buscar.</summary>
    [BindProperty(SupportsGet = true)] public string? Q { get; set; }

    [BindProperty(SupportsGet = true)] public int? Anio { get; set; }

    [BindProperty(SupportsGet = true)] public int? Mes { get; set; }

    /// <summary>Temática (etiqueta de la gestión).</summary>
    [BindProperty(SupportsGet = true)] public string? Tema { get; set; }

    [BindProperty(SupportsGet = true)] public int Pagina { get; set; } = 1;

    /// <summary><c>menores</c>: las de la web del circuito de menores; si no, <c>null</c> (las de la FEP).</summary>
    [BindProperty(SupportsGet = true)] public string? Seccion { get; set; }

    /// <summary>Filtros de la dirección de la web actual (Noticias.asp?anonoti=&amp;mesnoti=&amp;tematica=).</summary>
    [BindProperty(SupportsGet = true, Name = "anonoti")] public int? AnioAntiguo { get; set; }

    [BindProperty(SupportsGet = true, Name = "mesnoti")] public int? MesAntiguo { get; set; }

    [BindProperty(SupportsGet = true, Name = "tematica")] public string? TemaAntiguo { get; set; }

    public IReadOnlyList<TarjetaListado> Noticias { get; private set; } = [];

    public int Total { get; private set; }

    public int Paginas => Math.Max(1, (Total + PorPagina - 1) / PorPagina);

    public IReadOnlyList<int> Anios { get; private set; } = [];

    public IReadOnlyList<string> Temas { get; private set; } = [];

    /// <summary>Por qué no se ha buscado (texto demasiado corto…); <c>null</c> si se ha buscado.</summary>
    public string? Aviso { get; private set; }

    /// <summary>La API no ha respondido.</summary>
    public bool SinApi { get; private set; }

    /// <summary>Hay algún filtro o texto puesto.</summary>
    public bool Filtrado => !string.IsNullOrWhiteSpace(Q) || Anio is not null || Mes is not null || !string.IsNullOrWhiteSpace(Tema);

    public async Task OnGetAsync(CancellationToken ct)
    {
        Anio ??= AnioAntiguo;
        Mes ??= MesAntiguo is >= 1 and <= 12 ? MesAntiguo : null;   // la web actual usaba 13 para «todos»
        Tema ??= TemaAntiguo;
        Seccion = string.Equals(Seccion?.Trim(), Menores, StringComparison.OrdinalIgnoreCase) ? Menores : null;
        Q = string.IsNullOrWhiteSpace(Q) ? null : Q.Trim();
        Tema = string.IsNullOrWhiteSpace(Tema) ? null : Tema.Trim();
        if (Anio is < 1900 or > 2100) { Anio = null; }
        if (Mes is < 1 or > 12 || Anio is null) { Mes = null; }   // el mes va con un año, como en la API
        Pagina = Math.Clamp(Pagina, 1, 10_000);

        var anios = Filtro(() => api.AniosNoticiasAsync(ct, Seccion), "años");
        var temas = Filtro(() => api.EtiquetasNoticiasAsync(ct), "temáticas");
        if (Q is { Length: < 2 or > 100 } || (Q is not null && !Q.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(p => p.Length >= 2)))
        {
            Aviso = "Escribe al menos una palabra de dos letras (y no más de 100 caracteres).";
        }
        else
        {
            try
            {
                var pagina = await api.ListadoNoticiasAsync(Q, Anio, Mes, Tema, Pagina, PorPagina, ct, Seccion);
                Total = pagina.Total;
                Noticias = [.. pagina.Items.Select(n => TarjetaListado.De(n, Seccion is not null))];
            }
            catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or JsonException) && !ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "FEP.Api no ha devuelto el listado de noticias.");
                SinApi = true;
                Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            }
        }
        Anios = await anios;
        Temas = await temas;
    }

    private async Task<IReadOnlyList<T>> Filtro<T>(Func<Task<IReadOnlyList<T>>> leer, string que)
    {
        try
        {
            return await leer();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            log.LogWarning(ex, "FEP.Api no ha devuelto los {Que} de las noticias.", que);
            return [];
        }
    }

    /// <summary>Temáticas con atajo (píldora de color) encima del listado, en este orden; el resto, en el desplegable.</summary>
    private static readonly (string Tema, string Texto, string Clase)[] Destacadas =
    [
        ("Campeonatos de España", "Campeonatos de España", "c-abs"), ("Selección Nacional", "Selección", "c-sel"),
        ("Menores", "Menores", "c-men"), ("Veteranos", "Veteranos", "c-vet"), ("Equipos", "Equipos", "c-sil"),
        ("Formación", "Formación", "c-for"), ("Federación", "Federación", "c-otr"),
    ];

    /// <summary>Atajos de temática que existen en la gestión: etiqueta, texto de la píldora y clase de color.</summary>
    public IEnumerable<(string Tema, string Texto, string Clase)> TemasDestacados =>
        Destacadas.Where(d => Temas.Contains(d.Tema, StringComparer.OrdinalIgnoreCase));

    /// <summary>La temática elegida es esta (sin distinguir mayúsculas).</summary>
    public bool EsTema(string? tema) => string.Equals(tema, Tema, StringComparison.OrdinalIgnoreCase);

    /// <summary>Dirección del listado con estos filtros (los vacíos, fuera) en la página indicada.</summary>
    public static string Enlace(string? q, int? anio, int? mes, string? tema, int pagina = 1, string? seccion = null)
    {
        var partes = new List<string>();
        void Poner(string nombre, string? valor)
        {
            if (!string.IsNullOrWhiteSpace(valor)) { partes.Add(nombre + "=" + Uri.EscapeDataString(valor)); }
        }
        Poner("q", q);
        Poner("anio", anio?.ToString(CultureInfo.InvariantCulture));
        Poner("mes", anio is null ? null : mes?.ToString(CultureInfo.InvariantCulture));
        Poner("tema", tema);
        Poner("seccion", seccion);
        if (pagina > 1) { partes.Add("pagina=" + pagina.ToString(CultureInfo.InvariantCulture)); }
        return partes.Count == 0 ? "noticias" : "noticias?" + string.Join("&", partes);
    }

    /// <summary>Dirección de una página del listado con los filtros actuales.</summary>
    public string EnlacePagina(int pagina) => Enlace(Q, Anio, Mes, Tema, pagina, Seccion);

    /// <summary>Los filtros actuales con otra temática (o ninguna), desde la primera página.</summary>
    public string EnlaceTema(string? tema) => Enlace(Q, Anio, Mes, tema, 1, Seccion);

    /// <summary>Los filtros actuales sin el texto.</summary>
    public string EnlaceSinTexto() => Enlace(null, Anio, Mes, Tema, 1, Seccion);

    /// <summary>Los filtros actuales sin el año ni el mes.</summary>
    public string EnlaceSinFecha() => Enlace(Q, null, null, Tema, 1, Seccion);

    /// <summary>
    /// El texto con las palabras buscadas (de dos letras o más) dentro de &lt;mark&gt;, sin distinguir mayúsculas ni
    /// tildes («galan» marca «Galán»), como la búsqueda de la API. Lo demás, codificado.
    /// </summary>
    public static IHtmlContent Resaltar(string texto, string? buscado)
    {
        var palabras = (buscado ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => p.Length >= 2).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var html = new HtmlContentBuilder();
        if (palabras.Length == 0) { return html.Append(texto); }
        const CompareOptions Opciones = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        var desde = 0;
        while (desde < texto.Length)
        {
            // La coincidencia más temprana de cualquiera de las palabras (a igualdad, la más larga).
            var (pos, largo) = (-1, 0);
            foreach (var p in palabras)
            {
                var i = Es.CompareInfo.IndexOf(texto.AsSpan(desde), p.AsSpan(), Opciones, out var l);
                if (i >= 0 && (pos < 0 || desde + i < pos || (desde + i == pos && l > largo))) { (pos, largo) = (desde + i, l); }
            }
            if (pos < 0 || largo == 0) { break; }
            html.Append(texto[desde..pos]).AppendHtml("<mark>").Append(texto.Substring(pos, largo)).AppendHtml("</mark>");
            desde = pos + largo;
        }
        return html.Append(texto[desde..]);
    }

    /// <summary>Nombre del mes («enero»…).</summary>
    public static string NombreMes(int mes) => Es.DateTimeFormat.GetMonthName(mes);

    /// <summary>Fecha corta de la tarjeta («2 dic 2026»).</summary>
    public static string Fecha(DateTime fecha) => fecha.ToString("d MMM yyyy", Es).Replace(".", "", StringComparison.Ordinal);

    /// <summary>Páginas que se enseñan en la paginación: la primera, la última y las de alrededor de la actual (0 = «…»).</summary>
    public IReadOnlyList<int> PaginasVisibles()
    {
        var visibles = new SortedSet<int> { 1, Paginas };
        for (var p = Pagina - 2; p <= Pagina + 2; p++)
        {
            if (p >= 1 && p <= Paginas) { visibles.Add(p); }
        }
        var lista = new List<int>();
        var anterior = 0;
        foreach (var p in visibles)
        {
            if (p - anterior == 2) { lista.Add(p - 1); }   // un solo número en medio: se enseña en vez de «…»
            else if (p - anterior > 2) { lista.Add(0); }
            lista.Add(p);
            anterior = p;
        }
        return lista;
    }
}

/// <summary>Noticia del listado: adónde lleva, imagen, titular, entradilla, fecha y categoría de la portada.</summary>
public sealed record TarjetaListado(string Url, string Img, string Titulo, string? Resumen, DateTime? Fecha, string Categoria, bool Externo)
{
    private const string ImagenPorDefecto = "assets/img/logo-fep-negativo.svg";

    public static TarjetaListado De(NoticiaResumenDto n) => De(n, false);

    /// <param name="circuito">Es del circuito de menores: su categoría es siempre Menores.</param>
    public static TarjetaListado De(NoticiaResumenDto n, bool circuito)
    {
        var url = NoticiaWeb.EnlaceDe(n.Id, n.Enlace);
        return new(url, string.IsNullOrWhiteSpace(n.ImagenUrl) ? ImagenPorDefecto : n.ImagenUrl, n.Titulo,
            string.IsNullOrWhiteSpace(n.Resumen) ? null : n.Resumen.Trim(), n.Fecha, circuito ? "Menores" : NoticiaWeb.Categoria(n.Etiquetas, n.Titulo),
            n.Externo && url.StartsWith("http", StringComparison.OrdinalIgnoreCase));
    }
}
