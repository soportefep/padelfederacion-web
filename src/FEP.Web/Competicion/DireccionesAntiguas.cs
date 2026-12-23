using System.Globalization;

namespace FEP.Web.Competicion;

/// <summary>
/// Direcciones de competición de la web actual que ya tienen página en la nueva: se redirigen (301, permanente) para que
/// sigan valiendo los enlaces de otras webs, los marcadores y lo que tiene Google cuando el dominio pase a la web nueva.
/// Se redirige (y no se sirve la página en las dos direcciones) para que cada página tenga una sola dirección.
/// Las de rankings y estadísticas se sirven tal cual (Program.cs, RankingsModel.RutasAntiguas): la pestaña sale de la ruta.
/// </summary>
public static class DireccionesAntiguas
{
    /// <summary>Páginas sin parámetros: ruta antigua (sin «/», con y sin .asp) → ruta nueva.</summary>
    private static readonly Dictionary<string, string> Fijas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CalendarioFEP"] = "calendario",
        ["CalendarioFT"] = "calendario-territorial",
        ["Calendario_Menores_FFAA"] = "calendario-menores-ffaa",
        ["Calendario_Veteranos_FFAA"] = "calendario-veteranos-ffaa",
        ["Campeonatos"] = "campeonatos",
        ["Empresas"] = "torneos-empresas",   // ya no se organizan: el histórico está oculto y de ahí se va a Campeonatos
        ["Empresas2"] = "torneos-empresas",
        ["Impulso"] = "programa-impulso",
        ["Programa_Impulso"] = "programa-impulso",
        ["Archivos_Multimedia"] = "multimedia",
        ["Documentos_Multimedia"] = "multimedia",
        // Las de la web del circuito de menores (circuitomenores.padelfederacion.es), para cuando su dominio pase aquí.
        ["Torneos"] = "circuito-menores",
        ["Historial"] = "circuito-menores",
        ["Presentacion"] = "circuito-menores",
        ["Info-General"] = "circuito-menores#documentos",
        ["2013-Info"] = "circuito-menores#documentos",
        ["2014-Info"] = "circuito-menores#documentos",
        ["2015-Info"] = "circuito-menores#documentos",
        ["2016-Info"] = "circuito-menores#documentos",
        ["2017-Info"] = "circuito-menores#documentos",
        ["2018-Info"] = "circuito-menores#documentos",
        ["2019-Info"] = "circuito-menores#documentos",
        ["DossierDePrensa"] = "circuito-menores#documentos",
        ["CEM-2021"] = FasesPreviasMenores.Pagina,
        ["Galeria-Multimedia"] = "multimedia?categoria=menores",
        ["licencia-silla"] = "renovar-licencia",   // las de silla las tramita cada federación autonómica
        ["Consulta_Tu_Licencia"] = "consultar-licencia",
        ["Licencias_TuLicencia"] = "consultar-licencia",
        ["Licencias_TuLicenciaOk"] = "consultar-licencia",
        ["Licencias_TuLicenciaError"] = "consultar-licencia",
    };

    /// <summary>
    /// Fichas de un torneo, con su número en idtorneo o IdTorneo: Torneos_Previo.asp lleva a Camp_Parejas, Camp_Silla o
    /// Camp_Equipos según el torneo, y PrevioEquipos.asp son los cuadros y horarios de una categoría de los de equipos.
    /// </summary>
    private static readonly Dictionary<string, string> Fichas = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Torneos_Previo"] = "",
        ["Camp_Parejas"] = "",
        ["Camp_Parejas_Veteranos"] = "",
        ["Camp_Silla"] = "",
        ["Campeonato"] = "",   // la ficha en la web del circuito de menores
        ["Parejas-Inscritas"] = "#inscritos",
        ["Coach-Inscritos"] = "#inscritos",
        ["Camp_Equipos"] = "",
        ["Empr_Equipos"] = "",   // la ficha de un torneo de empresas
        ["PrevioEquipos"] = "#datos",
        ["EquiposEnfrentamientos"] = "#cuadros",   // los partidos de un cruce: ahora se abren en el propio cuadro
        ["Camp_Equipos_Modificar"] = "#que-hacer",   // la lista de equipos para entrar en uno con su código
    };

    /// <summary>Alineaciones de los equipos de un torneo, una por modalidad en la web actual: con el torneo, a la página nueva.</summary>
    private static readonly HashSet<string> Alineaciones = new(StringComparer.OrdinalIgnoreCase)
    {
        "EquiposAlineaciones", "Equipos-Alineaciones-Absoluto", "Equipos-Alineaciones-Menores", "Equipos-Alineaciones-Veteranos",
    };

    /// <summary>Una galería, con su número en id: las de la web de la FEP y las de la web de menores.</summary>
    private static readonly HashSet<string> Galerias = new(StringComparer.OrdinalIgnoreCase)
    {
        "Documentos_Multimedia_Previo", "Documentos_Multimedia_Fotos", "Documentos_Multimedia_Video", "Multimedia_Previo", "Videos", "Fotos",
    };

    private static readonly string TorneoPrevias = FasesPreviasMenores.TorneoPadre.ToString(CultureInfo.InvariantCulture);

    /// <summary>Adónde lleva una dirección antigua; <c>null</c> si no es una de ellas.</summary>
    public static string? Destino(PathString ruta, IQueryCollection consulta)
    {
        var nombre = ruta.Value?.Trim('/') ?? "";
        if (nombre.Contains('/', StringComparison.Ordinal)) { return null; }
        if (nombre.EndsWith(".asp", StringComparison.OrdinalIgnoreCase)) { nombre = nombre[..^4]; }

        // «Campeonatos» ya es la página nueva (la ruta no distingue mayúsculas): solo se redirige Campeonatos.asp.
        if (Fijas.TryGetValue(nombre, out var fija) && !string.Equals(ruta.Value?.Trim('/'), fija, StringComparison.OrdinalIgnoreCase))
        {
            return "/" + fija;
        }
        if (Galerias.Contains(nombre))
        {
            return int.TryParse(consulta["id"].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var g) && g > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/galeria?id={g}")
                : "/multimedia";
        }
        if (Alineaciones.Contains(nombre))
        {
            return int.TryParse(consulta["idtorneo"].FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var t) && t > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/alineaciones?torneo={t}")
                : "/campeonatos";
        }
        if (Fichas.TryGetValue(nombre, out var ancla))
        {
            var id = consulta["idtorneo"].FirstOrDefault();   // las claves de la consulta no distinguen mayúsculas
            if (id == TorneoPrevias) { return "/" + FasesPreviasMenores.Pagina; }   // Torneos_Previo.asp lo mandaba a CEM-2021
            return int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0
                ? string.Create(CultureInfo.InvariantCulture, $"/torneo?id={n}{ancla}")
                : "/campeonatos";
        }
        return null;
    }

    /// <summary>Redirige las direcciones antiguas (solo GET y HEAD); el resto sigue su camino.</summary>
    public static IApplicationBuilder UseDireccionesAntiguas(this IApplicationBuilder app) => app.Use(async (contexto, siguiente) =>
    {
        if ((HttpMethods.IsGet(contexto.Request.Method) || HttpMethods.IsHead(contexto.Request.Method))
            && Destino(contexto.Request.Path, contexto.Request.Query) is { } destino)
        {
            contexto.Response.Redirect(contexto.Request.PathBase + destino, permanent: true);
            return;
        }
        await siguiente(contexto);
    });
}
