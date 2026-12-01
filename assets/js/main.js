// FEP · Estilo Premier — interacciones de la portada
(() => {
  const $ = id => document.getElementById(id);
  const $$ = sel => [...document.querySelectorAll(sel)];
  const reduceMotion = matchMedia('(prefers-reduced-motion: reduce)').matches;

  // ---------- Hero (carrusel de destacados) ----------
  const HERO = [
    { k: 'FIP World Cup · Qatar 2026', t: ['Histórico doblete', 'Campeones', 'del mundo'],
      p: 'Las selecciones masculina y femenina conquistan el Mundial de Qatar. España vuelve a lo más alto del pádel mundial.',
      h: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2976', b: 'Leer la crónica' },
    { k: 'Selección española', t: ['Dos Copas', 'del Mundo', 'en casa'],
      p: 'Javier Rodríguez Piris presenta al presidente del COE los dos trofeos conquistados en Qatar.',
      h: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2986', b: 'Leer la noticia' },
    { k: 'VI Copa de España Ligas Autonómicas · HEAD', t: ['El Prat', 'corona', 'a sus campeones'],
      p: 'Los mejores equipos de las ligas autonómicas se dieron cita en Barcelona.',
      h: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2984', b: 'Ver resultados' },
    { k: 'Circuito de Menores', t: ['Máster Final', 'Babolat', 'Badajoz 2026'],
      p: 'Las promesas del pádel español se citan en Mérida del 20 al 22 de noviembre.',
      h: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2987', b: 'Ver cuadros' }
  ];
  const slides = $$('.hero .slide');
  const dots = $$('.dots button');
  const hK = $('hK'), hT = $('hT'), hP = $('hP'), hL = $('hL');
  let cur = 0, heroTimer;

  function showSlide(i) {
    cur = i;
    slides.forEach((s, k) => s.classList.toggle('on', k === i));
    dots.forEach((d, k) => d.setAttribute('aria-selected', k === i));
    const d = HERO[i];
    hK.textContent = d.k;
    hT.replaceChildren(...d.t.map((txt, n) => {
      const s = document.createElement('span');
      s.className = 'l' + (n + 1);
      s.textContent = txt;
      return s;
    }));
    hP.textContent = d.p;
    hL.href = d.h;
    hL.textContent = d.b;
    clearTimeout(heroTimer);
    if (!reduceMotion) heroTimer = setTimeout(() => showSlide((cur + 1) % slides.length), 7000);
  }
  dots.forEach((d, i) => d.addEventListener('click', () => showSlide(i)));
  showSlide(0);

  // ---------- Cuenta atrás del próximo evento ----------
  const EVENT_START = new Date('2026-11-27T09:00:00+01:00');
  const cdD = $('cdD'), cdH = $('cdH'), cdM = $('cdM'), cdS = $('cdS');
  const pad = n => String(n).padStart(2, '0');
  function tick() {
    let s = Math.max(0, Math.floor((EVENT_START - Date.now()) / 1000));
    cdD.textContent = Math.floor(s / 86400); s %= 86400;
    cdH.textContent = pad(Math.floor(s / 3600)); s %= 3600;
    cdM.textContent = pad(Math.floor(s / 60));
    cdS.textContent = pad(s % 60);
  }
  tick();
  setInterval(tick, 1000);

  // ---------- Carruseles horizontales ----------
  $$('[data-scroll]').forEach(b => b.addEventListener('click', () => {
    const el = $(b.dataset.scroll);
    el.scrollBy({ left: b.dataset.dir * el.clientWidth * 0.8, behavior: 'smooth' });
  }));
  const mom = $('moments'), momBar = $('momBar');
  mom.addEventListener('scroll', () => {
    const p = mom.scrollLeft / Math.max(1, mom.scrollWidth - mom.clientWidth);
    const w = mom.clientWidth / mom.scrollWidth;
    momBar.style.width = (w * 100) + '%';
    momBar.style.transform = 'translateX(' + (p * (1 / w - 1) * 100) + '%)';
  }, { passive: true });
  mom.dispatchEvent(new Event('scroll'));

  // ---------- Selector de ranking (demo) ----------
  const seg = $$('.seg button');
  seg.forEach(b => b.addEventListener('click', () => seg.forEach(x => x.setAttribute('aria-selected', x === b))));

  // ---------- Formularios de demo (sin backend todavía) ----------
  $$('form:not([action])').forEach(f => f.addEventListener('submit', e => e.preventDefault()));

  // ---------- Megamenú ----------
  const menu = $('menu');
  const tops = $$('.mtop');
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
    panelOf(b).querySelectorAll('.mcol').forEach(col => {
      const h = document.createElement('h6');
      h.textContent = col.querySelector('h5').textContent;
      box.append(h);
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

  function setDrawer(open) {
    drawer.classList.toggle('open', open);
    drawer.setAttribute('aria-hidden', !open);
    burger.setAttribute('aria-expanded', open);
    document.body.style.overflow = open ? 'hidden' : '';
  }
  burger.addEventListener('click', () => setDrawer(true));
  drawer.querySelectorAll('[data-close], .sheet a').forEach(el => el.addEventListener('click', () => setDrawer(false)));

  document.addEventListener('keydown', e => {
    if (e.key !== 'Escape') return;
    const open = tops.find(isOpen);
    if (open) { closeMega(); open.focus(); } else setDrawer(false);
  });
})();
