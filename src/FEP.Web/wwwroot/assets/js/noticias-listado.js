// Página «Noticias» (Pages/Noticias.cshtml). Sin JavaScript todo funciona con enlaces y formularios GET; con él:
//  · busca mientras se escribe (a los 350 ms de la última tecla y con 2 letras o más; Enter, al momento);
//  · las píldoras de temática, los × de los filtros puestos, la paginación y los desplegables cambian los resultados sin
//    recargar la página: se pide la misma página al servidor y se cambia solo el bloque [data-ntl-vivo];
//  · la dirección se actualiza (se puede copiar o volver atrás) y los campos vacíos no se envían (noticias?anio=2026).
(() => {
  const buscar = document.querySelector('[data-ntl-buscar]');
  let vivo = document.querySelector('[data-ntl-vivo]');
  if (!buscar || !vivo || !window.fetch || !window.DOMParser) return;
  const q = buscar.elements.q;
  const sinAnimar = matchMedia('(prefers-reduced-motion: reduce)');
  let peticion = null, espera = 0, ultima = location.pathname + location.search;

  // En móvil las píldoras van en una fila que se desliza: la elegida, a la vista (sin mover la página).
  const verPildora = () => {
    const fila = vivo.querySelector('.ntl-temas'), a = fila?.querySelector('[aria-current]');
    if (a && fila.scrollWidth > fila.clientWidth) fila.scrollLeft = a.offsetLeft - (fila.clientWidth - a.offsetWidth) / 2;
  };
  verPildora();

  // Dirección del listado con estos datos, sin los vacíos; sin año no hay mes (como en la API).
  const direccion = datos => {
    const p = new URLSearchParams();
    for (const [k, v] of datos) if (String(v).trim() && !(k === 'mes' && !datos.get('anio'))) p.set(k, String(v).trim());
    p.delete('pagina');
    const s = p.toString();
    return 'noticias' + (s ? '?' + s : '');
  };

  async function cargar(url, { historial = 'push', subir = false } = {}) {
    const destino = new URL(url, location.href);
    const clave = destino.pathname + destino.search;
    if (clave === ultima && historial !== 'none') return;
    peticion?.abort();
    const esta = peticion = new AbortController();
    vivo.setAttribute('aria-busy', 'true');
    try {
      const r = await fetch(destino, { signal: esta.signal, headers: { Accept: 'text/html' } });
      const doc = new DOMParser().parseFromString(await r.text(), 'text/html');
      const nuevo = doc.querySelector('[data-ntl-vivo]');
      if (!nuevo) throw new Error('Sin resultados en la respuesta');
      const poner = () => { vivo.replaceWith(nuevo); vivo = nuevo; document.title = doc.title; verPildora(); };
      if (document.startViewTransition && !sinAnimar.matches) await document.startViewTransition(poner).updateCallbackDone;
      else poner();
      ultima = clave;
      if (historial === 'push') history.pushState(null, '', destino);
      else if (historial === 'replace') history.replaceState(null, '', destino);
      // El buscador de la cabecera lleva los filtros que se acaban de poner.
      const p = destino.searchParams;
      for (const k of ['anio', 'mes', 'tema', 'seccion']) buscar.elements[k].value = p.get(k) || '';
      if (document.activeElement !== q) q.value = p.get('q') || '';
      if (subir) vivo.scrollIntoView({ behavior: sinAnimar.matches ? 'auto' : 'smooth', block: 'start' });
    } catch (e) {
      if (e.name !== 'AbortError') location.href = destino;   // si algo falla, la página de siempre
    } finally {
      if (peticion === esta) { vivo.setAttribute('aria-busy', 'false'); peticion = null; }
    }
  }

  // Buscador: mientras se escribe, sustituye la entrada del historial (no una por tecla); Enter, una nueva.
  const conTexto = () => { const d = new FormData(buscar); return direccion(d); };
  q.addEventListener('input', () => {
    clearTimeout(espera);
    const t = q.value.trim();
    if (t.length === 1) return;   // la API pide al menos dos letras
    espera = setTimeout(() => cargar(conTexto(), { historial: 'replace' }), 350);
  });
  buscar.addEventListener('submit', e => {
    e.preventDefault();
    clearTimeout(espera);
    if (q.value.trim().length === 1) { buscar.submit(); return; }   // el servidor explica el aviso
    cargar(conTexto());
  });

  // Píldoras, × de los filtros, «Quitar todo», «Ver todas» y paginación (esta, subiendo al principio de la lista).
  document.addEventListener('click', e => {
    const a = e.target.closest('[data-ntl-vivo] a[href^="noticias"]');
    if (!a || e.ctrlKey || e.metaKey || e.shiftKey || e.button !== 0) return;
    e.preventDefault();
    cargar(a.getAttribute('href'), { subir: !!a.closest('.ntl-pag') });
  });

  // Desplegables de año, mes y temática.
  document.addEventListener('change', e => {
    const form = e.target.closest('[data-ntl-filtros]');
    if (!form) return;
    const d = new FormData(form);
    if (e.target.name === 'anio' && !e.target.value) d.delete('mes');
    d.set('q', q.value);
    cargar(direccion(d));
  });
  document.addEventListener('submit', e => {
    const form = e.target.closest('[data-ntl-filtros]');
    if (form) { e.preventDefault(); cargar(direccion(new FormData(form))); }
  });

  // Atrás / adelante.
  addEventListener('popstate', () => cargar(location.href, { historial: 'none' }));
})();
