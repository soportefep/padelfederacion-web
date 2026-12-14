// Noticia (Pages/Noticia): subtítulos e índice «En esta noticia», minutos de lectura, franja de datos, barra de
// progreso de lectura y copiar el enlace. Sin JS la noticia se lee entera; solo faltan el índice y los datos.
(() => {
  'use strict';
  const doc = document.querySelector('[data-doc]');
  if (!doc) return;

  // Subtítulos: párrafos que solo llevan una negrita (así se escriben en el gestor de noticias).
  const subts = [];
  doc.querySelectorAll('p').forEach(p => {
    const b = p.querySelector('b, strong');
    const t = p.textContent.trim();
    if (b && t && t === b.textContent.trim() && t.length < 170) {
      p.classList.add('subt');
      p.id = 'apartado-' + (subts.length + 1);
      subts.push(p);
    }
  });

  // Minutos de lectura (200 palabras por minuto).
  const minutos = Math.max(1, Math.round(doc.textContent.trim().split(/\s+/).length / 200));
  document.querySelectorAll('[data-lectura]').forEach(e => { e.textContent = minutos + ' min de lectura'; });
  document.querySelectorAll('[data-lectura-chip]').forEach(e => { e.hidden = false; });
  document.querySelectorAll('[data-min]').forEach(e => { e.textContent = minutos; });
  document.querySelectorAll('[data-secciones]').forEach(e => { e.textContent = subts.length; });
  if (subts.length < 2) document.querySelectorAll('[data-dato-secciones]').forEach(e => e.remove());
  document.querySelectorAll('[data-franja]').forEach(e => { e.hidden = false; });

  // Barra de progreso de lectura.
  const barra = document.querySelector('[data-progreso]');
  if (barra) {
    const pinta = () => {
      const r = doc.getBoundingClientRect();
      const total = Math.max(1, r.height - innerHeight * 0.6);
      barra.style.transform = `scaleX(${Math.min(1, Math.max(0, -r.top / total))})`;
    };
    addEventListener('scroll', pinta, { passive: true });
    pinta();
  }

  // Índice: solo si hay al menos dos apartados; marca en el que estás.
  const indice = document.querySelector('[data-indice]');
  if (indice && subts.length >= 2) {
    subts.forEach(s => {
      const li = document.createElement('li');
      const a = document.createElement('a');
      const span = document.createElement('span');
      a.href = '#' + s.id;
      span.textContent = s.textContent.trim();
      a.append(span);
      li.append(a);
      indice.append(li);
    });
    indice.closest('[data-indice-panel]').hidden = false;
    const enlaces = [...indice.querySelectorAll('a')];
    let actual = -2;
    const marca = () => {
      let i = -1;
      subts.forEach((s, j) => { if (s.getBoundingClientRect().top < 160) i = j; });
      if (i === actual) return;
      actual = i;
      enlaces.forEach((a, j) => { if (j === i) a.setAttribute('aria-current', 'location'); else a.removeAttribute('aria-current'); });
      enlaces[i]?.scrollIntoView({ block: 'nearest' });
    };
    addEventListener('scroll', marca, { passive: true });
    marca();
  }

  // Copiar el enlace.
  document.querySelectorAll('[data-copiar]').forEach(b => b.addEventListener('click', async () => {
    try {
      await navigator.clipboard.writeText(location.href);
      b.dataset.ok = '';
      b.setAttribute('aria-label', 'Enlace copiado');
      setTimeout(() => { delete b.dataset.ok; b.setAttribute('aria-label', 'Copiar el enlace'); }, 1800);
    } catch { /* sin permiso para el portapapeles */ }
  }));
})();
