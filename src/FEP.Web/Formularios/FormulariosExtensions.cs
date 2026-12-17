using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;

namespace FEP.Web.Formularios;

/// <summary>
/// Un formulario enviado desde una página vieja (cargada antes de reiniciar el sitio, o reenviada con F5) no pasa la
/// comprobación antifalsificación. En vez de un 400 en blanco, se vuelve a la página con un aviso para repetirlo.
/// </summary>
public sealed partial class FormularioCaducado(ILogger<FormularioCaducado> log) : IAlwaysRunResultFilter
{
    /// <summary>Parámetro de la dirección con el que el layout enseña el aviso.</summary>
    public const string Parametro = "formulario";

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not IAntiforgeryValidationFailedResult)
        {
            return;
        }

        var peticion = context.HttpContext.Request;
        Rechazado(log, peticion.Path);
        // Misma página (ruta local, nunca una dirección de fuera) y sus parámetros (p. ej. ?id= del torneo), sin el handler.
        var parametros = peticion.Query
            .Where(p => !p.Key.Equals("handler", StringComparison.OrdinalIgnoreCase) && !p.Key.Equals(Parametro, StringComparison.OrdinalIgnoreCase))
            .SelectMany(p => p.Value.Select(v => new KeyValuePair<string, string?>(p.Key, v)))
            .Append(new(Parametro, "caducado"));
        context.Result = new Microsoft.AspNetCore.Mvc.LocalRedirectResult($"{peticion.PathBase}{peticion.Path}{QueryString.Create(parametros)}");
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Formulario caducado en {Ruta}: se vuelve a la página con aviso.")]
    private static partial void Rechazado(ILogger logger, PathString ruta);
}

public static class FormulariosExtensions
{
    /// <summary>
    /// Fuera de desarrollo y de los tests, las claves que cifran las cookies de sesión y los formularios se guardan en disco
    /// (<c>DataProtection:Carpeta</c>, o la carpeta <c>claves-web</c> junto a la aplicación), protegidas con DPAPI de la
    /// máquina. Sin esto, en IIS sin perfil de usuario viven en memoria y cada reinicio del sitio caduca todos los
    /// formularios abiertos y las sesiones de Mi Portal y Mi Club. Si la carpeta no se puede escribir, sigue como antes y
    /// lo dice en el registro.
    /// </summary>
    public static void AddFormularios(this IServiceCollection services, IConfiguration config, IWebHostEnvironment env)
    {
        services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.Add<FormularioCaducado>());

        if (env.IsDevelopment() || env.IsEnvironment("Testing"))
        {
            return;
        }

        var carpeta = config["DataProtection:Carpeta"] is { Length: > 0 } c ? c : Path.Combine(env.ContentRootPath, "claves-web");
        var dp = services.AddDataProtection().SetApplicationName("FEP.Web");
        if (SePuedeEscribir(carpeta))
        {
            dp.PersistKeysToFileSystem(new DirectoryInfo(carpeta));
            if (OperatingSystem.IsWindows())
            {
                dp.ProtectKeysWithDpapi(protectToLocalMachine: true);
            }
        }
        else
        {
            Console.Error.WriteLine($"FEP.Web: no se puede escribir en '{carpeta}'; las claves de sesión vivirán en memoria y caducarán al reiniciar.");
        }
    }

    private static bool SePuedeEscribir(string carpeta)
    {
        try
        {
            Directory.CreateDirectory(carpeta);
            var prueba = Path.Combine(carpeta, ".prueba-escritura");
            File.WriteAllText(prueba, "");
            File.Delete(prueba);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
