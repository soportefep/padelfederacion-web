// Páginas de competición (calendario, campeonatos y ficha de torneo): filtros en el navegador, cuentas atrás del plazo
// de inscripción, cambio de temporada y botón «Compartir». El HTML llega completo del servidor: sin JS se ve todo.
(() => {
  const $$ = (sel, el = document) => [...el.querySelectorAll(sel)];
  const norm = s => (s || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();

  // ---------- Temporada: cambia de año al elegirlo ----------
  $$('select[data-autoenvio]').forEach(s => s.addEventListener('change', () => s.form.submit()));

  // ---------- Filtros: categoría, tipo, federación, texto y «solo por celebrar» ----------
  // Los elementos llevan data-cat, data-tipo, data-fed, data-estado y data-q; cada grupo (mes o sección) se oculta si se queda
  // vacío. El estado de los filtros se guarda en la dirección (?cat=&tipo=&fed=&q=&pend=1&punt=1) para poder compartirla.
  const zona = document.querySelector('[data-filtrable]');
  if (zona) {
    // Al cambiar de temporada se conservan los filtros puestos (están en la dirección), como en la web antigua.
    $$('form', zona).forEach(fo => fo.addEventListener('formdata', e => {
      const puestos = new URLSearchParams(location.search);
      ['cat', 'tipo', 'fed', 'q', 'pend', 'punt'].forEach(k => { if (puestos.get(k) && !e.formData.has(k)) e.formData.set(k, puestos.get(k)); });
    }));
    // se vuelven a leer cuando llega contenido nuevo (los inscritos de la ficha se cargan aparte)
    let items = [], grupos = [];
    const leer = () => {
      items = $$('[data-item]', zona).map(el => ({ el, cat: el.dataset.cat, tipo: el.dataset.tipo || '', fed: el.dataset.fed || '', estado: el.dataset.estado, punt: !!el.dataset.punt, q: norm(el.dataset.q) }));
      grupos = $$('[data-grupo]', zona);
    };
    leer();
    const q = zona.querySelector('[data-f-q]'), pend = zona.querySelector('[data-f-pend]'), punt = zona.querySelector('[data-f-punt]');
    const status = zona.querySelector('[data-f-status]'), vacio = zona.querySelector('[data-f-vacio]');
    const f = { cat: '', tipo: '', fed: '', q: '', pend: false, punt: false };
    const conFed = !!zona.querySelector('[data-f-fed]');

    const pulsa = (attr, val) => $$(`[${attr}]`, zona).forEach(b => b.setAttribute('aria-pressed', b.getAttribute(attr) === val));
    // Regla del mes: las barras que se ven suben a la primera fila libre, para que no queden huecos al filtrar.
    const recolocar = regla => {
      const libres = [];
      $$('[data-barra]', regla).filter(b => !b.hidden).forEach(b => {
        const d = +b.style.getPropertyValue('--d'), h = +b.style.getPropertyValue('--h');
        let r = libres.findIndex(fin => fin < d);
        if (r < 0) r = libres.length;
        libres[r] = h;
        b.style.setProperty('--r', r);
      });
      regla.style.setProperty('--carriles', libres.length);
      const mas = regla.parentElement.querySelector('[data-regla-mas]');
      if (mas) mas.hidden = libres.length <= 6;
    };
    zona.addEventListener('click', e => {
      const mas = e.target.closest('[data-regla-mas]');
      if (!mas) return;
      const abierta = mas.parentElement.querySelector('.cp-regla').classList.toggle('is-abierta');
      mas.setAttribute('aria-expanded', abierta);
      mas.textContent = abierta ? 'Ver menos' : 'Ver todas las barras';
    });
    const aplicar = (guardar = true) => {
      const palabras = norm(f.q).split(/\s+/).filter(Boolean);
      let n = 0;
      items.forEach(it => {
        const on = (!f.cat || it.cat === f.cat) && (!f.tipo || it.tipo === f.tipo) && (!f.fed || it.fed === f.fed)
          && (!f.pend || (it.estado !== 'finalizada' && it.estado !== 'cancelado')) && (!f.punt || it.punt) && palabras.every(w => it.q.includes(w));
        it.el.hidden = !on;
        if (on) n++;
      });
      // barras de la regla de cada mes: se ven si se ve su tarjeta
      const visibles = new Set(items.filter(it => !it.el.hidden).map(it => it.el.dataset.id));
      $$('[data-barra]', zona).forEach(b => { b.hidden = !visibles.has(b.dataset.barra); });
      $$('.cp-regla', zona).forEach(recolocar);
      grupos.forEach(g => {
        const vis = $$('[data-item]', g).filter(el => !el.hidden).length;
        g.hidden = vis === 0;
        const c = g.querySelector('[data-grupo-n]');
        // mapa de la temporada: cuenta lo que se ve y quita los meses vacíos
        const mapa = g.id && document.querySelector(`.cp-mapa a[href="#${g.id}"]`);
        if (mapa) { mapa.lastElementChild.textContent = vis; mapa.parentElement.hidden = vis === 0; }
        if (c) c.textContent = /\d+ prueba/.test(c.textContent) || c.dataset.pal ? `${vis} ${vis === 1 ? 'prueba' : 'pruebas'}` : vis;
      });
      const filtrando = f.cat || f.tipo || f.fed || f.q || f.pend || f.punt;
      // resultados plegados por cuadro: al filtrar se abren los que tienen algo
      if (filtrando) $$('details[data-grupo]', zona).forEach(d => { if (!d.hidden) d.open = true; });
      if (vacio) vacio.hidden = n > 0 || !items.length;
      if (status) status.textContent = filtrando ? `${n} de ${items.length} con estos filtros.` : '';
      if (guardar) {
        const u = new URL(location.href);
        // ?fed= solo es un filtro donde hay chips de federación (en los calendarios territoriales elige la federación)
        [['cat', f.cat], ['tipo', f.tipo], ...(conFed ? [['fed', f.fed]] : []), ['q', f.q.trim()], ['pend', f.pend ? '1' : ''], ['punt', f.punt ? '1' : '']].forEach(([k, v]) => v ? u.searchParams.set(k, v) : u.searchParams.delete(k));
        history.replaceState(null, '', u);
      }
    };
    $$('[data-grupo-n]', zona).forEach(c => { if (/prueba/.test(c.textContent)) c.dataset.pal = '1'; });

    zona.addEventListener('click', e => {
      const b = e.target.closest('[data-f-cat],[data-f-tipo],[data-f-fed],[data-f-limpiar]');
      if (!b) return;
      if (b.hasAttribute('data-f-limpiar')) {
        Object.assign(f, { cat: '', tipo: '', fed: '', q: '', pend: false, punt: false });
        if (q) q.value = ''; if (pend) pend.checked = false; if (punt) punt.checked = false;
        pulsa('data-f-cat', ''); pulsa('data-f-tipo', ''); pulsa('data-f-fed', '');
      } else if (b.hasAttribute('data-f-cat')) { f.cat = b.dataset.fCat; pulsa('data-f-cat', f.cat); }
      else if (b.hasAttribute('data-f-fed')) { f.fed = b.dataset.fFed; pulsa('data-f-fed', f.fed); }
      else { f.tipo = b.dataset.fTipo; pulsa('data-f-tipo', f.tipo); }
      aplicar();
    });
    let t;
    if (q) q.addEventListener('input', () => { clearTimeout(t); t = setTimeout(() => { f.q = q.value; aplicar(); }, 200); });
    if (pend) pend.addEventListener('change', () => { f.pend = pend.checked; aplicar(); });
    if (punt) punt.addEventListener('change', () => { f.punt = punt.checked; aplicar(); });

    // filtros que vienen en la dirección
    const p = new URLSearchParams(location.search);
    const existe = (attr, v) => v && zona.querySelector(`[${attr}="${CSS.escape(v)}"]`);
    if (existe('data-f-cat', p.get('cat'))) { f.cat = p.get('cat'); pulsa('data-f-cat', f.cat); }
    if (existe('data-f-tipo', p.get('tipo'))) { f.tipo = p.get('tipo'); pulsa('data-f-tipo', f.tipo); }
    if (existe('data-f-fed', p.get('fed'))) { f.fed = p.get('fed'); pulsa('data-f-fed', f.fed); }
    if (q && p.get('q')) { f.q = q.value = p.get('q'); }
    if (pend && p.get('pend') === '1') { f.pend = pend.checked = true; }
    if (punt) f.punt = punt.checked = p.get('punt') === '1';   // el navegador puede recordar la casilla al volver atrás
    const conFiltros = () => f.cat || f.tipo || f.fed || f.q || f.pend || f.punt;
    if (conFiltros()) aplicar(false);
    zona.addEventListener('fep:contenido', () => { leer(); if (conFiltros()) aplicar(false); });
  }

  // ---------- Inscritos de la ficha: la página sale sin esperarlos y se piden aparte (la API puede tardar) ----------
  $$('[data-cargar]').filter(sec => sec.dataset.cargar).forEach(async sec => {
    const fallo = () => {
      sec.removeAttribute('aria-busy');
      const p = sec.querySelector('.cdr-cargando');
      if (p) p.textContent = 'El listado de inscritos no se puede cargar ahora mismo. Prueba a recargar la página en unos minutos.';
    };
    try {
      const r = await fetch(sec.dataset.cargar, { headers: { Accept: 'text/html' } });
      if (!r.ok) return fallo();
      const t = document.createElement('template');
      t.innerHTML = (await r.text()).trim();
      const nueva = t.content.querySelector('section');
      if (!nueva) return fallo();
      sec.replaceWith(nueva);
      // el número de parejas en el acceso de arriba
      const n = $$('[data-item]', nueva).length, acceso = document.querySelector('.cp-subnav a[href="#inscritos"]');
      if (acceso && n) acceso.insertAdjacentHTML('beforeend', ` <span class="n">${n}</span>`);
      // y el acceso «Coach», si hay coach (llegan con los inscritos); si se pidió #coach, se va allí
      const coach = nueva.querySelector('#coach');
      if (coach && acceso && !document.querySelector('.cp-subnav a[href="#coach"]')) {
        acceso.insertAdjacentHTML('afterend', `<a href="#coach">Coach <span class="n">${coach.dataset.coachN}</span></a>`);
      }
      if (coach && location.hash === '#coach') coach.scrollIntoView();
      // lo que se pidió en la dirección y llega con esta sección: «¿Qué deseas hacer?» o la lista de equipos
      if (['#que-hacer', '#equipos-inscritos'].includes(location.hash)) nueva.querySelector(location.hash)?.scrollIntoView();
      nueva.closest('[data-filtrable]')?.dispatchEvent(new Event('fep:contenido'));
    } catch { fallo(); }
  });

  // ---------- Inscritos: desplegable de categoría y buscador de equipo/pareja ----------
  // Con delegación en el documento, porque la sección llega aparte y sustituye a la de «cargando». Oculta con una clase
  // (no con «hidden») para sumarse, sin pisarse, al filtro común de horarios, resultados e inscritos.
  const filtrarInscritos = sec => {
    const sel = sec.querySelector('[data-insc-cat]'), inp = sec.querySelector('[data-insc-q]');
    const cat = sel ? sel.value : '', palabras = norm(inp ? inp.value : '').split(/\s+/).filter(Boolean);
    const filas = $$('[data-item]', sec);
    let n = 0;
    filas.forEach(tr => {
      const on = (!cat || tr.dataset.cat === cat) && palabras.every(w => norm(tr.dataset.q).includes(w));
      tr.classList.toggle('is-insc-fuera', !on);
      if (on && !tr.hidden) n++;
      // equipos: si lo buscado es un integrante, se abre su lista
      const det = tr.querySelector('details');
      if (det && palabras.length) det.open = on && $$('[data-jug]', det).some(f => palabras.every(w => norm(f.textContent).includes(w)));
    });
    $$('[data-insc-g]', sec).forEach(g => {
      const vis = $$('[data-item]', g).filter(tr => !tr.hidden && !tr.classList.contains('is-insc-fuera')).length;
      g.classList.toggle('is-insc-fuera', vis === 0);
      const c = g.querySelector('[data-grupo-n]');
      if (c) c.textContent = vis;
    });
    const filtrando = cat || palabras.length, tipo = sec.dataset.insc === 'equipos' ? ['equipo', 'equipos'] : ['pareja', 'parejas'];
    const st = sec.querySelector('[data-insc-status]'), vacio = sec.querySelector('[data-insc-vacio]');
    if (st) st.textContent = filtrando ? `${n} de ${filas.length} ${tipo[filas.length === 1 ? 0 : 1]}` : '';
    if (vacio) vacio.hidden = n > 0;
  };
  // ---------- Coach: filtro por cláusulas (Todos / Aceptadas / Pendientes) y por nombre ----------
  // Las filas visibles se reparten por mitades entre las dos tablas, para que las columnas queden equilibradas.
  const filtrarCoach = box => {
    const est = box.querySelector('[data-coach-f][aria-pressed="true"]')?.dataset.coachF || '';
    const palabras = norm(box.querySelector('[data-coach-q]')?.value || '').split(/\s+/).filter(Boolean);
    const filas = $$('[data-coach-fila]', box).sort((a, b) => +a.cells[0].textContent - +b.cells[0].textContent);
    const vis = filas.filter(tr => (!est || tr.dataset.est === est) && palabras.every(w => norm(tr.dataset.q).includes(w)));
    const cuerpos = $$('tbody', box), mitad = Math.ceil(vis.length / cuerpos.length);
    filas.forEach(tr => { tr.hidden = !vis.includes(tr); });
    vis.forEach((tr, i) => cuerpos[Math.min(Math.floor(i / mitad), cuerpos.length - 1)].append(tr));
    filas.filter(tr => tr.hidden).forEach(tr => cuerpos[cuerpos.length - 1].append(tr));
    cuerpos.forEach(tb => { tb.closest('.cdr-table-wrap').hidden = !$$('[data-coach-fila]', tb).some(tr => !tr.hidden); });
    const vacio = box.querySelector('[data-coach-vacio]');
    if (vacio) vacio.hidden = vis.length > 0;
  };
  document.addEventListener('click', e => {
    const b = e.target.closest('[data-coach-f]');
    if (!b) return;
    const box = b.closest('[data-coach]');
    $$('[data-coach-f]', box).forEach(x => x.setAttribute('aria-pressed', x === b));
    filtrarCoach(box);
  });
  document.addEventListener('input', e => {
    const i = e.target.closest('[data-coach-q]');
    if (i) filtrarCoach(i.closest('[data-coach]'));
  });

  // Orden por puntos (data-pts) dentro de cada tabla; «Orden de inscripción», por fecha en las parejas (data-f) y, si no, el de la página (data-i). Cada fila es
  // un <tr data-item> (equipos) o, en parejas, un <tbody data-item> con una fila por jugador/a: se mueve entero.
  const ordenarInscritos = sec => {
    const orden = sec.querySelector('[data-insc-orden]')?.value || '';
    $$('.cdr-insc > .cdr-table-wrap > table', sec).forEach(t => {
      const filas = [...t.querySelectorAll(':scope > tbody[data-item], :scope > tbody > tr[data-item]')];
      if (!filas.length) return;
      const tb = filas[0].matches('tbody') ? t : filas[0].parentNode;
      filas.forEach((tr, i) => { if (tr.dataset.i === undefined) tr.dataset.i = i; });
      const pts = tr => parseFloat(tr.dataset.pts) || 0;
      filas.sort((a, b) => orden === 'desc' ? pts(b) - pts(a) || a.dataset.i - b.dataset.i
        : orden === 'asc' ? pts(a) - pts(b) || a.dataset.i - b.dataset.i
        : (a.dataset.f || a.dataset.i) - (b.dataset.f || b.dataset.i));
      filas.forEach((tr, i) => { tb.appendChild(tr); const n = tr.querySelector('.cdr-pos'); if (n) n.textContent = i + 1; });
    });
  };
  // El Excel descarga lo que se está viendo: la categoría y el orden elegidos.
  const enlaceExcel = sec => {
    const a = sec.querySelector('[data-insc-excel]');
    if (!a) return;
    const url = new URL(a.getAttribute('href'), location.href);
    const cat = sec.querySelector('[data-insc-cat]')?.value || '', orden = sec.querySelector('[data-insc-orden]')?.value || '';
    cat ? url.searchParams.set('cat', cat) : url.searchParams.delete('cat');
    orden ? url.searchParams.set('orden', orden) : url.searchParams.delete('orden');
    a.href = url.href;
  };
  document.addEventListener('change', e => {
    const s = e.target.closest('[data-insc-cat], [data-insc-orden]');
    if (!s) return;
    const sec = s.closest('[data-insc]');
    if (s.matches('[data-insc-orden]')) ordenarInscritos(sec); else filtrarInscritos(sec);
    enlaceExcel(sec);
  });
  let tInsc;
  document.addEventListener('input', e => {
    const i = e.target.closest('[data-insc-q]');
    if (!i) return;
    clearTimeout(tInsc); tInsc = setTimeout(() => filtrarInscritos(i.closest('[data-insc]')), 150);
  });

  // ---------- Cuentas atrás hasta el cierre de la inscripción (data-cierre con su zona horaria) ----------
  const cds = $$('[data-cierre]').map(el => ({ el, fin: new Date(el.dataset.cierre) })).filter(c => !isNaN(c.fin));
  if (cds.length) {
    const pad = n => String(n).padStart(2, '0');
    const tick = () => {
      const now = Date.now();
      cds.forEach(({ el, fin }) => {
        let s = Math.floor((fin - now) / 1000);
        if (s <= 0) { el.classList.add('cerrado'); el.innerHTML = `<span>${el.dataset.cerrado || 'Inscripción cerrada'}</span>`; return; }
        el.classList.toggle('urgente', s < 86400);
        const v = { d: Math.floor(s / 86400), h: pad(Math.floor(s % 86400 / 3600)), m: pad(Math.floor(s % 3600 / 60)), s: pad(s % 60) };
        el.querySelectorAll('[data-u]').forEach(b => { b.textContent = v[b.dataset.u]; });
      });
    };
    tick(); setInterval(tick, 1000);
  }

  // ---------- «En juego» en Campeonatos: sale al llegar la hora del primer partido (data-desde con su zona) ----------
  const desde = $$('[data-desde][hidden]').map(el => ({ el, t: new Date(el.dataset.desde) })).filter(d => !isNaN(d.t));
  if (desde.length) {
    const mirar = () => desde.forEach(d => { if (Date.now() >= d.t) d.el.hidden = false; });
    mirar(); setInterval(mirar, 15000);
  }

  // ---------- Vídeo del torneo: la carátula se cambia por el reproductor al pulsarla (sin cookies de YouTube antes) ----------
  $$('[data-yt]').forEach(b => b.addEventListener('click', () => {
    const f = document.createElement('iframe');
    f.src = b.dataset.yt;
    f.title = 'Vídeo del torneo';
    f.allow = 'accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share';
    f.allowFullscreen = true;
    f.className = 'dz-yt-frame';
    b.replaceWith(f);
  }, { once: true }));

  // Retransmisión de un partido de la programación: se carga en el reproductor de la sección.
  $$('[data-yt-play]').forEach(b => b.addEventListener('click', () => {
    const player = document.querySelector('.dz-player');
    if (!player) return;
    const f = document.createElement('iframe');
    f.src = b.dataset.ytPlay;
    f.title = b.dataset.ytTitulo || 'Retransmisión del partido';
    f.allow = 'accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share';
    f.allowFullscreen = true;
    f.className = 'dz-yt-frame';
    const actual = player.querySelector('.dz-yt, .dz-yt-frame, .dz-tv');
    if (actual) actual.replaceWith(f); else player.prepend(f);
    $$('.dz-item.is-viendo').forEach(i => i.classList.toggle('is-viendo', false));
    b.closest('.dz-item')?.classList.add('is-viendo');
    player.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
  }));

  // ---------- Compartir la ficha ----------
  $$('[data-compartir]').forEach(b => b.addEventListener('click', async () => {
    const datos = { title: document.title, url: location.href };
    try {
      if (navigator.share) { await navigator.share(datos); return; }
      await navigator.clipboard.writeText(location.href);
      const txt = b.querySelector('span') || b;
      const t = txt.textContent; txt.textContent = 'Enlace copiado'; setTimeout(() => { txt.textContent = t; }, 2000);
    } catch { /* cancelado */ }
  }));

  // ---------- Cuadros del torneo (diseño de web-fep-002): vista, rondas, búsqueda, recorrido y flechas ----------
  const cdr = document.getElementById('cuadros');
  if (cdr) {
    const bracket = cdr.querySelector('[data-cdr-bracket]'), wrap = cdr.querySelector('[data-cdr-wrap]');
    const rondas = cdr.querySelector('[data-cdr-rondas]'), buscar = cdr.querySelector('[data-cdr-buscar]');
    const estado = cdr.querySelector('[data-cdr-estado]');
    const VISTA = 'fep.cuadro.vista';
    let vista = 'cuadro';
    const sinMovimiento = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

    const flechas = () => {
      if (!bracket || !wrap || wrap.hidden) return;
      const max = bracket.scrollWidth - bracket.clientWidth;
      wrap.querySelector('.cdr-scroll--prev').hidden = max <= 2 || bracket.scrollLeft <= 2;
      wrap.querySelector('.cdr-scroll--next').hidden = max <= 2 || bracket.scrollLeft >= max - 2;
      wrap.classList.toggle('has-more', max > 2 && bracket.scrollLeft < max - 2);
    };
    const activa = () => (vista === 'rondas' && rondas ? rondas : bracket) || cdr.querySelector('[data-cdr-zona]');

    const aplicarBusqueda = (desplazar = false) => {
      const q = norm(buscar ? buscar.value : '').trim();
      const vistos = new Set();
      $$('[data-cdr-zona]', cdr).concat($$('.cdr-seeds__list', cdr)).forEach(z => {
        z.classList.toggle('is-searching', q.length >= 2);
        $$('[data-k]', z).forEach(el => {
          const hit = q.length >= 2 && !!el.dataset.k && el.dataset.k.includes(q);
          el.classList.toggle('is-hit', hit);
          if (hit && z === activa()) vistos.add(el.dataset.k);
        });
      });
      if (estado) estado.textContent = q.length >= 2 ? (vistos.size ? `${vistos.size} ${vistos.size === 1 ? 'coincidencia' : 'coincidencias'}` : 'Sin coincidencias') : '';
      if (desplazar && vistos.size) activa().querySelector('.is-hit')?.scrollIntoView({ block: 'center', inline: 'center', behavior: sinMovimiento() ? 'auto' : 'smooth' });
    };

    const ponerVista = (v, guardar = false) => {
      if (!rondas || !wrap) return;
      vista = v;
      $$('.cdr-seg__btn', cdr).forEach(b => b.setAttribute('aria-pressed', String(b.dataset.vista === v)));
      wrap.hidden = v !== 'cuadro';
      rondas.hidden = v !== 'rondas';
      if (guardar) { try { localStorage.setItem(VISTA, v); } catch { /* sin almacenamiento */ } }
      if (v === 'cuadro') requestAnimationFrame(flechas);
      aplicarBusqueda();
    };

    if (rondas && wrap) {
      let v = null;
      try { v = localStorage.getItem(VISTA); } catch { /* almacenamiento bloqueado */ }
      ponerVista(v === 'cuadro' || v === 'rondas' ? v : (matchMedia('(max-width: 860px)').matches ? 'rondas' : 'cuadro'));
      $$('.cdr-seg__btn', cdr).forEach(b => b.addEventListener('click', () => ponerVista(b.dataset.vista, true)));

      // pestañas de rondas, con flechas del teclado
      const tabs = $$('[role="tab"]', rondas);
      const elegir = (t, foco = false) => {
        tabs.forEach(x => {
          const on = x === t;
          x.setAttribute('aria-selected', String(on)); x.tabIndex = on ? 0 : -1;
          document.getElementById(x.getAttribute('aria-controls')).hidden = !on;
        });
        if (foco) t.focus();
        aplicarBusqueda();
      };
      tabs.forEach((t, i) => {
        t.addEventListener('click', () => elegir(t));
        t.addEventListener('keydown', e => {
          const j = { ArrowRight: i + 1, ArrowLeft: i - 1, Home: 0, End: tabs.length - 1 }[e.key];
          if (j === undefined) return;
          e.preventDefault(); elegir(tabs[(j + tabs.length) % tabs.length], true);
        });
      });
    }

    if (bracket && wrap) {
      // flechas para desplazar el cuadro, y sombra a la derecha mientras quede cuadro por ver
      $$('.cdr-scroll', wrap).forEach(b => b.addEventListener('click', () => bracket.scrollBy({ left: Number(b.dataset.dir) * bracket.clientWidth * 0.8 })));
      bracket.addEventListener('scroll', flechas, { passive: true });
      // también al cambiar el tamaño del cuadro (ventana, cambio de vista…); el observador avisa una vez al empezar
      new ResizeObserver(flechas).observe(bracket);

      // recorrido de una pareja al pasar el ratón (o el foco) por ella
      const ruta = k => {
        $$('.is-trace-in,.is-trace-out', bracket).forEach(s => s.classList.remove('is-trace-in', 'is-trace-out'));
        $$('.is-path', bracket).forEach(f => f.classList.remove('is-path'));
        bracket.classList.toggle('is-tracing', !!k);
        if (!k) return;
        $$(`[data-k="${CSS.escape(k)}"]`, bracket).forEach(f => {
          f.classList.add('is-path');
          const slot = f.closest('.cdr-slot');
          if (!slot) return;
          slot.classList.add('is-trace-in');
          if (f.classList.contains('is-winner')) slot.classList.add('is-trace-out');
        });
      };
      bracket.addEventListener('pointerover', e => ruta(e.target.closest('[data-k]')?.dataset.k || null));
      bracket.addEventListener('pointerleave', () => ruta(null));
      bracket.addEventListener('focusout', () => ruta(null));
    }

    if (buscar) {
      let t;
      buscar.addEventListener('input', () => { clearTimeout(t); t = setTimeout(() => aplicarBusqueda(true), 150); });
    }

    // horarios y resultados plegables: «Desplegar todo» / «Plegar todo» (sin JS el botón no sale)
    $$('[data-plegar-todo]').forEach(b => {
      const caja = b.closest('.cdr-plega-h').nextElementSibling;
      const dets = () => $$('details.cdr-plega', caja).filter(d => !d.hidden);
      const texto = () => { b.textContent = dets().every(d => d.open) ? 'Plegar todo' : 'Desplegar todo'; };
      b.hidden = false;
      texto();
      b.addEventListener('click', () => { const abrir = !dets().every(d => d.open); dets().forEach(d => { d.open = abrir; }); texto(); });
      caja.addEventListener('toggle', texto, true);
    });

    // imprimir solo el cuadro
    cdr.querySelector('[data-cdr-imprimir]')?.addEventListener('click', () => {
      document.body.classList.add('cdr-imprimir');
      addEventListener('afterprint', () => document.body.classList.remove('cdr-imprimir'), { once: true });
      print();
    });
  }
})();
