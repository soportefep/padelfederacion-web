// FEP · Estilo Premier — interacciones de la portada (y menú/cabecera de las páginas interiores)
(() => {
  const $ = id => document.getElementById(id);
  const $$ = sel => [...document.querySelectorAll(sel)];
  const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---------- Hero (carrusel de destacados) ----------
  // Textos de cada destacado (Index.cshtml → window.FEP_HERO, de Portada/DestacadosPortada.cs): el primero fijo y
  // detrás las últimas noticias. t = líneas del titular: 3 = titular de portada (fina · grande · dorada); 1 = noticia.
  const HERO = window.FEP_HERO || [];
  const slides = $$('.hero .slide');
  // Los destacados en foto (Index.cshtml, .over-h): hacen de pestañas del destacado
  const tabs = $$('.over-h [role="tab"]');
  const hero = document.querySelector('.hero');
  const hC = $('hC'), hK = $('hK'), hT = $('hT'), hP = $('hP'), hL = $('hL');
  let cur = 0;

  function showSlide(i, foco) {
    cur = i;
    slides.forEach((s, k) => s.classList.toggle('on', k === i));
    tabs.forEach((t, k) => {
      t.classList.toggle('on', k === i);
      t.setAttribute('aria-selected', k === i);
      t.tabIndex = k === i ? 0 : -1;
    });
    const tab = tabs[i];
    if (tab) {
      hC.setAttribute('aria-labelledby', tab.id);
      if (foco) tab.focus();
      // en la fila deslizable (tablet y móvil), la activa a la vista sin mover la página
      const fila = tab.parentElement;
      if (fila.scrollWidth > fila.clientWidth) fila.scrollTo({ left: tab.offsetLeft - tabs[0].offsetLeft, behavior: reduceMotion ? 'auto' : 'smooth' });
    }
    const d = HERO[i];
    if (!d) return;
    hK.textContent = d.k;
    const titular = d.t.length === 1;
    hT.classList.toggle('is-titular', titular);
    // con un espacio entre líneas: se ven en bloque, pero el lector de pantalla las uniría («dobleteCampeones»)
    hT.replaceChildren(...d.t.flatMap((txt, n) => {
      const s = document.createElement('span');
      s.className = 'l' + (titular ? 0 : n + 1);
      s.textContent = txt;
      return n ? [' ', s] : [s];
    }));
    hP.textContent = d.p;
    hL.href = d.h;
    hL.textContent = d.b;
  }
  // el carrusel solo existe en la portada (main.js también se usa en especiales.html)
  if (slides.length && hK) {
    tabs.forEach((t, i) => t.addEventListener('click', () => showSlide(i)));
    // pestañas: flechas, Inicio y Fin cambian de destacado (patrón WAI-ARIA)
    tabs[0]?.parentElement.addEventListener('keydown', e => {
      const n = tabs.length;
      const ir = { ArrowRight: cur + 1, ArrowDown: cur + 1, ArrowLeft: cur - 1, ArrowUp: cur - 1, Home: 0, End: n - 1 }[e.key];
      if (ir === undefined) return;
      e.preventDefault();
      showSlide((ir + n) % n, true);
    });
    // Avance automático: lo marca la barra de la activa (animación CSS de 7 s); al terminar, la siguiente.
    // Con «reducir movimiento» no hay animación y no avanza solo. Se para con el ratón encima o el foco dentro (WCAG 2.2.2).
    hero.addEventListener('animationend', e => { if (e.animationName === 'oc-bar') showSlide((cur + 1) % slides.length); });
    const pausa = () => hero.classList.toggle('is-paused', hero.matches(':hover') || hero.contains(document.activeElement));
    ['mouseenter', 'mouseleave', 'focusin', 'focusout'].forEach(ev => hero.addEventListener(ev, () => setTimeout(pausa)));
    showSlide(0);
  }

  const pad = n => String(n).padStart(2, '0');
  // Vuelve a empezar las animaciones CSS de un elemento (Web Animations API; sin el truco de forzar el layout con offsetWidth)
  const reiniciar = el => el.getAnimations().forEach(a => { a.currentTime = 0; a.play(); });

  // ---------- Fechas en español (Intl): «12 dic», «12–14 dic», «28 nov – 2 dic», «4 dic 2026», «4 dic, 9:30» ----------
  const fDia = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short' });
  const fDiaAnio = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', year: 'numeric' });
  const fDiaHora = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', hour: 'numeric', minute: '2-digit' });
  const fMes = new Intl.DateTimeFormat('es-ES', { month: 'long' });
  const dia = s => new Date(s + 'T00:00:00');
  // fecha de una noticia («2026-12-04») → «4 dic 2026»
  const fechaNoticia = s => fDiaAnio.format(dia(s));

  // ---------- Menú superior fijo: se compacta al hacer scroll ----------
  const navBar = document.querySelector('.nav');
  const inscBar = $('insc');
  const root = document.documentElement;
  // «Al bajar más de N px»: un centinela invisible de N px arriba del todo; cuando sale de la pantalla, se ha bajado.
  // IntersectionObserver avisa solo al cruzar el límite (sin escuchar cada evento de scroll ni medir el layout).
  const alBajar = (px, fn) => {
    const s = document.createElement('div');
    s.setAttribute('aria-hidden', 'true');
    s.style.cssText = `position:absolute;top:0;left:0;width:1px;height:${px}px;pointer-events:none;visibility:hidden`;
    document.body.prepend(s);
    new IntersectionObserver(([e]) => fn(!e.isIntersecting)).observe(s);
  };
  // pasada la franja superior (38 px), el menú queda pegado arriba y se compacta;
  // la barra de inscripción abierta queda fija justo debajo del menú y se compacta a la vez que él
  alBajar(40, stuck => {
    navBar.classList.toggle('is-stuck', stuck);
    if (inscBar) inscBar.classList.toggle('is-stuck', stuck);
  });
  // alturas reales del menú y de la barra (cambian al compactarse): para colocar la barra y los saltos a secciones
  new ResizeObserver(() => {
    root.style.setProperty('--nav-h', navBar.offsetHeight + 'px');
    if (inscBar) root.style.setProperty('--insc-h', inscBar.offsetHeight + 'px');
  }).observe(navBar);
  if (inscBar) new ResizeObserver(() => root.style.setProperty('--insc-h', inscBar.offsetHeight + 'px')).observe(inscBar);

  // ---------- Próximas citas (calendario de la BD): utilidades compartidas ----------
  const CAT = { abs: ['Absoluto', 'c-abs'], men: ['Menores', 'c-men'], vet: ['Veteranos', 'c-vet'], sil: ['En silla', 'c-sil'] };
  const rango = (a, b) => fDia.formatRange(dia(a), dia(b));
  const hoy0 = new Date(); hoy0.setHours(0, 0, 0, 0);
  // FEP_CALENDARIO_API: lo pone el servidor con las pruebas visibles de la BD (FEP.Api); sin él, la API no ha respondido.
  const proximas = (window.FEP_CALENDARIO_API || []).filter(c => dia(c.fin) >= hoy0).sort((a, b) => dia(a.inicio) - dia(b.inicio));
  const abierta = c => !!c.cierre && new Date(c.cierre) > Date.now() && (!c.inscInicio || new Date(c.inscInicio) <= Date.now());
  const escH = s => String(s).replace(/[&<>"]/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]));

  // ---------- Próximos torneos: calendario visual por meses (requisito 8) ----------
  const calMonths = $('calMonths');
  if (calMonths) {
    // Foto fija por categoría (galerías de la FEP): absoluto, Copa de España (El Prat); menores, Máster Final de Menores
    // 2026; veteranos, Cto. España por Equipos Veteranos +50 (2026); silla, concentración de la Selección en silla (2025).
    const IMG = { abs: 'assets/img/calendario/absoluto.jpg', men: 'assets/img/calendario/menores.jpg', vet: 'assets/img/calendario/veteranos.jpg', sil: 'assets/img/calendario/silla.jpg' };
    const nombreMes = (anio, mes) => { const m = fMes.format(new Date(anio, mes, 1)); return m[0].toUpperCase() + m.slice(1); };
    const meses = new Map();
    // Cada prueba va al mes en que empieza; las que ya han empezado y no han terminado (p. ej. «1 ene – 31 dic», en
    // licitación), al mes actual: así el calendario nunca abre con un mes pasado.
    proximas.forEach(c => { const d = dia(c.inicio) < hoy0 ? hoy0 : dia(c.inicio), k = d.getFullYear() * 12 + d.getMonth(); if (!meses.has(k)) meses.set(k, []); meses.get(k).push(c); });
    calMonths.innerHTML = [...meses.entries()].map(([k, cs]) => {
      const anio = Math.floor(k / 12);
      return `
      <div class="cal-month"><h3>${nombreMes(anio, k % 12)} <small>${anio} · ${cs.length} ${cs.length === 1 ? 'prueba' : 'pruebas'}</small></h3>
        ${cs.map(c => `<a class="cal-card ${CAT[c.cat][1]}" data-c="${c.cat}" data-ini="${c.inicio}" data-fin="${c.fin}" href="${escH(c.enlace)}"><img src="${IMG[c.cat]}" alt="" loading="lazy">
          <span class="top"><span class="tag">${CAT[c.cat][0]}</span>${abierta(c) ? '<span class="open">Inscripción abierta</span>' : ''}</span>
          <span class="dd">${rango(c.inicio, c.fin)}</span><b>${escH(c.titulo)}</b><small>${escH(c.sede)}</small></a>`).join('')}
        <p class="cal-none" hidden>Sin pruebas de esta categoría este mes.</p></div>`;
    }).join('')
      || `<p class="cal-none">${window.FEP_CALENDARIO_API ? 'No hay torneos programados. Consulta el calendario completo.' : 'El calendario no está disponible ahora mismo: vuelve a intentarlo en unos minutos.'}</p>`;
    // Sin cuenta atrás: las cuentas atrás están en Agenda FEP · Eventos.

    // Contador de torneos por categoría (requisito 11): nº de pruebas en cada filtro
    $$('#calChips button').forEach(b => {
      const n = b.dataset.c === 'all' ? proximas.length : proximas.filter(c => c.cat === b.dataset.c).length;
      b.insertAdjacentHTML('beforeend', `<span class="n">${n}</span>`);
    });
    $$('#calChips button').forEach(b => b.addEventListener('click', () => {
      $$('#calChips button').forEach(x => x.setAttribute('aria-pressed', x === b));
      calMonths.querySelectorAll('.cal-month').forEach(m => {
        let n = 0;
        m.querySelectorAll('.cal-card').forEach(t => { const on = b.dataset.c === 'all' || t.dataset.c === b.dataset.c; t.hidden = !on; if (on) n++; });
        m.querySelector('.cal-none').hidden = n > 0;
      });
    }));
  }

  // ---------- Inscripciones abiertas: cuenta atrás hasta el cierre de cada campeonato ----------
  const inscItems = $$('#inscList .insc-item').map(el => ({ el, close: new Date(el.dataset.close) }));
  const inscNav = $('inscNav'), inscPos = $('inscPos'), inscEmpty = $('inscEmpty');
  let inscAt = 0, inscRot = 0;
  const inscOpen = () => inscItems.filter(it => it.close > Date.now());
  function inscShow(i) {
    const open = inscOpen();
    inscItems.forEach(it => it.el.hidden = true);
    inscEmpty.hidden = open.length > 0;
    inscNav.hidden = open.length < 2;
    $('insc').classList.toggle('is-empty', !open.length);
    // Sin ninguna inscripción abierta, la barra fija desaparece (vuelve a salir cuando hay alguna, al cargar la página).
    $('insc').hidden = !open.length;
    $('inscLbl').innerHTML = open.length ? 'Inscripción<br> abierta' : 'Inscripciones';
    if (!open.length) return;
    inscAt = (i + open.length) % open.length;
    open[inscAt].el.hidden = false;
    inscPos.textContent = `${inscAt + 1}/${open.length}`;
  }
  function inscTick() {
    const now = Date.now();
    let closedNow = false;
    inscItems.forEach(({ el, close }) => {
      let s = Math.floor((close - now) / 1000);
      if (s <= 0) { if (!el.dataset.closed) { el.dataset.closed = '1'; closedNow = true; } return; }
      el.classList.toggle('urgent', s < 86400);
      const v = { d: Math.floor(s / 86400), h: pad(Math.floor(s % 86400 / 3600)), m: pad(Math.floor(s % 3600 / 60)), s: pad(s % 60) };
      el.querySelectorAll('[data-u]').forEach(b => { b.textContent = v[b.dataset.u]; });
    });
    if (closedNow) inscShow(inscAt);
  }
  if (!inscItems.length && $('insc')) $('insc').hidden = true;
  if (inscItems.length) {
    inscTick(); inscShow(0);
    setInterval(inscTick, 1000);
    // si hay más de un campeonato abierto, cambia de torneo cada 5 s (las flechas reinician la cuenta)
    const inscAuto = () => {
      clearInterval(inscRot);
      if (!reduceMotion) inscRot = setInterval(() => { if (inscOpen().length > 1) inscShow(inscAt + 1); }, 5000);
    };
    $$('[data-insc]').forEach(b => b.addEventListener('click', () => { inscShow(inscAt + Number(b.dataset.insc)); inscAuto(); }));
    inscAuto();
  }

  // ---------- Carruseles horizontales ----------
  $$('[data-scroll]').forEach(b => b.addEventListener('click', () => {
    const el = $(b.dataset.scroll);
    el.scrollBy({ left: b.dataset.dir * el.clientWidth * 0.8, behavior: 'smooth' });
  }));
  // ---------- El camino al título (línea de tiempo) ----------
  const ctSteps = $('ctSteps');
  if (ctSteps) {
    const steps = [...ctSteps.querySelectorAll('.ct-step')];
    const ctImgs = [...document.querySelectorAll('.ct-feat img')];
    const ctNum = $('ctNum'), ctStage = $('ctStage'), ctTitle = $('ctTitle'), ctLink = $('ctLink'), ctProg = $('ctProg');
    let at = 0, ctTimer, ctVisible = false;
    // la línea dorada va del centro del primer punto al de la fase activa
    function linea() {
      const box = ctSteps.getBoundingClientRect(), mid = el => { const r = el.getBoundingClientRect(); return r.top + r.height / 2 - box.top; };
      const first = mid(steps[0]), last = mid(steps[steps.length - 1]);
      ctSteps.style.setProperty('--ct-top', first + 'px');
      ctSteps.style.setProperty('--ct-bot', (box.height - last) + 'px');
      ctSteps.style.setProperty('--ct-line', (mid(steps[at]) - first) + 'px');
    }
    function goStep(i, user) {
      at = (i + steps.length) % steps.length;
      const s = steps[at];
      ctImgs.forEach((im, k) => im.classList.toggle('on', k === at));
      steps.forEach((li, k) => { li.classList.toggle('on', k === at); li.classList.toggle('done', k < at); });
      steps.forEach((li, k) => li.querySelector('button').setAttribute('aria-current', k === at ? 'step' : 'false'));
      ctNum.textContent = String(at + 1).padStart(2, '0');
      ctStage.textContent = (s.classList.contains('final') ? '🏆 ' : '') + s.querySelector('small').textContent;
      ctTitle.textContent = s.querySelector('b').textContent;
      ctLink.href = 'noticia?id=' + s.dataset.id;
      linea();
      clearTimeout(ctTimer);
      // avanza solo mientras la sección está a la vista y el usuario no ha elegido una fase
      const corre = !reduceMotion && ctVisible && !user;
      ctProg.classList.toggle('run', corre);
      if (corre) {
        reiniciar(ctProg);
        ctTimer = setTimeout(() => goStep(at + 1), 6000);
      }
    }
    steps.forEach((li, i) => li.querySelector('button').addEventListener('click', () => goStep(i, true)));
    new IntersectionObserver(([e]) => { ctVisible = e.isIntersecting; goStep(at); }, { threshold: .35 }).observe(ctSteps.parentElement);
    // si cambia el tamaño de la lista (ventana, fuentes que terminan de cargar…), solo se recoloca la línea
    new ResizeObserver(linea).observe(ctSteps);
    goStep(0);
  }

  // ---------- Reels de Instagram (@padelfederacion) ----------
  // Pega aquí los enlaces de los reels a mostrar, del más reciente al más antiguo, p. ej.:
  //   'https://www.instagram.com/reel/ABC123xyz/'
  // Si la lista está vacía se mantienen las tarjetas que llevan al perfil.
  const REELS = [];
  const reelsBox = $('reels');
  const reelCode = url => (String(url).match(/instagram\.com\/(?:[\w.]+\/)?(?:reel|reels|p)\/([\w-]+)/) || [])[1];
  const codes = REELS.map(reelCode).filter(Boolean);
  if (reelsBox && codes.length) {
    reelsBox.replaceChildren(...codes.map(code => {
      const card = document.createElement('div');
      card.className = 'reel emb';
      const f = document.createElement('iframe');
      f.src = `https://www.instagram.com/reel/${code}/embed/`;
      f.title = 'Reel de @padelfederacion en Instagram';
      f.loading = 'lazy';
      f.allow = 'autoplay; encrypted-media; picture-in-picture';
      f.setAttribute('allowfullscreen', '');
      card.append(f);
      return card;
    }));
  }

  // Efectos de la fila de reels: entrada escalonada, reel "en reproducción" que rota con barra de progreso,
  // e inclinación 3D con brillo que sigue al ratón
  const rd = $('rd');
  const rdCards = reelsBox ? [...reelsBox.querySelectorAll('.rd-card')] : [];
  if (rd && rdCards.length) {
    let rdAt = 0, rdTimer = 0, rdHover = false;
    const rdPlay = i => {
      rdAt = (i + rdCards.length) % rdCards.length;
      rdCards.forEach((c, k) => {
        c.classList.toggle('on', k === rdAt);
        reiniciar(c.querySelector('.rd-bar i'));
      });
      clearTimeout(rdTimer);
      if (!reduceMotion) rdTimer = setTimeout(() => rdPlay(rdHover ? rdAt : rdAt + 1), 4000);
    };
    const rdStart = () => { if (!rd.classList.contains('in')) { rd.classList.add('in'); rdPlay(0); } };
    if (reduceMotion) rdStart();
    else {
      new IntersectionObserver(([e]) => { if (e.isIntersecting) rdStart(); }, { threshold: .3 }).observe(rd);
      const r = rd.getBoundingClientRect();
      if (r.top < innerHeight * .7 && r.bottom > 0) rdStart();
    }
    $$('[data-rd]').forEach(b => b.addEventListener('click', () => {
      rdPlay(rdAt + Number(b.dataset.rd));
      rdCards[rdAt].scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'nearest', inline: 'nearest' });
    }));
    if (matchMedia('(pointer:fine)').matches && !reduceMotion) rdCards.forEach((c, k) => {
      c.addEventListener('pointerenter', () => { rdHover = true; rdPlay(k); });
      c.addEventListener('pointermove', e => {
        const b = c.getBoundingClientRect(), x = (e.clientX - b.left) / b.width, y = (e.clientY - b.top) / b.height;
        c.style.setProperty('--ry', ((x - .5) * 16) + 'deg');
        c.style.setProperty('--rx', ((.5 - y) * 12) + 'deg');
        c.style.setProperty('--mx', (x * 100) + '%');
        c.style.setProperty('--my', (y * 100) + '%');
      });
      c.addEventListener('pointerleave', () => { rdHover = false; c.style.setProperty('--rx', '0deg'); c.style.setProperty('--ry', '0deg'); });
    });
  } else if (rd) rd.classList.add('in');

  // ---------- Carné federado digital (maqueta de la app FEP) ----------
  const carne = $('carne'), qr = $('qr');
  if (carne && qr) {
    // QR de ejemplo (decorativo): marcas de posición + módulos pseudoaleatorios fijos
    const N = 29, ns = 'http://www.w3.org/2000/svg';
    let seed = 900001;
    const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const finder = (x, y) => x < 8 && y < 8 || x > N - 9 && y < 8 || x < 8 && y > N - 9;
    let d = '';
    for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) if (!finder(x, y) && rnd() > .52) d += `M${x} ${y}h1v1h-1z`;
    [[0, 0], [N - 7, 0], [0, N - 7]].forEach(([x, y]) => { d += `M${x} ${y}h7v7h-7zM${x + 1} ${y + 1}v5h5v-5zM${x + 2} ${y + 2}h3v3h-3z`; });
    const path = document.createElementNS(ns, 'path');
    path.setAttribute('d', d); path.setAttribute('fill', '#111b2b'); path.setAttribute('fill-rule', 'evenodd');
    qr.append(path);
    // se gira al tocarlo y, mientras está a la vista, cada 4 s
    let carneTimer;
    const flip = () => carne.classList.toggle('flip');
    carne.addEventListener('click', () => { flip(); clearInterval(carneTimer); });
    if (!reduceMotion) new IntersectionObserver(([e]) => {
      clearInterval(carneTimer);
      if (e.isIntersecting) carneTimer = setInterval(flip, 4000);
    }, { threshold: .4 }).observe(carne);
  }

  // ---------- Pestañas por categoría (Rankings: Absoluto · Menores · Veteranos · En silla) ----------
  $$('.seg[role="tablist"]').forEach(list => {
    const tabs = [...list.querySelectorAll('[role="tab"]')];
    function select(tab, focus) {
      tabs.forEach(x => {
        const on = x === tab;
        x.setAttribute('aria-selected', on);
        x.tabIndex = on ? 0 : -1;
        $(x.getAttribute('aria-controls')).hidden = !on;
      });
      if (focus) tab.focus();
    }
    tabs.forEach((b, i) => {
      b.addEventListener('click', () => select(b));
      b.addEventListener('keydown', e => {
        const step = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
        if (!step) return;
        e.preventDefault();
        select(tabs[(i + step + tabs.length) % tabs.length], true);
      });
    });
  });

  // ---------- Agenda FEP · Eventos (carteles): estado, inscripción y cuenta atrás; filtro por categoría y entrada ----------
  // Con el sorteo hecho (data-drawn: hay cuadros visibles), «Sorteo realizado», sin cuenta atrás. Con los horarios visibles
  // (data-first: hora del primer partido), además «Horarios disponibles» y cuenta atrás hasta ese partido (días ·
  // horas · min · seg); al llegar a 0, «En juego». Sin horarios no hay cuenta atrás (pasa a «En juego» al empezar el
  // torneo, data-start). Terminado, «Finalizado». Con data-insc-fin (y data-insc-ini, opcional) muestra el plazo: «Inscripción abierta · del … al …».
  // Orden: primero los que están por jugarse o en juego (el más cercano antes) y después los terminados (el más reciente antes).
  const evs = document.querySelector('.evs');
  if (evs) {
    const evList = $('evList');
    // «4 dic» o, si lleva hora, «4 dic, 9:30»
    const fechaH = d => (d.getHours() || d.getMinutes() ? fDiaHora : fDia).format(d);
    const now0 = Date.now();
    const cards = $$('.evc').sort((a, b) => {
      const ea = new Date(a.dataset.end) < now0, eb = new Date(b.dataset.end) < now0;
      if (ea !== eb) return ea ? 1 : -1;
      return ea ? new Date(b.dataset.start) - new Date(a.dataset.start) : new Date(a.dataset.start) - new Date(b.dataset.start);
    });
    cards.forEach(c => evList.append(c));
    const evCd = cards.map(c => {
      let insc = null;
      if (c.dataset.inscFin) {
        insc = document.createElement('span');
        insc.className = 'evc-insc';
        c.querySelector('.evc-body').after(insc);
      }
      const cd = document.createElement('span');
      cd.className = 'evc-cd';
      cd.setAttribute('role', 'timer');
      cd.innerHTML = '<span>Primer partido en</span><i><b data-u="d">0</b><small>Días</small></i><i><b data-u="h">00</b><small>Horas</small></i>'
        + '<i><b data-u="m">00</b><small>Min</small></i><i><b data-u="s">00</b><small>Seg</small></i>';
      (insc || c.querySelector('.evc-body')).after(cd);
      // segunda etiqueta, debajo del estado: «Horarios disponibles»
      const hor = document.createElement('span');
      hor.className = 'evc-hor';
      hor.textContent = 'Horarios disponibles';
      hor.hidden = true;
      c.querySelector('.evc-st').after(hor);
      return {
        c, cd, insc, hor, u: [...cd.querySelectorAll('[data-u]')], start: new Date(c.dataset.start), end: new Date(c.dataset.end),
        first: c.dataset.first ? new Date(c.dataset.first) : null, drawn: 'drawn' in c.dataset,
        ia: c.dataset.inscIni ? new Date(c.dataset.inscIni) : null, iz: c.dataset.inscFin ? new Date(c.dataset.inscFin) : null,
      };
    });
    const evStatus = () => {
      const now = Date.now();
      evCd.forEach(({ c, cd, insc, hor, u, start, end, first, drawn, ia, iz }) => {
        if (isNaN(start)) { cd.hidden = true; return; }
        const st = c.querySelector('.evc-st'), go = c.querySelector('.evc-go');
        // inscripción: abierta (con su plazo) · abre el … · cerrada
        let abierta = false;
        if (insc) {
          const plazo = ia ? `Del ${fechaH(ia)} al ${fechaH(iz)}` : `Hasta el ${fechaH(iz)}`;
          let estado, cls;
          if (ia && now < ia) { estado = `Abre el ${fechaH(ia)}`; cls = 'soon'; }
          else if (now < iz) { estado = 'Inscripción abierta'; cls = 'open'; abierta = true; }
          else { estado = 'Inscripción cerrada'; cls = 'closed'; }
          const html = `<b>${estado}</b><small>${cls === 'soon' ? `Hasta el ${fechaH(iz)}` : plazo}</small>`;
          if (insc.innerHTML !== html) insc.innerHTML = html;
          insc.className = 'evc-insc ' + cls;
          insc.hidden = now >= end;
        }
        let txt, cls = '', cta;
        if (now >= end) { txt = 'Finalizado'; cls = 'past'; cta = 'Cuadros y resultados'; }
        else if (first ? now >= first : now >= start) { txt = 'En juego'; cls = 'live'; cta = 'Sigue los resultados'; }
        else if (first) { txt = 'Sorteo realizado'; cls = 'drawn'; cta = 'Cuadros y horarios'; }
        else if (drawn) { txt = 'Sorteo realizado'; cls = 'drawn'; cta = 'Ver los cuadros'; }
        else if (abierta) { txt = 'Inscripción abierta'; cls = 'open'; cta = 'Inscribirme'; }
        else { txt = 'Próximamente'; cta = 'Inscripción e info'; }
        if (st.textContent !== txt) { st.textContent = txt; st.className = 'evc-st ' + cls; go.textContent = cta; }
        // cuenta atrás solo con los horarios visibles, hasta el primer partido
        cd.hidden = hor.hidden = !(cls === 'drawn' && first);
        c.classList.toggle('is-past', cls === 'past');
        if (cd.hidden) return;
        const s = Math.max(0, Math.floor((first - now) / 1000));
        const v = { d: Math.floor(s / 86400), h: pad(Math.floor(s % 86400 / 3600)), m: pad(Math.floor(s % 3600 / 60)), s: pad(s % 60) };
        u.forEach(b => { if (b.textContent != v[b.dataset.u]) b.textContent = v[b.dataset.u]; });
      });
    };
    evStatus(); setInterval(evStatus, 1000);

    const empty = $('evEmpty');
    $$('[data-ev]').forEach(b => b.addEventListener('click', () => {
      const cat = b.dataset.ev;
      $$('.evs-chips [data-ev]').forEach(x => x.setAttribute('aria-pressed', x.dataset.ev === cat));
      let shown = 0;
      cards.forEach(c => { const on = cat === 'all' || c.dataset.cat === cat; c.hidden = !on; if (on) shown++; });
      empty.hidden = shown > 0;
      $('evList').scrollTo({ left: 0 });
    }));

    // entrada escalonada al aparecer
    cards.forEach((c, i) => c.style.transitionDelay = (Math.min(i, 4) * 90) + 'ms');
    const evIn = () => evs.classList.add('in');
    if (reduceMotion) evIn();
    else new IntersectionObserver(([e], o) => { if (e.isIntersecting) { evIn(); o.disconnect(); } }, { threshold: .2 }).observe(evs);
  }

  // ---------- Formularios de demo (sin backend todavía) ----------
  $$('form:not([action])').forEach(f => f.addEventListener('submit', e => e.preventDefault()));

  // ---------- Megamenú ----------
  const menu = $('menu');
  const tops = $$('.mtop[aria-controls]');
  const panelOf = b => $(b.getAttribute('aria-controls'));
  const isOpen = b => b.getAttribute('aria-expanded') === 'true';
  let hoverT;
  const closeMega = except => tops.forEach(b => {
    if (b !== except) { b.setAttribute('aria-expanded', 'false'); panelOf(b).classList.remove('open'); }
  });
  const openMega = b => { closeMega(b); b.setAttribute('aria-expanded', 'true'); panelOf(b).classList.add('open'); };

  tops.forEach(b => {
    b.addEventListener('click', () => isOpen(b) ? closeMega() : openMega(b));
    const li = b.parentElement;
    li.addEventListener('pointerenter', e => {
      if (e.pointerType !== 'mouse') return;
      clearTimeout(hoverT);
      hoverT = setTimeout(() => openMega(b), tops.some(isOpen) ? 0 : 120);
    });
    li.addEventListener('pointerleave', e => {
      if (e.pointerType !== 'mouse') return;
      clearTimeout(hoverT);
      hoverT = setTimeout(() => closeMega(), 200);
    });
  });
  document.addEventListener('click', e => { if (!e.target.closest('#menu')) closeMega(); });
  menu.addEventListener('focusout', e => { if (!e.relatedTarget || !e.relatedTarget.closest('#menu')) closeMega(); });

  // ---------- Menú móvil (generado desde el megamenú) ----------
  const drawer = $('drawer'), burger = $('burger'), drawerMenu = $('drawer-menu');
  tops.forEach(b => {
    const det = document.createElement('details');
    const sum = document.createElement('summary');
    sum.textContent = b.textContent.trim();
    const box = document.createElement('div');
    const cols = panelOf(b).querySelectorAll('.mcol');
    cols.forEach(col => {
      // con un solo grupo, el título repetiría el de la sección
      if (cols.length > 1) {
        const h = document.createElement('h6');
        h.textContent = col.querySelector('h5').textContent;
        box.append(h);
      }
      col.querySelectorAll('a').forEach(a => {
        const link = document.createElement('a');
        link.href = a.getAttribute('href');
        link.textContent = a.childNodes[0].textContent.trim();
        box.append(link);
      });
    });
    det.append(sum, box);
    drawerMenu.append(det);
  });

  // <dialog> modal: showModal() deja el foco dentro y el resto inerte; al cerrar, el foco vuelve solo a la hamburguesa.
  // La hoja entra desde la derecha y el velo aparece (Web Animations API); al cerrar, la misma animación al revés.
  const sheet = drawer.querySelector('.sheet'), scrim = drawer.querySelector('.scrim');
  const animarDrawer = abrir => reduceMotion ? [] : [
    sheet.animate([{ transform: 'translateX(100%)' }, { transform: 'none' }], { duration: 300, easing: 'cubic-bezier(.2,.8,.2,1)', direction: abrir ? 'normal' : 'reverse' }),
    scrim.animate([{ opacity: 0 }, { opacity: 1 }], { duration: 250, direction: abrir ? 'normal' : 'reverse' }),
  ];
  let cerrando = false;
  function setDrawer(open) {
    if (open ? drawer.open && !cerrando : !drawer.open || cerrando) return;
    burger.setAttribute('aria-expanded', open);
    if (open) { cerrando = false; drawer.getAnimations({ subtree: true }).forEach(a => a.cancel()); drawer.showModal(); animarDrawer(true); return; }
    cerrando = true;
    Promise.all(animarDrawer(false).map(a => a.finished)).then(() => { if (cerrando) { cerrando = false; drawer.close(); } }, () => {});
  }
  burger.addEventListener('click', () => setDrawer(true));
  drawer.querySelectorAll('[data-close], .sheet a').forEach(el => el.addEventListener('click', () => setDrawer(false)));
  // Escape: se cierra con la animación en lugar de desaparecer de golpe
  drawer.addEventListener('cancel', e => { e.preventDefault(); setDrawer(false); });
  drawer.addEventListener('close', () => burger.setAttribute('aria-expanded', 'false'));

  // ---------- Portales aún no publicados (Mi Portal y Mi Club): aviso "Próximamente" en lugar de navegar ----------
  // Cuando exista el portal, basta con poner su URL en el href y quitar data-soon / aria-disabled.
  const toast = document.createElement('div');
  toast.className = 'toast'; toast.setAttribute('role', 'status');
  document.body.append(toast);
  let toastT;
  $$('[data-soon]').forEach(a => a.addEventListener('click', e => {
    e.preventDefault();
    toast.textContent = `${a.dataset.soon} estará disponible próximamente.`;
    toast.classList.add('show');
    clearTimeout(toastT);
    toastT = setTimeout(() => toast.classList.remove('show'), 2800);
  }));

  // ---------- Buscador global de la portada (requisito 5) ----------
  const FEP = 'https://www.padelfederacion.es/';
  const norm = s => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
  // Índice: todos los enlaces del menú (con su sección) + secciones de la portada + atajos con palabras clave
  const INDEX = [];
  $$('.mega').forEach(m => {
    const sec = document.querySelector(`[aria-controls="${m.id}"]`).textContent.trim();
    m.querySelectorAll('.mcol').forEach(col => col.querySelectorAll('a').forEach(a => INDEX.push({
      t: a.textContent.trim(), u: a.getAttribute('href'), g: sec, k: col.querySelector('h5').textContent
    })));
  });
  // Páginas del menú de la BD (SFEP_Web_Menu), que pone el servidor desde FEP.Api: así una página nueva del menú se
  // encuentra sin tocar este fichero. Sin API, solo cuentan los enlaces del menú escrito en la página.
  const enIndice = new Set(INDEX.map(it => it.u));
  (window.FEP_MENU || []).forEach(m => { if (!enIndice.has(m.u)) { enIndice.add(m.u); INDEX.push({ t: m.t, u: m.u, g: m.g, k: '' }); } });

  // Destinos exactos de la portada: llevan a la sección y abren su pestaña o su filtro (ver «Ir a una pestaña» al final).
  // Van primero en el índice para que, a igualdad, ganen a las páginas sueltas.
  const CATS = [['abs', 'Absoluto', 'absoluta'], ['men', 'Menores', 'junior infantil cadete alevin benjamin'],
    ['vet', 'Veteranos', 'veteranas senior +35 +40 +45 +50 +55'], ['sil', 'En silla', 'silla ruedas adaptado psr']];
  const PORTADA = [
    ['Inscripciones abiertas', '#insc', 'Portada', 'inscribirme inscripcion plazo abierto campeonato'],
    ['Buscar licencia', 'buscar-licencia', 'Licencias', 'numero licencia buscar consultar federado'],
    ['Buscar jugador en el ranking', 'buscar-ranking', 'Rankings', 'jugador jugadora puesto puntos clasificacion buscar'],
    ['Consultar tu licencia', 'consultar-licencia', 'Licencias', 'login entrar clave codigo acceso cambiar modificar datos carnet licencia'],
    ['Tu licencia', '#acceso', 'Portada', 'licencia tramitar renovar alta certificados carnet'],
    ['Agenda FEP · Eventos', '#h-evs', 'Portada', 'carteles torneos eventos agenda pruebas proximos inscripcion cuenta atras'],
    ['Calendario FEP', '#h-tor', 'Portada', 'calendario pruebas campeonatos fechas'],
    ['Rankings', '#rankings', 'Portada', 'ranking clasificacion puntos'],
    ['Rankings de la FEP: absoluto, menores, veteranos y silla de ruedas', 'rankings', 'Rankings', 'ranking clasificacion puntos unico'],   // página de la web nueva
    ['Estadísticas de jugador/a', 'estadisticas', 'Rankings', 'estadisticas jugador licencia puntos torneos evolucion'],   // página de la web nueva
    ['Noticias', '#h-news', 'Portada', 'actualidad ultimas'],
    ['Selección Española', '#h-sel', 'Portada', 'seleccion espanola mundial equipo nacional'],
    ['El camino al título · Qatar 2026', '#h-ct', 'Portada', 'mundial seleccion world cup'],
    ['Especiales de la Selección: mundiales y europeos', 'especiales.html', 'Selección', 'especial mundial europeo world cup euro trayectoria videos entrevistas'],
    ['Reels de Instagram', '#h-reels', 'Portada', 'videos instagram redes'],
    ['Carné digital y app FEP', '#h-lic', 'Portada', 'licencia app movil carnet qr'],
    ...CATS.map(([c, n, k]) => [`Ranking ${n.toLowerCase()}`, `#ranking-${c}`, 'Rankings', `ranking clasificacion ${k}`]),
    ...CATS.map(([c, n, k]) => [`Calendario ${n.toLowerCase()}`, `#calendario-${c}`, 'Calendario FEP', `calendario pruebas campeonatos fechas ${k}`]),
    ...CATS.map(([c, n, k]) => [`Eventos ${n.toLowerCase()}`, `#eventos-${c}`, 'Agenda FEP', `eventos torneos campeonatos carteles agenda ${k}`]),
    ...['Selección', 'Absoluto', 'Menores', 'Veteranos', 'FEP'].map(c => [`Noticias ${c === 'FEP' ? 'de la FEP' : c.toLowerCase()}`, `#noticias-${c}`, 'Noticias', `noticias actualidad ${c}`]),
    ...CATS.slice(0, 3).map(([c, n, k]) => [`Selección ${n.toLowerCase()}`, `#seleccion-${c}`, 'Selección Española', `seleccion espanola equipo nacional ${k}`]),
    ['Ranking de equipos absolutos', FEP + 'Ranking_Equipos_Absolutos', 'Rankings', 'equipos'],
    ['Calendarios territoriales', 'calendario-territorial', 'Calendarios', 'federaciones autonomicas'],
    ['Calendario de menores de las federaciones autonómicas', 'calendario-menores-ffaa', 'Calendarios', 'menores ffaa territoriales puntuables'],
    ['Guía de menores para familias', 'guia-menores', 'Campeonatos', 'circuito menores categoria edad inscripcion clasificatorio plaza ranking padres'],
    ['Calculadora de puntos de menores', 'calculadora-menores', 'Rankings', 'circuito menores puntos estrellas ranking calcular sumar'],
    ['Calendario de veteranos de las federaciones autonómicas', 'calendario-veteranos-ffaa', 'Calendarios', 'veteranos ffaa territoriales puntuables'],
    ['Solicitar certificados', 'solicitar-certificado', 'Licencias', 'certificado licencia seguro'],
    ['Solicita tu clave de acceso', 'solicitar-clave', 'Licencias', 'contraseña olvidada recordar clave personal'],   // página de la web nueva
    ['Contacto', FEP + 'Contacto', 'La Federación', 'telefono email correo'],
  ].map(([t, u, g, k]) => ({ t, u, g, k }));
  INDEX.unshift(...PORTADA);

  const esc = s => s.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]));
  const mark = (text, words) => {
    let html = esc(text);
    words.forEach(w => { if (w.length > 1) html = html.replace(new RegExp(`(${w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')})`, 'ig'), '<mark>$1</mark>'); });
    return html;
  };
  // Entradas del índice que tienen todas las palabras (en el título, la sección o las palabras clave), las del título
  // primero; sin repetir. La usan las sugerencias de la portada y la página «Buscar».
  const buscarIndice = (texto, max) => {
    const words = norm(texto.trim()).split(/\s+/).filter(Boolean);
    if (!words.length) return [];
    const seen = new Set();
    return INDEX.map(it => {
      const hay = norm(`${it.t} ${it.g} ${it.k}`), title = norm(it.t);
      if (!words.every(w => hay.includes(w))) return null;
      return { it, score: words.filter(w => title.includes(w)).length * 2 + (title.startsWith(words[0]) ? 1 : 0) };
    }).filter(Boolean).sort((a, b) => b.score - a.score).map(h => h.it)
      .filter(it => !seen.has(it.t + it.u) && seen.add(it.t + it.u)).slice(0, max);
  };
  // Los destinos de la portada (#insc…) fuera de ella llevan a la portada.
  const urlIndice = u => u.startsWith('#') && !document.getElementById('fdForm') ? '/' + u : u;

  // Página «Buscar» (buscar?q=): las secciones de la web que encajan con el texto.
  const bq = document.querySelector('[data-bq-secciones]');
  if (bq) {
    const hits = buscarIndice(bq.dataset.q || '', 24);
    if (hits.length) {
      const palabras = (bq.dataset.q || '').trim().split(/\s+/);
      bq.querySelector('[data-bq-lista]').innerHTML = hits.map(it => `<li><a href="${esc(urlIndice(it.u))}"><b>${mark(it.t, palabras)}</b><small>${esc(it.g)}</small></a></li>`).join('');
      bq.querySelector('[data-bq-n]').textContent = hits.length;
      bq.hidden = false;
    }
  }

  const fdQ = $('fdQ'), fdSug = $('fdSug'), fdForm = $('fdForm');
  if (fdQ) {
    let fdSel = -1, fdHits = [], fdTodo = false;
    function fdRender() {
      fdSel = -1;
      if (!fdQ.value.trim()) { fdSug.hidden = true; fdQ.setAttribute('aria-expanded', 'false'); return; }
      fdHits = buscarIndice(fdQ.value, 7);
      const all = `<li class="fd-all" role="option" id="fd-opt-all"><a href="#" data-all>Buscar «${esc(fdQ.value.trim())}» en toda la web</a></li>`;
      fdSug.innerHTML = fdHits.map((it, i) => `<li role="option" id="fd-opt-${i}" aria-selected="false"><a href="${esc(it.u)}"><span>${mark(it.t, fdQ.value.trim().split(/\s+/))}</span><small>${esc(it.g)}</small></a></li>`).join('') + all;
      fdSug.hidden = false;
      fdQ.setAttribute('aria-expanded', 'true');
    }
    function fdMove(d) {
      const opts = [...fdSug.querySelectorAll('[role="option"]')];
      if (!opts.length) return;
      fdSel = (fdSel + d + opts.length) % opts.length;
      opts.forEach((o, i) => o.setAttribute('aria-selected', i === fdSel));
      fdQ.setAttribute('aria-activedescendant', opts[fdSel].id);
    }
    fdQ.addEventListener('input', fdRender);
    fdQ.addEventListener('focus', () => fdQ.value.trim() && fdRender());
    fdQ.addEventListener('keydown', e => {
      if (e.key === 'ArrowDown') { e.preventDefault(); fdMove(1); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); fdMove(-1); }
      else if (e.key === 'Escape') { fdSug.hidden = true; fdQ.setAttribute('aria-expanded', 'false'); }
      else if (e.key === 'Enter' && fdSel >= 0) {
        const a = fdSug.querySelectorAll('[role="option"] a')[fdSel];
        if (!a.hasAttribute('data-all')) { e.preventDefault(); a.click(); }
      }
    });
    // Funciona como un filtro: Enter o «Buscar» llevan al primer resultado (p. ej. «ranking absoluto» → la pestaña Absoluto
    // de Rankings). Si no hay ninguno, o se elige «Buscar … en toda la web», a la página «Buscar» (secciones y noticias).
    fdForm.addEventListener('submit', e => {
      if (fdSel >= 0 || fdTodo) { fdTodo = false; return; }
      fdRender();
      if (!fdHits.length) return;
      e.preventDefault();
      fdSug.hidden = true;
      location.href = fdHits[0].u;
    });
    fdSug.addEventListener('click', e => {
      const a = e.target.closest('a');
      if (a && a.hasAttribute('data-all')) { e.preventDefault(); fdTodo = true; fdForm.requestSubmit(); }
      else if (a) fdSug.hidden = true;
    });
    document.addEventListener('click', e => { if (!e.target.closest('#fdForm')) fdSug.hidden = true; });
  }

  // Buscador guiado "Quiero ver…" (destinos reales de la web actual)
  const fdGuide = $('fdGuide');
  if (fdGuide) {
    const que = $('fdQue'), cat = $('fdCat'), amb = $('fdAmb'), dest = $('fdDest');
    const RANK = { absoluto: 'rankings?s=absoluto', menores: 'rankings?s=menores', veteranos: 'rankings?s=veteranos', equipos: 'Ranking_Equipos_Absolutos', silla: 'rankings?s=silla' };
    // Filtro exacto en la página de destino: las de competición leen ?cat= (abs, men, vet, sil), ?tipo= (parejas, equipos;
    // solo en campeonatos) y ?q= (texto) de la dirección y marcan el filtro al cargar (competicion.js).
    const CAT = { absoluto: 'abs', menores: 'men', veteranos: 'vet', silla: 'sil' };
    const filtro = c => c === 'equipos' ? 'tipo=equipos' : `cat=${CAT[c]}`;
    // El calendario no distingue parejas de equipos: los de equipos se buscan por el nombre («… por Equipos»).
    const filtroCal = c => c === 'equipos' ? 'q=equipos' : `cat=${CAT[c]}`;
    // Territoriales: menores y veteranos tienen su calendario de las FF. AA.; el resto, el territorial filtrado.
    const CAL_FFAA = { menores: 'calendario-menores-ffaa', veteranos: 'calendario-veteranos-ffaa' };
    const resolver = () => {
      const c = cat.value, ct = cat.selectedOptions[0].text.toLowerCase();
      switch (que.value) {
        case 'ranking': return [RANK[c], `Ranking ${ct}`];
        case 'campeonato': return [`campeonatos?${filtro(c)}`, `Campeonatos · ${ct}`];
        case 'licencia': return ['buscar-licencia', 'Buscador de licencias'];   // página de la web nueva
        case 'club': return ['clubes', 'Buscador de clubes'];
        default:
          if (amb.value === 'fep') return [`calendario?${filtroCal(c)}`, `Calendario nacional FEP · ${ct}`];
          return [CAL_FFAA[c] || `calendario-territorial?${filtroCal(c)}`, `Calendario territorial · ${ct}`];
      }
    };
    const update = () => {
      $('fdCatBox').hidden = que.value === 'licencia' || que.value === 'club';
      $('fdAmbBox').hidden = que.value !== 'calendario';
      dest.innerHTML = 'Te llevamos a: <b></b>';
      dest.querySelector('b').textContent = resolver()[1];
    };
    [que, cat, amb].forEach(s => s.addEventListener('change', update));
    // Las páginas que ya existen en la web nueva (buscar-…, calendario…, campeonatos) van sin la dirección de la web actual delante.
    fdGuide.addEventListener('submit', e => { e.preventDefault(); const d = resolver()[0]; location.href = /^(buscar-|calendario|campeonatos|rankings|estadisticas|noticia|clubes)/.test(d) ? d : FEP + d; });
    update();
  }

  // ---------- Franja superior: desplegable de federaciones autonómicas (como en web-fep-002) ----------
  const ffaaBtn = $('ffaaBtn'), ffaaPanel = $('ffaaPanel');
  const setFfaa = open => {
    if (!ffaaPanel) return;
    ffaaPanel.hidden = !open;
    ffaaBtn.setAttribute('aria-expanded', open);
    if (open) { closeMega(); ffaaPanel.querySelector('a')?.focus(); }
  };
  if (ffaaBtn) {
    ffaaBtn.addEventListener('click', () => setFfaa(ffaaPanel.hidden));
    document.addEventListener('click', e => { if (!ffaaPanel.hidden && !e.target.closest('#ffaaDd')) setFfaa(false); });
    $('ffaaDd').addEventListener('focusout', e => { if (!ffaaPanel.hidden && !e.relatedTarget?.closest('#ffaaDd')) setFfaa(false); });
  }

  // ---------- Volver arriba: aparece al bajar y sube al principio de la página (encima de la burbuja de FEPi) ----------
  const toTop = document.createElement('button');
  toTop.type = 'button';
  toTop.className = 'to-top';
  toTop.setAttribute('aria-label', 'Volver arriba');
  toTop.title = 'Volver arriba';
  toTop.innerHTML = '<svg class="i" viewBox="0 0 24 24" aria-hidden="true"><path d="M12 19V5M5 12l7-7 7 7"/></svg>';
  document.body.append(toTop);
  toTop.addEventListener('click', () => {
    scrollTo({ top: 0, behavior: reduceMotion ? 'auto' : 'smooth' });
    // el foco vuelve al inicio (logo) para que el teclado siga desde arriba
    document.querySelector('.nav .brand')?.focus({ preventScroll: true });
  });
  alBajar(700, bajado => toTop.classList.toggle('is-on', bajado));

  // ---------- Franja superior: idiomas (ES · EN · FR · DE · IT · JA · ZH) ----------
  // Se recuerda la elección en este navegador. La web aún no está traducida: cuando lo esté, aquí se cambia de idioma.
  const LANG_KEY = 'fep.idioma';
  const langBtns = $$('.langs .lang-b');
  const setLang = code => langBtns.forEach(b => b.setAttribute('aria-pressed', b.dataset.lang === code));
  let lang = 'es';
  try { lang = localStorage.getItem(LANG_KEY) || 'es'; } catch { /* sin almacenamiento */ }
  if (langBtns.some(b => b.dataset.lang === lang)) setLang(lang);
  langBtns.forEach(b => b.addEventListener('click', () => {
    setLang(b.dataset.lang);
    try { localStorage.setItem(LANG_KEY, b.dataset.lang); } catch { /* sin almacenamiento */ }
  }));

  document.addEventListener('keydown', e => {
    if (e.key !== 'Escape') return;
    if (ffaaPanel && !ffaaPanel.hidden) { setFfaa(false); ffaaBtn.focus(); return; }
    const open = tops.find(isOpen);
    if (open) { closeMega(); open.focus(); } else setDrawer(false);
  });

  /* ---------- Noticias en cuatro formatos (req. 15A). Datos: FEP.Api (los pone el servidor) o, si no responde, assets/js/noticias.js ---------- */
  (() => {
    const N = window.FEP_NOTICIAS || [], mag = document.getElementById('nwMag');
    if (!N.length || !mag) return;
    // n.url: enlace que da la API (la noticia o una web externa); noticias.js no lo trae y se va a la web actual.
    const url = n => e(n.url || 'noticia?id=' + n.id);
    const fecha = fechaNoticia;
    const e = s => String(s).replace(/[&<>"]/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]));

    // 1 · mosaico «Lo último»: una grande + cuatro
    mag.innerHTML = N.slice(0, 5).map((n, i) => `<a class="nw-card${i === 0 ? ' big' : ''}" href="${url(n)}"><img src="${n.img}" alt="" loading="lazy">
      <span class="k">${e(n.cat)} · ${fecha(n.fecha)}</span><b>${e(n.titulo)}</b>${i === 0 ? `<p>${e(n.resumen)}</p>` : ''}</a>`).join('');

    // 2 · por categoría, con pestañas
    const cats = ['Selección', 'Absoluto', 'Menores', 'Veteranos', 'FEP'].filter(c => N.some(n => n.cat === c));
    const tabs = document.getElementById('nwTabs'), list = document.getElementById('nwList');
    // Cuatro y «Ver las N de …» para el resto. La noticia enlaza aquí con ese mismo N (/#noticias-{categoría}), y desde
    // ese enlace la pestaña se abre ya con todas (irAPestana, más abajo).
    const pinta = (c, todas) => {
      const de = N.filter(n => n.cat === c);
      list.innerHTML = (todas ? de : de.slice(0, 4)).map(n => `<a class="nw-row" href="${url(n)}"><img src="${n.img}" alt="" loading="lazy"><span><time>${fecha(n.fecha)}</time><b>${e(n.titulo)}</b></span></a>`).join('')
        + (!todas && de.length > 4 ? `<button type="button" class="btn btn-line btn-sm nw-todas" data-todas="${e(c)}">Ver las ${de.length} de ${e(c)}</button>` : '');
    };
    list.addEventListener('click', ev => { const b = ev.target.closest('[data-todas]'); if (b) pinta(b.dataset.todas, true); });
    tabs.innerHTML = cats.map((c, i) => `<button type="button" aria-pressed="${i === 0}" data-c="${c}">${c}</button>`).join('');
    tabs.addEventListener('click', ev => { const t = ev.target.closest('button'); if (!t) return; tabs.querySelectorAll('button').forEach(x => x.setAttribute('aria-pressed', x === t)); pinta(t.dataset.c); });
    pinta(cats[0]);

    // 3 · titulares numerados (los siguientes al mosaico)
    document.getElementById('nwHeads').innerHTML = N.slice(5, 11).map(n => `<li><a href="${url(n)}"><span><b>${e(n.titulo)}</b><time>${fecha(n.fecha)} · ${e(n.cat)}</time></span></a></li>`).join('');

    // 4 · tira de vídeo: solo noticias que son vídeo (video:true). Si no hay ninguna, el apartado «En vídeo» no se ve
    // (antes se rellenaba con noticias de Selección, que salían con el icono de vídeo sin serlo).
    const vids = N.filter(n => n.video).slice(0, 3);
    document.getElementById('nwVideoBloque').hidden = vids.length === 0;
    document.getElementById('nwVideo').innerHTML = vids.map(n => `<a class="nw-v" href="${url(n)}"><img src="${n.img}" alt="" loading="lazy"><span class="play" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M7 4v16l13-8z"/></svg></span><b>${e(n.titulo)}</b></a>`).join('');
  })();

  /* ---------- Selección Española (req. 16). Datos: assets/js/seleccion.js ---------- */
  (() => {
    const S = window.FEP_SELECCION || [], tabs = document.getElementById('selTabs'), body = document.getElementById('selBody');
    if (!S.length || !tabs) return;
    const url = id => 'noticia?id=' + id;
    const fecha = fechaNoticia;
    const e = s => String(s).replace(/[&<>"]/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]));
    const MED = { oro: 'Oro', plata: 'Plata', bronce: 'Bronce' };
    const pinta = k => {
      const t = S.find(x => x.key === k) || S[0], [lead, ...rest] = t.noticias;
      body.setAttribute('aria-labelledby', 'selTab-' + t.key);
      body.innerHTML = `<a class="sel-lead" href="${url(lead.id)}"><img src="${lead.img}" alt="" loading="lazy">
          <span class="k">Selección ${e(t.nombre)} · ${fecha(lead.fecha)}</span><b>${e(lead.titulo)}</b><span class="btn btn-gold btn-sm go">Leer la noticia</span></a>
        <div class="sel-side">
          <div class="sel-palm"><h3>Palmarés 2026</h3><p class="lema">${e(t.lema)}</p>
            <ul>${t.logros.map(l => `<li><span class="md ${l.medalla}" title="${MED[l.medalla]}">${MED[l.medalla]}</span><span><b>${e(l.titulo)}</b><small>${e(l.evento)}</small></span></li>`).join('')}</ul></div>
          <div class="sel-list">${rest.map(n => `<a class="sel-row" href="${url(n.id)}"><img src="${n.img}" alt="" loading="lazy"><span><time>${fecha(n.fecha)}</time><b>${e(n.titulo)}</b></span></a>`).join('')}</div>
        </div>`;
      // animación de entrada en cada cambio de pestaña (Web Animations API)
      if (!reduceMotion) body.animate([{ opacity: 0, transform: 'translateY(8px)' }, { opacity: 1, transform: 'none' }], { duration: 350, easing: 'ease' });
    };
    tabs.innerHTML = S.map((t, i) => `<button type="button" role="tab" id="selTab-${t.key}" aria-selected="${i === 0}" data-k="${t.key}">${e(t.nombre)}</button>`).join('');
    const pick = b => { tabs.querySelectorAll('button').forEach(x => x.setAttribute('aria-selected', x === b)); pinta(b.dataset.k); };
    tabs.addEventListener('click', ev => { const b = ev.target.closest('button'); if (b) pick(b); });
    tabs.addEventListener('keydown', ev => {
      if (ev.key !== 'ArrowRight' && ev.key !== 'ArrowLeft') return;
      const bs = [...tabs.querySelectorAll('button')], i = bs.indexOf(document.activeElement);
      const n = bs[(i + (ev.key === 'ArrowRight' ? 1 : -1) + bs.length) % bs.length]; n.focus(); pick(n);
    });
    pinta(S[0].key);
  })();

  // ---------- Ir a una pestaña: #ranking-abs, #calendario-men, #eventos-sil, #noticias-Selección, #seleccion-vet ----------
  // Lo usan el buscador y cualquier enlace (también desde otras páginas: /#calendario-vet). Baja hasta la sección y abre
  // esa pestaña o ese filtro. Un #id normal sigue funcionando como siempre.
  const PESTANAS = {
    ranking: [c => $(`t-rk-${c}`), 'rankings'],
    calendario: [c => document.querySelector(`#calChips [data-c="${c}"]`), 'h-tor'],
    eventos: [c => document.querySelector(`.evs-chips [data-ev="${c}"]`), 'h-evs'],
    noticias: [c => document.querySelector(`#nwTabs [data-c="${c}"]`), 'nw-cat'],
    seleccion: [c => $(`selTab-${c}`), 'h-sel'],
  };
  const irAPestana = suave => {
    const m = decodeURIComponent(location.hash.slice(1)).match(/^(ranking|calendario|eventos|noticias|seleccion)-(.+)$/);
    if (!m) return;
    const [buscar, seccion] = PESTANAS[m[1]];
    buscar(m[2])?.click();
    // Noticias de una categoría (enlace desde una noticia o el buscador): con todas a la vista, no solo las cuatro primeras.
    if (m[1] === 'noticias') document.querySelector('#nwList [data-todas]')?.click();
    // «instant» y no «auto»: la página tiene scroll-behavior:smooth en el CSS y «auto» lo heredaría.
    $(seccion)?.scrollIntoView({ behavior: suave && !reduceMotion ? 'smooth' : 'instant', block: 'start' });
  };
  // Desde el buscador (misma página): desplazamiento suave.
  addEventListener('hashchange', () => irAPestana(true));
  // Al entrar con el enlace ya puesto (p. ej. desde otra página): salto directo, y otra vez al terminar de cargar,
  // porque las imágenes cambian la altura de la página.
  irAPestana(false);
  addEventListener('load', () => irAPestana(false));
})();

/* ---------- Fotos de jugadores (podio del ranking): si la foto no existe, se quita y quedan las iniciales ---------- */
(() => {
  const quitar = img => img.remove();
  document.querySelectorAll('img[data-foto]').forEach(img => {
    if (img.complete && img.naturalWidth === 0) quitar(img);
    else img.addEventListener('error', () => quitar(img), { once: true });
  });
})();

/* ---------- Ventanas flotantes (Index.cshtml): último aviso de la FEP y tienda oficial, de una en una ---------- */
(() => {
  const ventanas = [...document.querySelectorAll('.tda')];
  if (!ventanas.length) return;
  const ESPERA = 1500;
  const leer = v => { try { return localStorage.getItem(v.dataset.guardar); } catch { return null; /* sin almacenamiento */ } };
  // Con data-dias se guarda cuándo se cerró; sin él, qué versión se cerró (un aviso nuevo vuelve a salir).
  const cerrada = v => v.dataset.dias
    ? Date.now() - (Number(leer(v)) || 0) < v.dataset.dias * 864e5
    : leer(v) === v.dataset.version;
  const pendientes = ventanas.filter(v => !cerrada(v));

  const siguiente = () => setTimeout(() => { if (pendientes.length) pendientes[0].hidden = false; }, ESPERA);
  const cerrar = v => {
    if (v.hidden) return;
    const conFoco = v.contains(document.activeElement);
    v.hidden = true;
    try { localStorage.setItem(v.dataset.guardar, v.dataset.dias ? Date.now() : v.dataset.version); } catch { /* sin almacenamiento */ }
    // el foco no se pierde al ocultar la ventana
    if (conFoco) document.querySelector('main')?.focus({ preventScroll: true });
    pendientes.shift();
    siguiente();
  };
  pendientes.forEach(v => {
    v.querySelector('.tda-x').addEventListener('click', () => cerrar(v));
    v.querySelector('.btn')?.addEventListener('click', () => setTimeout(() => cerrar(v)));
    v.addEventListener('keydown', e => { if (e.key === 'Escape') cerrar(v); });
  });

  // Comparten esquina con el aviso de cookies: si está abierto, esperan a que se elija.
  // Se mira en DOMContentLoaded porque cookies.js se ejecuta después que este archivo.
  document.addEventListener('DOMContentLoaded', () => {
    const ck = document.getElementById('ck');
    if (ck && !ck.hidden) document.addEventListener('fep:cookies', siguiente, { once: true });
    else siguiente();
  }, { once: true });
})();
