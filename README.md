# padelfederacion-web

Portada de la Federación Española de Pádel con el diseño **Estilo Premier**
(origen: `DemosWeb/demo3/estilo-premier.html`).

## Estructura

```
index.html                     Portada (marcado)
assets/css/styles.css          Estilos (tokens en :root, responsive, reduced-motion)
assets/js/main.js              Hero, cuenta atrás, carruseles, megamenú y menú móvil
assets/img/logo-fep-negativo.svg
```

Sitio estático, sin dependencias ni build. Fuentes: Saira / Saira Condensed (Google Fonts).

## Ver en local

```powershell
npx serve .
```

o cualquier servidor estático apuntando a la raíz.

## Pendiente / contenido de demo

- Fotos de noticias, torneos y patrocinadores se cargan desde `www.padelfederacion.es/refs/...`;
  las banderas autonómicas, desde Wikimedia Commons.
- Formularios (licencia, ranking, newsletter) y el selector "Tu federación" aún no tienen backend.
- Textos del hero y fecha de la cuenta atrás están fijados en `assets/js/main.js`
  (`HERO`, `EVENT_START`).
- Enlaces `href="#"`: federaciones autonómicas, FIP, redes sociales, patrocinadores y legales.
