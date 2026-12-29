using System.Text.Encodings.Web;
using System.Text.Unicode;
using FEP.Web.Api;
using FEP.Web.Asistente;
using FEP.Web.Portada;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.WebEncoders;

var builder = WebApplication.CreateBuilder(args);

// Rutas de la web actual que se conservan (enlaces guardados y buscadores): misma página con la dirección antigua.
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AddPageRoute("/Index", "index.html");
    o.Conventions.AddPageRoute("/AvisoLegal", "Aviso_Legal");
    o.Conventions.AddPageRoute("/PoliticaPrivacidad", "Politica_Privacidad");
    o.Conventions.AddPageRoute("/PoliticaCookies", "Politica_Cookies");
    o.Conventions.AddPageRoute("/Noticia", "noticia.asp");   // noticia.asp?Idnoticia=N (la ruta no distingue mayúsculas)
    o.Conventions.AddPageRoute("/Noticia", "Post");   // Post?Id=N, la de la web del circuito de menores
    o.Conventions.AddPageRoute("/Noticias", "Noticias.asp");   // ?anonoti=&mesnoti=&tematica= (los filtros de la web actual)
    o.Conventions.AddPageRoute("/Noticias", "News.asp");
    o.Conventions.AddPageRoute("/Buscar", "busqueda.asp");   // en la web actual da 404; sus formularios mandaban «textobusqueda»
    o.Conventions.AddPageRoute("/SolicitarCertificado", "Certificados");   // la dirección antigua, con y sin .asp
    o.Conventions.AddPageRoute("/SolicitarCertificado", "Certificados.asp");
    o.Conventions.AddPageRoute("/Certificado", "Camp_Equipos_Certificado_Acceso.asp");
    o.Conventions.AddPageRoute("/Certificado", "Camp_Parejas_DescargarCertificado.asp");
    o.Conventions.AddPageRoute("/Certificado", "Camp_Parejas_DescargarCertificado");   // así la enlazaba la web actual
    o.Conventions.AddPageRoute("/FirmarAutorizaciones", "Camp_Equipos_Firmar_Acceso.asp");
    o.Conventions.AddPageRoute("/FirmarAutorizaciones", "Camp_Equipos_Firmar_Acceso");
    o.Conventions.AddPageRoute("/FirmarAutorizaciones", "Camp_Parejas_AccesoClausulas.asp");
    o.Conventions.AddPageRoute("/FirmarAutorizaciones", "Camp_Parejas_AccesoClausulas");
    o.Conventions.AddPageRoute("/SolicitarClave", "Licencias_SolicitaClave.asp");
    o.Conventions.AddPageRoute("/SolicitarClave", "Licencias_SolicitaClave");
    o.Conventions.AddPageRoute("/PortalFederado", "Portal-del-Federado");   // la dirección de la web actual (sin .asp)
    o.Conventions.AddPageRoute("/PortalFederado", "Portal_Federado.asp");
    o.Conventions.AddPageRoute("/EliminarInscripcion", "Camp_Parejas_ModInscripcion.asp");
    o.Conventions.AddPageRoute("/EliminarInscripcion", "Camp_Parejas_ModInscripcionOK.asp");
    o.Conventions.AddPageRoute("/EliminarEquipo", "Camp_Equipos_ModificarEquipo.asp");
    o.Conventions.AddPageRoute("/CrearEquipo", "Camp_Equipos_Nuevo.asp");
    o.Conventions.AddPageRoute("/PreinscribirClub", "Camp_Equipos_InscPrevia.asp");
    o.Conventions.AddPageRoute("/ClubesPreinscritos", "Camp_Equipos_Clubes.asp");
    o.Conventions.AddPageRoute("/PagoCopa", "Copa_AbonoFed.asp");
    // La Federación: las direcciones de la web actual (con y sin .asp).
    o.Conventions.AddPageRoute("/OrganosGobierno", "Organos_De_Gobierno");
    o.Conventions.AddPageRoute("/OrganosGobierno", "Organos_Gobierno.asp");
    o.Conventions.AddPageRoute("/EquipoFep", "Equipo_FEP");
    o.Conventions.AddPageRoute("/EquipoFep", "Equipo_FEP.asp");
    o.Conventions.AddPageRoute("/Transparencia", "Ley_De_Transparencia");
    o.Conventions.AddPageRoute("/Transparencia", "Ley_De_Transparencia.asp");
    o.Conventions.AddPageRoute("/Federaciones", "Federaciones.asp");   // «/Federaciones» ya es la ruta nueva (sin mayúsculas)
    o.Conventions.AddPageRoute("/Federacion", "Datos_Federacion.asp");   // ?Id=N
    o.Conventions.AddPageRoute("/Federacion", "Datos_Federacion");
    o.Conventions.AddPageRoute("/Clubes", "Clubes.asp");   // ?fed=&textobuscado= («/Clubes» ya es la ruta nueva)
    o.Conventions.AddPageRoute("/Club", "Club.asp");   // ?id=
    o.Conventions.AddPageRoute("/Circulares", "Documentos_Circulares.asp");
    foreach (var ruta in FEP.Web.Pages.DocumentosModel.Rutas)   // estatutos, memorias… y las direcciones antiguas
    {
        o.Conventions.AddPageRoute("/Documentos", ruta);
    }
    // Rankings y estadísticas: la pestaña sale de la dirección antigua (RankingsModel.RutasAntiguas).
    foreach (var ruta in FEP.Web.Pages.RankingsModel.RutasAntiguas.Keys)
    {
        o.Conventions.AddPageRoute("/Rankings", ruta.TrimStart('/'));
    }
    o.Conventions.AddPageRoute("/Rankings", "Rankings.asp");
    o.Conventions.AddPageRoute("/Estadisticas", "Estadisticas.asp");
    o.Conventions.AddPageRoute("/Estadisticas", "Silla-Ruedas-Est");
    o.Conventions.AddPageRoute("/Estadisticas", "Silla-Ruedas-Est.asp");
    // «Busco pareja» (/busco-pareja) ya atiende la dirección de la web de menores, Busco-Pareja?IdTorneo=…: las rutas no
    // distinguen mayúsculas.
});
// Razor escribe tildes y eñes tal cual (por defecto las convierte en &#xF3;…). Sigue escapando <, >, & y comillas.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
builder.Services.AddMemoryCache();

// Dirección de FEP.Api. Si no es válida, la web no arranca (mejor fallar al desplegar que funcionar mal).
builder.Services.AddOptions<OpcionesFepApi>()
    .Bind(builder.Configuration.GetSection(OpcionesFepApi.Seccion))
    .Validate(o => o.EsValida(), "FepApi:UrlBase debe ser una URL https (http solo en localhost) y FepApi:TiempoMaximoSegundos estar entre 1 y 30 (TiempoInscritosSegundos, entre 1 y 120).")
    .ValidateOnStart();

// La web llama a la API desde el servidor (no desde el navegador): no necesita CORS y la dirección de la API no se expone.
builder.Services.AddHttpClient<ClienteFepApi>((sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
    http.BaseAddress = o.Base;
    http.Timeout = TimeSpan.FromSeconds(o.TiempoMaximoSegundos);
});
// El mismo cliente con más tiempo de espera, solo para los inscritos de un torneo (se piden aparte de la ficha).
builder.Services.AddHttpClient(ClienteFepApi.Lento, (sp, http) =>
{
    var o = sp.GetRequiredService<IOptions<OpcionesFepApi>>().Value;
    http.BaseAddress = o.Base;
    http.Timeout = TimeSpan.FromSeconds(o.TiempoInscritosSegundos);
});
builder.Services.AddScoped<ContenidoPortada>();
// Calendario, campeonatos y ficha de torneo (con la misma caché que la portada).
builder.Services.AddScoped<FEP.Web.Competicion.ContenidoCompeticion>();
// Buscadores de personas (licencias y ranking), con su límite por visitante.
builder.Services.AddScoped<FEP.Web.Buscadores.BuscadorRanking>();
builder.Services.AddScoped<FEP.Web.Rankings.ContenidoRankings>();
builder.Services.AddSingleton<FEP.Web.Buscadores.LimiteBusquedas>();
// Reloj del sistema (los tests lo sustituyen por uno fijo).
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<FEP.Web.Licencias.TramiteLicencias>();
// FEPi: la web reenvía las preguntas del chat a FEP.Api (el navegador sigue sin llamar a la API).
builder.Services.AddProxyAsistente();
// «Busco pareja» de los torneos de menores: la web llama a FEP.Api desde el servidor, con su límite por visitante.
FEP.Web.BuscoPareja.BuscoParejaExtensions.AddBuscoPareja(builder.Services);
// Certificados de participación de los torneos por equipos (con la clave personal; PDF compuesto en memoria).
FEP.Web.Certificados.CertificadosExtensions.AddCertificados(builder.Services);
// Firma y certificado del capitán/a, los coach y los jueces-árbitros de los torneos por equipos.
FEP.Web.Certificados.ResponsablesExtensions.AddResponsables(builder.Services);
// Mi Portal: sesión con licencia y clave (la web guarda el token de FEP.Api en una cookie cifrada).
FEP.Web.MiPortal.MiPortalExtensions.AddMiPortal(builder.Services, builder.Environment);
FEP.Web.MiClub.MiClubExtensions.AddMiClub(builder.Services, builder.Environment);
// Formularios viejos: aviso en vez de 400; claves de sesión y formularios guardadas en disco fuera de desarrollo.
FEP.Web.Formularios.FormulariosExtensions.AddFormularios(builder.Services, builder.Configuration, builder.Environment);
// «Consultar tu licencia», con la licencia y la clave personal.
FEP.Web.Licencias.ConsultaLicenciaExtensions.AddConsultaLicencia(builder.Services);
// Portal de atención al federado/a: la consulta va a FEP.Api, que la manda por correo a la FEP.
FEP.Web.Federacion.PortalFederadoExtensions.AddPortalFederado(builder.Services);

var app = builder.Build();

FEP.Web.Infraestructura.VisitanteCloudflare.UseVisitanteCloudflare(app);   // la IP del visitante, no la de Cloudflare

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.Use(FEP.Web.Pages.NoEncontradaModel.Ensenar);   // una dirección que no existe, con su página y no en blanco
app.Use(FEP.Web.Pages.PreinscribirClubModel.ApuntarInicio);   // antes de leer los ficheros que se suben
app.UseStaticFiles();
FEP.Web.Competicion.DireccionesAntiguas.UseDireccionesAntiguas(app);   // CalendarioFEP, Torneos_Previo.asp… → páginas nuevas (301)
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
app.MapProxyAsistente();

await app.RunAsync();

/// <summary>Punto de entrada; público para los tests (WebApplicationFactory).</summary>
public partial class Program;
