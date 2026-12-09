namespace FEP.Web.Api;

/// <summary>Configuración de la conexión con FEP.Api (sección <c>FepApi</c>).</summary>
public sealed class OpcionesFepApi
{
    public const string Seccion = "FepApi";

    /// <summary>Dirección base de la API, p. ej. <c>https://api.padelfederacion.es/</c>.</summary>
    public string UrlBase { get; init; } = "";

    /// <summary>Tiempo máximo de espera por llamada. Corto: si la API tarda, la portada sale con los datos de respaldo.</summary>
    public int TiempoMaximoSegundos { get; init; } = 3;

    /// <summary>
    /// Tiempo máximo para los inscritos de un torneo, que la web pide aparte (sin frenar la ficha) porque la API puede tardar
    /// bastante en dar el listado.
    /// </summary>
    public int TiempoInscritosSegundos { get; init; } = 45;

    /// <summary>La dirección base, siempre terminada en barra (para que las rutas relativas se sumen bien).</summary>
    public Uri Base => new(UrlBase.EndsWith('/') ? UrlBase : UrlBase + "/");

    /// <summary>https, o http solo en localhost; y un tiempo de espera razonable.</summary>
    public bool EsValida() =>
        Uri.TryCreate(UrlBase, UriKind.Absolute, out var u)
        && (u.Scheme == Uri.UriSchemeHttps || (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback))
        && TiempoMaximoSegundos is >= 1 and <= 30 && TiempoInscritosSegundos is >= 1 and <= 120;
}
