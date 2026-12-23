using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using FEP.Web.Api;
using FEP.Web.Portada;

namespace FEP.Web.Competicion;

/// <summary>Textos, fechas, categorías y enlaces comunes a las páginas de competición.</summary>
internal static partial class Formato
{
    internal static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>
    /// Si la inscripción sigue abierta: antes de su cierre y, como mucho, hasta la víspera del primer día del torneo. Así un
    /// torneo ya empezado o jugado nunca sale abierto aunque en SFEP su fecha de cierre esté mal (p. ej. un año de más).
    /// </summary>
    internal static bool InscripcionAbierta(DateTime? cierre, DateOnly? inicio, DateTime ahora) =>
        cierre is { } c && c > ahora && (inicio is not { } i || DateOnly.FromDateTime(ahora) < i);

    private const string WebActual = "https://www.padelfederacion.es/";

    internal static readonly string[] MesesCortos = ["ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic"];

    internal static readonly string[] MesesLargos =
        ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];

    /// <summary>
    /// Etiqueta de cada categoría de juego: abs, men, vet y sil (las de la portada), sel (selecciones autonómicas) y otr
    /// (Sub 23, Autonómico y lo que no es de ningún grupo).
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, (string Texto, string Clase)> Etiquetas = new Dictionary<string, (string, string)>
    {
        ["abs"] = ("Absoluto", "c-abs"), ["men"] = ("Menores", "c-men"), ["vet"] = ("Veteranos", "c-vet"), ["sil"] = ("En silla", "c-sil"),
        ["sel"] = ("Selecciones", "c-sel"), ["otr"] = ("Otras", "c-otr"),
    };

    /// <summary>Orden de los filtros por categoría.</summary>
    internal static readonly string[] OrdenCategorias = ["abs", "men", "vet", "sil", "sel", "otr"];

    /// <summary>
    /// Categoría de un torneo: las selecciones autonómicas (modalidad SEL_*) aparte; si no, el primer grupo de su prueba
    /// del calendario; si no tiene, su modalidad.
    /// </summary>
    internal static string CatDeTorneo(string? modalidad, IReadOnlyList<string>? grupos)
    {
        var m = modalidad?.Trim().ToUpperInvariant() ?? "";
        if (m.StartsWith("SEL", StringComparison.Ordinal))
        {
            return "sel";
        }
        return CompeticionPortada.CatDeGrupos(grupos) ?? m switch
        {
            "ABSOLUTO" => "abs",
            "MENORES" => "men",
            "VETERANOS" => "vet",
            _ => "otr",
        };
    }

    /// <summary>Parejas, Equipos… con mayúscula inicial.</summary>
    internal static string TipoTexto(string? tipo) =>
        string.IsNullOrWhiteSpace(tipo) ? "Torneo" : Es.TextInfo.ToTitleCase(tipo.Trim().ToLower(Es));

    /// <summary>«11–13» o «28–2» y «dic» o «nov–dic»: el bloque de la fecha.</summary>
    internal static (string Dias, string Mes) Bloque(DateOnly inicio, DateOnly fin) =>
        (fin == inicio ? $"{inicio.Day}" : $"{inicio.Day}–{fin.Day}",
         inicio.Month == fin.Month ? MesesCortos[inicio.Month - 1] : $"{MesesCortos[inicio.Month - 1]}–{MesesCortos[fin.Month - 1]}");

    /// <summary>«Del viernes 11 al domingo 13 de diciembre de 2026», «El sábado 5 de julio de 2026»…</summary>
    internal static string FechasLargas(DateOnly? inicio, DateOnly? fin)
    {
        if (inicio is not { } a)
        {
            return "Fechas por confirmar";
        }
        var dia = (DateOnly d) => d.ToString("dddd d", Es);
        if (fin is not { } b || b == a)
        {
            return $"El {a.ToString("dddd d 'de' MMMM 'de' yyyy", Es)}";
        }
        if (a.Year != b.Year)
        {
            return $"Del {a.ToString("dddd d 'de' MMMM 'de' yyyy", Es)} al {b.ToString("dddd d 'de' MMMM 'de' yyyy", Es)}";
        }
        return a.Month == b.Month
            ? $"Del {dia(a)} al {b.ToString("dddd d 'de' MMMM 'de' yyyy", Es)}"
            : $"Del {a.ToString("dddd d 'de' MMMM", Es)} al {b.ToString("dddd d 'de' MMMM 'de' yyyy", Es)}";
    }

    /// <summary>«viernes 20 de noviembre, 12:00» (hora de Madrid).</summary>
    internal static string Plazo(DateTime horaMadrid) =>
        horaMadrid.ToString("dddd d 'de' MMMM 'de' yyyy', a las' HH:mm", Es);

    /// <summary>Ficha del torneo en la web nueva.</summary>
    /// <summary>«¿Qué deseas hacer?» en la ficha de un torneo por equipos (competicion.js va allí cuando llega la sección).</summary>
    internal const string AnclaEquipos = "#que-hacer";

    internal static string EnlaceFicha(int id) => string.Create(CultureInfo.InvariantCulture, $"torneo?id={id}");

    /// <summary>
    /// Accesos directos a los datos de la ficha según el momento del torneo: con la inscripción abierta, los inscritos;
    /// próximo o en juego, inscritos, cuadros y horarios; terminado, resultados, cuadros e inscritos.
    /// </summary>
    internal static IReadOnlyList<(string Texto, string Enlace)> AccesosFicha(string ficha, string estado)
    {
        return estado switch
        {
            "abierta" => [("Inscritos", ficha + "#inscritos")],
            "proxima" or "en-juego" => [("Inscritos", ficha + "#inscritos"), ("Cuadros", ficha + "#cuadros"), ("Horarios", ficha + "#horarios")],
            "finalizada" => [("Resultados", ficha + "#resultados"), ("Cuadros", ficha + "#cuadros"), ("Inscritos", ficha + "#inscritos")],
            _ => [],
        };
    }

    /// <summary>
    /// Ficha en la web actual, con la inscripción, los inscritos y los cuadros (<c>Torneos_Previo.asp</c> lleva a la de
    /// parejas, silla o equipos según el torneo).
    /// </summary>
    internal static string EnlaceWebActual(int id) =>
        string.Create(CultureInfo.InvariantCulture, $"{WebActual}Torneos_Previo.asp?idtorneo={id}");

    /// <summary>Menores por parejas: su ficha y su inscripción están en la web del circuito de menores.</summary>
    internal static bool EnCircuitoMenores(string? modalidad, string? tipo) =>
        string.Equals(modalidad?.Trim(), "MENORES", StringComparison.OrdinalIgnoreCase) && string.Equals(tipo?.Trim(), "PAREJAS", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Como la de arriba, con los menores por parejas directos al circuito, que es adonde los manda Torneos_Previo.asp: cuando
    /// esta web ocupe el dominio, esa dirección volverá a la ficha. Va por http porque el circuito no responde por https.
    /// </summary>
    internal static string EnlaceWebActual(int id, string? modalidad, string? tipo) => EnCircuitoMenores(modalidad, tipo)
        ? string.Create(CultureInfo.InvariantCulture, $"http://circuitomenores.padelfederacion.es/Campeonato?IdTorneo={id}")
        : EnlaceWebActual(id);

    /// <summary>Crear un equipo en la web actual, con la clave (los torneos con un formulario que aquí no está).</summary>
    /// <summary>Plantilla del Excel de posibles clasificados de la Copa, en la web actual.</summary>
    internal const string PlantillaExcelCopa = WebActual + "refs/docs/Plantilla_Equipos_Kopa.xls";

    internal static string EnlaceCrearEquipoWebActual(int idTorneo) =>
        string.Create(CultureInfo.InvariantCulture, $"{WebActual}Camp_Equipos_Nuevo.asp?idtorneo={idTorneo}");

    /// <summary>Entrar en un equipo en la web actual, con su código, para modificarlo.</summary>
    internal static string EnlaceModificarEquipoWebActual(int idEquipo, int idTorneo) =>
        string.Create(CultureInfo.InvariantCulture, $"{WebActual}Camp_Equipos_ModificarEquipo.asp?Idequipo={idEquipo}&IdTorneo={idTorneo}");

    /// <summary>Página de licitación de pruebas en la web actual.</summary>
    internal const string OrganizarTorneo = WebActual + "Organizacion_Torneos";

    /// <summary>
    /// Texto de la gestión (que puede traer HTML o entidades) en párrafos de texto plano: no se pinta HTML que venga de la
    /// base de datos.
    /// </summary>
    internal static IReadOnlyList<string> Parrafos(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return [];
        }
        var texto = Bloques().Replace(html, "");
        texto = Saltos().Replace(texto, "\n");
        texto = Etiquetas_().Replace(texto, "");
        texto = WebUtility.HtmlDecode(texto).Replace(' ', ' ');
        return [.. texto.Split('\n').Select(l => Espacios().Replace(l, " ").Trim()).Where(l => l.Length > 0)];
    }

    /// <summary>«25 €», «12,50 €».</summary>
    internal static string? Euros(decimal? cuota) => cuota is { } c && c > 0 ? c.ToString("0.##", Es) + " €" : null;

    /// <summary>Masculino, Femenino o Mixto.</summary>
    internal static string? Genero(string? g) => g?.Trim().ToUpperInvariant() switch
    {
        "M" => "Masculino",
        "F" => "Femenino",
        "X" => "Mixto",
        _ => null,
    };

    /// <summary>Añade a la hora de Madrid su desfase de ese día, para la cuenta atrás del navegador.</summary>
    internal static string ConZona(DateTime horaMadrid) => CompeticionPortada.ConZona(horaMadrid, ContenidoCompeticion.Madrid);

    /// <summary>Nombre listo para pintar (sin entidades HTML).</summary>
    internal static string Texto(string? s) => CompeticionPortada.Texto(s);

    /// <summary>
    /// Torneo cancelado. La BD no tiene una marca para eso: comunicación lo escribe en el nombre («📢CANCELADO ❌ CIRCUITO DE
    /// VETERANOS 3 (CÓRDOBA)», «TYC 1 (cancelado)»). Devuelve el nombre sin el aviso (para pintarlo con la etiqueta
    /// «Cancelado») y si lo estaba.
    /// </summary>
    internal static (string Nombre, bool Cancelado) SinCancelado(string? s)
    {
        var t = Texto(s);
        if (!Cancelado_().IsMatch(t))
        {
            return (t, false);
        }
        var limpio = Cancelado_().Replace(t, " ");
        limpio = AvisoCancelado().Replace(limpio, " ");
        limpio = Espacios().Replace(limpio, " ").Trim(' ', '-', '–', '—', '·', ':', '|', ',');
        return (limpio.Length == 0 ? t : limpio, true);
    }

    /// <summary>«cancelado/a(s)» como palabra, con su paréntesis o corchete si lo lleva.</summary>
    [GeneratedRegex(@"[(\[]?\s*\bcancelad[oa]s?\b\s*[)\]]?", RegexOptions.IgnoreCase)]
    private static partial Regex Cancelado_();

    /// <summary>Emojis con los que se anuncia la cancelación (📢 ❌ 🚫 ⛔ y el selector de variante).</summary>
    [GeneratedRegex("📢|❌|🚫|⛔|️")]
    private static partial Regex AvisoCancelado();

    private static readonly HashSet<string> Particulas = new(StringComparer.Ordinal) { "de", "del", "la", "las", "los", "y", "i", "e" };

    /// <summary>
    /// Nombre propio de la base de datos, que llega en mayúsculas («ANA DE LA PRUEBA»), escrito como tal («Ana de la
    /// Prueba»). Si ya trae minúsculas se respeta.
    /// </summary>
    internal static string Nombre(string? s)
    {
        var t = Texto(s);
        if (t.Any(char.IsLower))
        {
            return t;
        }
        var palabras = Es.TextInfo.ToTitleCase(t.ToLower(Es)).Split(' ');
        for (var i = 1; i < palabras.Length; i++)
        {
            if (Particulas.Contains(palabras[i].ToLower(Es)))
            {
                palabras[i] = palabras[i].ToLower(Es);
            }
        }
        return string.Join(' ', palabras);
    }

    internal static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Bloques cuyo contenido no es texto para leer.</summary>
    [GeneratedRegex(@"<(script|style)\b[^>]*>.*?</\1\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Bloques();

    [GeneratedRegex(@"<\s*(br|/p|/div|/li|/h\d)\s*/?\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex Saltos();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Etiquetas_();

    [GeneratedRegex(@"[ \t\r]+")]
    private static partial Regex Espacios();

    /// <summary>
    /// Párrafo de texto plano (de <see cref="Parrafos"/>) listo para pintar: todo codificado y, encima, los correos y las
    /// direcciones web como enlaces.
    /// </summary>
    internal static Microsoft.AspNetCore.Html.IHtmlContent ConEnlaces(string texto)
    {
        var sb = new System.Text.StringBuilder();
        var desde = 0;
        foreach (Match m in Enlazables().Matches(texto))
        {
            sb.Append(WebUtility.HtmlEncode(texto[desde..m.Index]));
            var v = m.Value.TrimEnd('.', ',', ';', ':', ')');
            var href = v.Contains('@') ? "mailto:" + v : v.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? v : "https://" + v;
            var fuera = v.Contains('@') ? "" : " target=\"_blank\" rel=\"noopener\"";
            sb.Append($"<a href=\"{WebUtility.HtmlEncode(href)}\"{fuera}>{WebUtility.HtmlEncode(v)}</a>");
            desde = m.Index + v.Length;
        }
        sb.Append(WebUtility.HtmlEncode(texto[desde..]));
        return new Microsoft.AspNetCore.Html.HtmlString(sb.ToString());
    }

    /// <summary>Aviso escrito todo en mayúsculas (en la gestión se usa para lo importante).</summary>
    internal static bool EsAviso(string texto) =>
        texto.Count(char.IsLetter) >= 20 && !texto.Any(char.IsLower);

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+|(https?://|www\.)[^\s<>""]+", RegexOptions.IgnoreCase)]
    private static partial Regex Enlazables();
}
