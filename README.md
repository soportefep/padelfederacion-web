# padelfederacion-web

Web pública de la Federación Española de Pádel con el diseño **Estilo Premier**
(origen: `DemosWeb/demo3/estilo-premier.html`). De momento, la portada y los especiales de la Selección.

## Stack

| Capa | Tecnología |
|---|---|
| Frontend | ASP.NET Core 10 (Razor Pages): el HTML se pinta en el servidor |
| Backend | C# |
| API | FEP.Api (ASP.NET Core Web API, repositorio `fep-api`) |
| Base de datos | SQL Server (la actual), solo a través de la API |

La web **no accede a la base de datos**: todos los datos los pide a FEP.Api desde el servidor. El navegador nunca
llama a la API, así que no hace falta CORS y la dirección de la API no queda expuesta. Cuando llegue el inicio de
sesión (paso 15 de `fep-api`), este mismo servidor guardará los tokens y el navegador solo tendrá una cookie segura.

## Estructura

```
FEP.Web.sln
src/FEP.Web/
  Program.cs                   Arranque: Razor Pages, cliente de la API, caché
  Api/                         Cliente de FEP.Api y forma de sus respuestas (contrato: fep-api/docs/api/openapi.json)
  Portada/ContenidoPortada.cs  Datos de la API con caché (5 min) y respaldo si la API no responde
  Asistente/ProxyAsistente.cs  FEPi: reenvía el chat a FEP.Api (POST /api/v1/asistente/chat) con límite por visitante
  Pages/Shared/_Layout.cshtml  Marco común: <head>, franja (federaciones + idiomas), cabecera con FEPi, menú lateral y pie
  Pages/Index.cshtml           Portada (/ y /index.html)
  Pages/Especiales.cshtml      Especiales de la Selección (/especiales.html)
  Pages/Calendario, Campeonatos, Torneo  Competición (/calendario, /campeonatos, /torneo?id=), con Competicion/*.cs
  wwwroot/assets/              Estilos, scripts e imágenes (los de la maqueta, sin cambios salvo main.js)
  wwwroot/propuestas.html      Página interna de propuestas (estática)
tests/FEP.Web.Tests/           Web en memoria contra una API falsa
```

## Qué viene de la API

| Bloque | Endpoint | Si la API no responde |
|---|---|---|
| Noticias (mosaico, pestañas, titulares, vídeo) | `GET /api/v1/contenidos/noticias` | `assets/js/noticias.js` |
| Desplegable de federaciones (franja) y selector «Tu federación» | `GET /api/v1/federacion/federaciones` (con web y bandera) | Las 19 de la maqueta |
| FEPi, asistente con IA (burbuja y botón de la cabecera) | `POST /api/v1/asistente/chat`, a través de la web | El chat ofrece el formulario de contacto |
| Resto de bloques | — (siguen con los datos de la maqueta) | — |

## FEPi (asistente virtual)

Traído de `dev/web-fep-002` (`assets/js/fepi.js`, estilos en `assets/css/fepi.css`). Se abre con la burbuja o con el
botón FEPi de la cabecera (donde estaba la lupa del buscador). El navegador pregunta a esta web y el servidor
(`Asistente/ProxyAsistente.cs`) reenvía la conversación a FEP.Api sin tocarla, con hasta 95 s de espera.

- **Límite:** 6 preguntas por minuto y 60 por hora por visitante, contadas en la web (los mismos valores por defecto
  que la API). FEP.Api cuenta por IP y ahora recibe todas las preguntas desde la IP de este servidor: hay que subir su
  límite para esa IP o hacer que lea `X-Forwarded-For` (la web ya lo envía), o el chat se cortará con pocos usuarios.
- **Detrás de un proxy inverso** (IIS, nginx…), la IP del visitante llega en `X-Forwarded-For`: habrá que activar
  `UseForwardedHeaders` en `Program.cs` para que el límite se cuente por visitante y no por proxy.
- La clave de Anthropic y el resto de ajustes del asistente están en FEP.Api (`Asistente:*`), no en la web.

## Agenda FEP, Calendario FEP e idiomas

- **Agenda FEP · Eventos** (justo después de la portada, donde estaba el ticker): un cartel por evento en
  `Index.cshtml`, con cuenta atrás hasta el inicio (`data-start`; en juego, «En juego»; terminado, sin contador) y, si
  lleva `data-insc-fin` («Fecha tope de inscripción») y opcionalmente `data-insc-ini` (apertura), el plazo:
  «Inscripción abierta · del … al …», «Abre el …» o «Inscripción cerrada». Salen primero los que están por jugarse.
  Diseño oscuro, continuo con la portada y los reels; todos los eventos con la misma tarjeta en el carrusel.
  Carteles en `assets/img/eventos/` (JPG de 900 px de ancho, como los de la Home de padelfederacion.es,
  `refs/images/Banners/`).
- **Calendario FEP** (donde estaba la Agenda): el calendario por meses, de `assets/js/calendario.js`. Los años posteriores
  a `FEP_CALENDARIO_OFICIAL_HASTA` (ahora 2026) salen como **calendario tentativo**: aviso encima, meses con borde
  discontinuo y etiqueta «Tentativo» en cada prueba. Cuando se apruebe el calendario de 2027, basta con poner 2027.
- **Idiomas** (ES, EN, FR, DE, IT, JA, ZH): la elección se guarda en el navegador (`fep.idioma`), pero la web aún no está
  traducida.

Qué falta en la API para el resto de bloques y en qué orden: `fep-api/docs/web-nueva.md`.

**Respaldo:** si la API falla, da error o tarda más de 3 segundos, la página sale igual con los datos de la maqueta y
queda un aviso en el log. La web no vuelve a intentarlo hasta pasados 30 segundos, para no hacer esperar a cada visita.

## Competición: calendario, campeonatos y ficha de torneo

Primeras páginas de la pestaña Competición, con el diseño de la portada y la estructura de las de `web-fep-002`
(`calendariofep.html`, `campeonatos.html`, `campeonato-*.html`). Código en `src/FEP.Web/Competicion/` (datos con la
misma caché que la portada), `Pages/Calendario`, `Pages/Campeonatos`, `Pages/Torneo`, `assets/css/competicion.css` y
`assets/js/competicion.js` (filtros, cuentas atrás y «Compartir»; sin JS la página se ve entera).

| Página | Sustituye a | Endpoints | Qué tiene |
|---|---|---|---|
| `/calendario?anio=` | `Calendario.asp`, `CalendarioFEP.asp` | `/competicion/calendario/anios`, `/competicion/calendario` | Pruebas por meses (las de todo el año, «fecha por confirmar», al final), estado (en juego, finalizada), filtros por categoría, texto y «solo por celebrar», PDF del calendario, licitación y bases, aviso de solicitud de organización |
| `/calendario-territorial?fed=&anio=` | `CalendarioFT.asp` | `/federacion/federaciones`, `/competicion/calendario?federacion=` | Sin `fed`, las federaciones con sus pruebas del año para elegir una (las que no han cargado pruebas en la FEP llevan a su web); con `fed`, su calendario por meses (mismo diseño), su web y sin la licitación ni los PDF de la FEP |
| `/calendario-menores-ffaa`, `/calendario-veteranos-ffaa` | `Calendario_Menores_FFAA.asp`, `Calendario_Veteranos_FFAA.asp` | Los calendarios de todas las federaciones territoriales, a la vez | Las pruebas de menores (o de veteranos, incluidas las de «absoluta y veteranos») de todas las territoriales, con su federación, filtro por federación, marca «Puntuable FEP» (si el nombre dice «puntuable» o «RK FEP») y lo que dice el RTG de las puntuables |
| `/campeonatos?anio=` | `Campeonatos.asp` | `/competicion/torneos` (sin ligas) | Tres secciones: inscripción abierta (con cuenta atrás e «Inscribirme») , próximos y en juego (con la etiqueta «Inscripción cerrada» y la fecha en que cerró) y ya jugados. Filtros por tipo, categoría (incluye selecciones autonómicas) y texto |
| `/torneo?id=` | `Torneos_Previo.asp` → `Camp_Parejas`, `Camp_Silla`, `Camp_Equipos` | `/competicion/torneos/{id}`, `/competicion/torneos/{id}/inscritos`, `/competicion/torneos/{id}/cuadros` | Cabecera con cartel, plazo con cuenta atrás, categorías (género, nacidos, ranking, cuota), sede con mapa, documentos, jueces e información (el HTML de la gestión se pinta como texto). Debajo, con un filtro común por categoría y por jugador: **inscritos** (parejas con federación, ranking y puntos), **cuadros** (una columna por ronda, ganador marcado, campeones), **horarios** por día (hora, sede, pista, directo) y **resultados** (cuadro de honor y partidos jugados). Sin datos personales |

- **Menú Competición**: Calendarios (las cuatro páginas de arriba, que comparten cabecera con sus cuatro pestañas y el
  cuerpo `_CalendarioCuerpo`), Campeonatos y Rankings, cada uno en su columna.
- Las páginas antiguas de menores y veteranos FFAA eran texto escrito a mano (con las puntuables en verde). Las nuevas
  salen de los calendarios que cada federación carga en la gestión: si una no ha cargado el suyo, no aparece.
- Acepta los parámetros antiguos `?ano=` e `?idtorneo=`. Los filtros quedan en la dirección (`?cat=&tipo=&q=&pend=1`).
- **Imagen de cada prueba o torneo**: solo su cartel oficial (`cartelUrl`: el `FotoCartel` del torneo o el banner de
  eventos que enlaza a él). Si no lo tiene, el logo de la FEP. Las pruebas del calendario sin `idTorneo` se enlazan con
  el torneo de sus mismas fechas y nombre parecido; si hay empate, sin enlace (pero con el cartel si los empatados son la
  misma cita, en la misma sede, con un único cartel).
- **Accesos a cada torneo**: las tarjetas del calendario y de campeonatos llevan a `torneo?id=X#inscritos`, `#cuadros`,
  `#horarios` o `#resultados` según el momento (abierta: inscritos; próximo o en juego: inscritos, cuadros y horarios;
  jugado: resultados, cuadros e inscritos).
- **Siguen en la web actual**: el formulario de inscripción y el ranking de equipos absolutos. Los inscritos, cuadros y resultados salen de
  la API; mientras producción no tenga `/inscritos` y `/cuadros` (404), la ficha enlaza a la web actual para verlos.
- La **ficha** devuelve hoy un error 500 en la API de producción (`/competicion/torneos/{id}`): mientras, la página pinta
  la cabecera con los datos del listado y enlaza la ficha de la web actual.
- El menú, el pie, la portada (calendario y Agenda) enlazan ya a estas páginas. Las ligas y campeonatos por equipos de la
  Agenda siguen yendo a `Camp_Equipos.asp`.

## Ver en local

```powershell
dotnet run --project ..\fep-api\src\FEP.Api --launch-profile http
```

```powershell
dotnet run --project src\FEP.Web --launch-profile http
```

La web queda en http://localhost:5080 y pide los datos a la API en http://localhost:5125 (`appsettings.Development.json`).
Sin la API arrancada, o sin base de datos de pruebas, se ve con los datos de respaldo.

```powershell
dotnet test
```

En producción, la dirección de la API va en `FepApi:UrlBase` (por defecto `https://api.padelfederacion.es/`). Si no es
https (salvo localhost), la web no arranca.

## Pendiente / contenido de demo

- Fotos de noticias, torneos y patrocinadores descargadas en `wwwroot/assets/img/` (`noticias/`, `multimedia/`,
  `patrocinadores/`, `hero/`). Las banderas de respaldo se cargan desde Wikimedia Commons; con la API, son las de la BD.
- **Carrusel de portada en alta definición (pendiente de originales):** el servidor de la FEP solo guarda
  fotos de 650–860 px, que a pantalla completa se ven blandas (ampliarlas por software no lo arregla).
  Basta con dejar el original de cada diapositiva en `wwwroot/assets/img/hero/` con este nombre; mientras no
  exista, se muestra la foto de la noticia:

  | Archivo | Diapositiva | Foto que se muestra ahora |
  |---|---|---|
  | `portada-1.jpg` | Histórico doblete · Qatar 2026 | `noticias/1208982169.jpg` |
  | `portada-2.jpg` | Dos Copas del Mundo · COE | `noticias/8058683097.jpg` |
  | `portada-3.jpg` | Copa de España Ligas Autonómicas · El Prat | `hero/copa-espana-el-prat.jpg` |
  | `portada-4.jpg` | Cto. España Infantil y Junior · Aragón | `noticias/7801740348.jpg` |

  Formato: JPG horizontal, ≥ 2400 px de ancho, calidad 80–85 (≈ 400–700 KB), con el motivo principal hacia
  la derecha (el texto ocupa la mitad izquierda).
- **Reels de Instagram:** pegar los enlaces de los reels de @padelfederacion en `REELS`
  (`wwwroot/assets/js/main.js`). Con la lista vacía se muestran tarjetas que llevan al perfil.
- Formularios (licencia, ranking, newsletter) aún no tienen backend; el selector «Tu federación» ya lista las de la
  API, pero todavía no lleva a ninguna página.
- Textos del hero y fecha de la cuenta atrás están fijados en `wwwroot/assets/js/main.js` (`HERO`, `EVENT_START`).
- Enlaces `href="#"`: FIP, redes sociales, patrocinadores y legales.

## Publicar la demo (DemosWeb/demooficial)

`publicar/demooficial` es la copia estática de la web (portada, especiales, propuestas y `assets/`). Se sube **la carpeta
completa**, sobrescribiendo, para que `index.html` y sus CSS/JS vayan siempre a la par. Incluye un `web.config` (IIS) para
que el navegador compruebe siempre si hay versión nueva; si la demo diese error 500 tras subirlo, el servidor no permite
ese ajuste y basta con borrar el `web.config`.

## Rankings y estadísticas de jugador

Código en `src/FEP.Web/Rankings/` (datos con la caché de la portada), `Pages/Rankings`, `Pages/Estadisticas` y
`assets/css/rankings.css`.

| Página | Sustituye a | Endpoints | Qué tiene |
|---|---|---|---|
| `/rankings?s=&cat=&g=&pagina=&q=` | `Ranking_Absoluto`, `Ranking_Menores`, `Ranking_Veteranos`, `Ranking_Silla_Ruedas` (siguen funcionando y abren su pestaña) | `/competicion/rankings/tipos?federacion=0`, `/competicion/rankings/0/{tipo}` | Podio de los tres primeros (con la foto de su ficha si la tiene, también de menores, decisión de la FEP; si no, iniciales); pestañas absoluto, menores, veteranos y silla (salen de los rankings visibles de la API); categoría y género como chips; clasificación **completa** por páginas de 100 (la web actual solo enseñaba los 100 primeros); buscador por nombre o licencia dentro del ranking; fecha de actualización, jugadores, pruebas, PDF y evolución de cada puesto (si la API los da); «Cómo se calcula» |
| `/estadisticas?id=` | `Estadisticas.asp?id=`, `Silla-Ruedas-Est?id=PS…` | `/competicion/rankings/jugadores/{licencia}`, `…/0/{tipo}?licencia=`, `…/0/{tipo}/jugadores/{licencia}`, `…/jugadores/{licencia}/estadisticas` | Puesto en cada ranking de la FEP, desglose de torneos de cada ranking (en verde los de los últimos 12 meses), ficha (categoría, clubes, última pareja, mejor resultado), partidos, sets y juegos, gráfico de evolución en el Ranking Único y campeonatos por equipos |

- Sin el endpoint `…/estadisticas` (API anterior) la página sale igual, sin la ficha, el gráfico ni los equipos.
- **No se busca por DNI** (la web actual sí): solo por licencia o, desde «Buscar jugador/a», por nombre.
- El **ranking de equipos absolutos** sigue en la web actual (son clasificaciones históricas de 2017–2024).
- El menú, la portada (pestañas de rankings y buscador guiado), «Buscar jugador/a» y «Busca tu licencia» enlazan ya a
  estas páginas.
- **Rankings sin puesto calculado** (todos a 0, como hoy los de veteranos): se ordenan por los puntos del average (a
  igualdad, por los totales) y los empates comparten puesto. Lo hace la API nueva; con la API anterior lo hace la web
  (`ContenidoRankings.PorPuntos`, hasta 3.000 jugadores, con la clasificación entera en caché).
- **Estadísticas de jugador:** la ficha tiene los mismos datos que `Estadisticas.asp` (foto, licencia, categoría, clubes,
  partidos, sets y juegos con su %, última pareja y mejor clasificación), el gráfico de evolución en el Ranking Único y
  los campeonatos por equipos (Puntúa / Juega). Datos nuevos en «De un vistazo»: puesto y mejor puesto histórico en el
  Ranking Único, evolución en las últimas actualizaciones, torneos jugados en 12 meses, % de partidos ganados, hasta qué
  ronda ha llegado (mejor ronda por torneo) y parejas habituales. Todo eso sale del endpoint `…/estadisticas`; con la API
  anterior la página lo dice y enlaza la web actual.
