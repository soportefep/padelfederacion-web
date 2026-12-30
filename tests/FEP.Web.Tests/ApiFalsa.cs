using System.Net;
using System.Text;
using FEP.Web.Api;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace FEP.Web.Tests;

/// <summary>FEP.Api falsa: responde por ruta con JSON fijo, o falla entera. Cuenta las llamadas.</summary>
public sealed class ApiFalsa : HttpMessageHandler
{
    private readonly Dictionary<string, (HttpStatusCode Estado, string Json)> respuestas = [];

    /// <summary>Si es true, toda llamada falla como si la API estuviera apagada.</summary>
    public bool Caida { get; set; }

    /// <summary>Si es true, los POST se reciben pero la respuesta no llega (se agota el tiempo de espera).</summary>
    public bool SinRespuesta { get; set; }

    /// <summary>Lo que tarda en responder; si se agota la espera del cliente, falla como la de verdad.</summary>
    public TimeSpan? Tarda { get; set; }

    /// <summary>Se llama al recibir cada POST, para cambiar lo que se responde después.</summary>
    public Action? AlRecibirPost { get; set; }

    public int Llamadas { get; private set; }

    /// <summary>Cabecera Authorization de cada petición que la lleva (ruta, valor).</summary>
    public List<(string Ruta, string Valor)> Autorizaciones { get; } = [];

    /// <summary>Peticiones recibidas: método, ruta con consulta, cuerpo y cabecera X-Forwarded-For.</summary>
    public List<(string Metodo, string Ruta, string? Cuerpo, string? Ip)> Peticiones { get; } = [];

    public ApiFalsa Responde(string rutaYConsulta, string json, HttpStatusCode estado = HttpStatusCode.OK)
    {
        respuestas[rutaYConsulta] = (estado, json);
        return this;
    }

    /// <summary>Respuesta solo para un método (p. ej. POST); tiene prioridad sobre la de la ruta sin método.</summary>
    public ApiFalsa Responde(HttpMethod metodo, string rutaYConsulta, string json, HttpStatusCode estado = HttpStatusCode.OK)
    {
        respuestas[metodo.Method + " " + rutaYConsulta] = (estado, json);
        return this;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Llamadas++;
        if (Caida)
        {
            throw new HttpRequestException("No se puede conectar con la API (falsa).");
        }
        if (request.Method == HttpMethod.Post)
        {
            AlRecibirPost?.Invoke();
        }
        var ruta = request.RequestUri!.PathAndQuery;
        if (request.Headers.Authorization is { } auth)
        {
            lock (Autorizaciones)
            {
                Autorizaciones.Add((ruta, auth.ToString()));
            }
        }
        var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var ip = request.Headers.TryGetValues("X-Forwarded-For", out var ips) ? string.Join(",", ips) : null;
        lock (Peticiones)
        {
            Peticiones.Add((request.Method.Method, ruta, cuerpo, ip));
        }
        if (SinRespuesta && request.Method == HttpMethod.Post)
        {
            throw new TaskCanceledException("Tiempo de espera agotado (falso).");
        }
        if (Tarda is { } espera)
        {
            await Task.Delay(espera, cancellationToken);
        }
        var (estado, json) = respuestas.TryGetValue(request.Method.Method + " " + ruta, out var m) ? m
            : respuestas.TryGetValue(ruta, out var r) ? r : (HttpStatusCode.NotFound, "{}");
        return new HttpResponseMessage(estado) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    /// <summary>Respuestas con la forma del contrato de FEP.Api (docs/api/openapi.json), con datos inventados.</summary>
    public static ApiFalsa ConDatos() => new ApiFalsa()
        .Responde("/api/v1/contenidos/noticias?pagina=1&limite=24", """
            {"total":2,"pagina":1,"limite":24,"items":[
              {"id":3001,"titulo":"España gana la final de prueba","resumen":"Resumen de prueba.","fecha":"2026-12-01T00:00:00",
               "imagenUrl":"https://www.padelfederacion.es/imagenes/n1.jpg","enlace":"https://www.padelfederacion.es/noticia.asp?Idnoticia=3001",
               "externo":false,"visitas":10,"etiquetas":["Selección Española"],"campoNuevo":"se ignora"},
              {"id":3000,"titulo":"Titular de prueba","resumen":null,"fecha":"2026-11-30T00:00:00","imagenUrl":null,"enlace":null,
               "externo":false,"visitas":0,"etiquetas":[]}
            ]}
            """)
        .Responde("/api/v1/federacion/federaciones", """
            [{"id":2,"nombre":"Federación Aragonesa de Pádel","abreviatura":"ARA","idComunidad":2,"web":null,"banderaUrl":null},
             {"id":0,"nombre":"Federación Española de Pádel","abreviatura":"FEP","idComunidad":null,"web":"https://www.padelfederacion.es",
              "banderaUrl":"https://www.padelfederacion.es/refs/images/0.jpg"},
             {"id":1,"nombre":"Federación Andaluza de Pádel","abreviatura":"AND","idComunidad":1,"web":"https://www.fap.es",
              "banderaUrl":"https://www.padelfederacion.es/banderas/and.png"}]
            """)
        // Reloj de los tests: 02/12/2026 → calendario y torneos de 2026 y 2027.
        .Responde("/api/v1/competicion/calendario?federacion=0&anio=2026", """
            {"federacion":0,"anio":2026,"documentos":null,"solicitudOrganizacionAbierta":false,"pruebas":[
              {"id":1,"fechaInicio":"2026-12-11","fechaFin":"2026-12-13","campeonato":"Cto. España en Silla de prueba","idCategoria":10,
               "categoria":"SILLA RUEDAS","sede":"Arroyomolinos","idTorneo":31320,"grupos":["silla"]},
              {"id":2,"fechaInicio":"2026-12-20","fechaFin":null,"campeonato":"Prueba Sub 23","idCategoria":5,"categoria":"Sub 23",
               "sede":null,"idTorneo":null,"grupos":[]}]}
            """)
        .Responde("/api/v1/competicion/calendario?federacion=0&anio=2027", """
            {"federacion":0,"anio":2027,"documentos":null,"solicitudOrganizacionAbierta":false,"pruebas":[
              {"id":3,"fechaInicio":"2027-07-01","fechaFin":"2027-07-03","campeonato":"Absoluta y Veteranos de prueba","idCategoria":9,
               "categoria":"Absoluta y Veteranos","sede":null,"idTorneo":null,"grupos":["absoluto","veteranos"]}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&inscripcion=abierta&limite=100", """
            {"total":1,"pagina":1,"limite":100,"items":[
              {"id":31320,"federacion":0,"nombre":"Cto. España en Silla de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
               "finInscripcion":"2026-12-02T12:00:00","club":null,"ciudad":"Arroyomolinos","modalidad":"PADEL","tipo":"PAREJAS"}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&inscripcion=abierta&limite=100",
            """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        // Agenda FEP · Eventos: todos los torneos de la FEP de 2026 y 2027, de parejas y ligas.
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=false&limite=100", """
            {"total":2,"pagina":1,"limite":100,"items":[
              {"id":31320,"federacion":0,"nombre":"Cto. España en Silla de prueba","fechaInicio":"2026-12-11","fechaFin":"2026-12-13",
               "finInscripcion":"2026-12-02T12:00:00","club":"Club de prueba","ciudad":"Arroyomolinos","modalidad":"PADEL","tipo":"PAREJAS",
               "cartelUrl":"https://www.padelfederacion.es/Paginas/Torneos/2026/cartel%20silla.jpg","grupos":["silla"]},
              {"id":31292,"federacion":0,"nombre":"Máster de Menores de prueba","fechaInicio":"2026-11-20","fechaFin":"2026-11-22",
               "finInscripcion":"2026-11-10T12:00:00","club":null,"ciudad":"Mérida","modalidad":"PADEL","tipo":"PAREJAS",
               "cartelUrl":null,"grupos":["menores"]}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=true&limite=100", """
            {"total":1,"pagina":1,"limite":100,"items":[
              {"id":28677,"federacion":0,"nombre":"Copa de Ligas de prueba","fechaInicio":"2027-01-15","fechaFin":"2027-01-17",
               "finInscripcion":null,"club":null,"ciudad":null,"modalidad":"PADEL","tipo":"EQUIPOS","cartelUrl":null,"grupos":[]}]}
            """)
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=false&limite=100",
            """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2026&liga=true&limite=100&tipo=PAREJAS",
            """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100&tipo=PAREJAS",
            """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        .Responde("/api/v1/competicion/torneos?federacion=0&temporada=2027&liga=true&limite=100",
            """{"total":0,"pagina":1,"limite":100,"items":[]}""")
        // Patrocinadores con su nivel (columna Nivel ya creada y rellenada).
        .Responde("/api/v1/contenidos/patrocinadores", """
            [{"nombre":"Marca Principal","tipo":"patrocinador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/principal.png","enlace":"https://principal.example","orden":1,"nivel":"principal"},
             {"nombre":"Marca Sin Nivel","tipo":"patrocinador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/sinnivel.png","enlace":null,"orden":2,"nivel":null},
             {"nombre":"Césped Homologado","tipo":"patrocinador","logoUrl":"https://www.padelfederacion.es/refs/images/banners/cesped.png","enlace":"https://cesped.example","orden":3,"nivel":"homologado"},
             {"nombre":"Sin Logo","tipo":"patrocinador","logoUrl":null,"enlace":null,"orden":4,"nivel":"principal"}]
            """)
        // Cursos de formación con la inscripción abierta.
        .Responde("/api/v1/formacion/convocatorias", """
            [{"categoria":"monitor","tipoCurso":"EntrenadorN1","titulo":"Curso de prueba 1","fechaInicio":"2026-12-12","fechaFin":"2026-12-14","lugar":null,"localidad":"Madrid","fechaLimiteInscripcion":"2026-12-10T23:59:00"},
             {"categoria":"juez","tipoCurso":"JuezArbitro","titulo":"Curso de prueba 2","fechaInicio":null,"fechaFin":null,"lugar":null,"localidad":null,"fechaLimiteInscripcion":"2026-12-20T23:59:00"},
             {"categoria":"foco","tipoCurso":"FOCO","titulo":"Curso de prueba 3","fechaInicio":null,"fechaFin":null,"lugar":null,"localidad":null,"fechaLimiteInscripcion":"2027-01-15T23:59:00"}]
            """)
        // Menú de la web (SFEP_Web_Menu) con la forma real: opciones madre sin enlace y subopciones.
        .Responde("/api/v1/contenidos/menu", """
            [{"id":1,"texto":"Inicio","enlace":"https://www.padelfederacion.es/Home","ventana":"_parent","icono":"fa fa-home","orden":1,"hijos":[]},
             {"id":3,"texto":"Competición","enlace":null,"ventana":null,"icono":"fa fa-trophy","orden":3,"hijos":[
               {"id":20,"texto":"Calendario FEP","enlace":"https://www.padelfederacion.es/CalendarioFEP","ventana":"_parent","icono":null,"orden":5,"hijos":[]},
               {"id":99,"texto":"Página nueva &amp; de prueba","enlace":"https://www.padelfederacion.es/Nueva","ventana":"_parent","icono":null,"orden":6,"hijos":[]},
               {"id":98,"texto":"Sin enlace","enlace":"#","ventana":null,"icono":null,"orden":7,"hijos":[]}]}]
            """);
}

/// <summary>Reloj fijo para los tests: 02/12/2026 10:00 UTC.</summary>
public sealed class RelojFijo : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);
}

/// <summary>La web en memoria, con su cliente de la API apuntando a <see cref="ApiFalsa"/>.</summary>
public sealed class FabricaWeb(ApiFalsa api) : WebApplicationFactory<Program>
{
    public ApiFalsa Api { get; } = api;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("FepApi:UrlBase", "https://api.test/");
        builder.ConfigureServices(s =>
        {
            s.AddHttpClient<ClienteFepApi>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient(ClienteFepApi.Lento).ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddSingleton<TimeProvider>(new RelojFijo());
            s.AddHttpClient(nameof(FEP.Web.Asistente.ProxyAsistente)).ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.BuscoPareja.ClienteBuscoPareja>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.Certificados.ClienteCertificados>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.Certificados.ClienteResponsables>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.MiPortal.ClienteMiPortal>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.MiClub.ClienteMiClub>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.Federacion.ClientePortalFederado>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.Licencias.ClienteConsultaLicencia>().ConfigurePrimaryHttpMessageHandler(() => Api);
            s.AddHttpClient<FEP.Web.Licencias.FotosCarne>().ConfigurePrimaryHttpMessageHandler(() => Api);
        });
    }
}
