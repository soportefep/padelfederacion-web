// Página de especiales (especiales.html). Datos: assets/js/especiales.js
(() => {
  const E = window.FEP_ESPECIALES || [];
  const grid = document.getElementById('espGrid'), lista = document.getElementById('espLista'), det = document.getElementById('espDetalle');
  const filtro = document.getElementById('espFiltro');
  if (!grid) return;

  const MESC = ['ene', 'feb', 'mar', 'abr', 'may', 'jun', 'jul', 'ago', 'sep', 'oct', 'nov', 'dic'];
  const fecha = s => { const d = new Date(s + 'T00:00:00'); return `${d.getDate()} ${MESC[d.getMonth()]} ${d.getFullYear()}`; };
  const e = s => String(s == null ? '' : s).replace(/[&<>"]/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[ch]));
  const noticia = id => 'https://www.padelfederacion.es/noticia.asp?Idnoticia=' + id;
  const TIPO = { mundial: 'Mundial', europeo: 'Europeo' };
  const MED = { oro: 'Oro', plata: 'Plata', bronce: 'Bronce' };
  const PLAY = '<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M7 4v16l13-8z"/></svg>';
  const baseTitle = document.title;

  // ---------- Listado ----------
  const tarjeta = v => `<a class="el-card" href="#${v.slug}">
      <img src="${v.img}" alt="" loading="lazy">
      <span class="el-tags"><i class="t-${v.tipo}">${TIPO[v.tipo]}</i><i>${e(v.equipo)}</i></span>
      <span class="el-in">
        <small>${e(v.sede)} · ${e(v.fechas)}</small>
        <b>${e(v.nombre)}</b><em>${e(v.edicion)}</em>
        <span class="el-med">${v.resultado.map(r => `<i class="${r.medalla}">${e(r.texto)}</i>`).join('')}</span>
        <span class="el-count">${v.trayectoria.length} fases · ${v.videos.length} vídeos · ${v.entrevistas.length} entrevistas</span>
        <span class="el-go">Ver el especial <svg class="i" viewBox="0 0 24 24"><path d="M5 12h14M13 6l6 6-6 6"/></svg></span>
      </span></a>`;
  const pintaLista = f => {
    const items = E.filter(v => f === 'todos' || v.tipo === f);
    grid.innerHTML = items.length ? items.map(tarjeta).join('')
      : `<p class="ed-empty">Todavía no hay especiales de ${f === 'europeo' ? 'europeos' : 'mundiales'}.</p>`;
    filtro.querySelectorAll('a').forEach(a => a.setAttribute('aria-current', a.dataset.f === f ? 'true' : 'false'));
  };

  // ---------- Detalle de un especial ----------
  const video = v => v.youtube
    ? `<button type="button" class="ev-v" data-yt="${e(v.youtube)}" aria-label="Reproducir: ${e(v.titulo)}"><img src="${v.img || `https://i.ytimg.com/vi/${e(v.youtube)}/hqdefault.jpg`}" alt="" loading="lazy"><span class="play">${PLAY}</span><b>${e(v.titulo)}</b></button>`
    : `<a class="ev-v" href="${e(v.url)}"><img src="${v.img}" alt="" loading="lazy"><span class="play">${PLAY}</span><b>${e(v.titulo)}</b></a>`;
  const entrevista = x => {
    const body = `<img src="${x.img}" alt="" loading="lazy"><span><small>${e(x.rol)}</small><b>${e(x.nombre)}</b><em>${e(x.titulo)}</em></span>`;
    return x.youtube ? `<button type="button" class="ev-int" data-yt="${e(x.youtube)}">${body}</button>` : `<a class="ev-int" href="${e(x.url)}">${body}</a>`;
  };
  const vacio = txt => `<p class="ed-empty">${txt}</p>`;

  const pintaDetalle = v => {
    const otros = E.filter(x => x !== v);
    det.innerHTML = `
    <div class="ed-hero"><img src="${v.img}" alt="">
      <div class="wrap ed-hero-in">
        <a class="ed-back" href="especiales.html"><svg class="i" viewBox="0 0 24 24"><path d="M19 12H5M11 18l-6-6 6-6"/></svg>Todos los especiales</a>
        <span class="el-tags"><i class="t-${v.tipo}">${TIPO[v.tipo]}</i><i>Selección ${e(v.equipo)}</i></span>
        <h2 class="tt" id="h-ed"><span>${e(v.nombre)}</span><b>${e(v.edicion)}</b></h2>
        <p class="ed-meta">${e(v.sede)} · ${e(v.fechas)}</p>
        <p class="ed-lema">${e(v.lema)}</p>
        <div class="ed-res">
          <ul class="ed-med">${v.resultado.map(r => `<li><span class="md ${r.medalla}">${MED[r.medalla]}</span>${e(r.texto)}</li>`).join('')}</ul>
          ${v.datos && v.datos.length ? `<ul class="ed-stats">${v.datos.map(d => `<li><b>${e(d[0])}</b><small>${e(d[1])}</small></li>`).join('')}</ul>` : ''}
        </div>
      </div>
    </div>
    <nav class="ed-nav" aria-label="Secciones del especial"><div class="wrap">
      <a href="#ed-tray" data-sec>Trayectoria <small>${v.trayectoria.length}</small></a>
      <a href="#ed-videos" data-sec>Vídeos <small>${v.videos.length}</small></a>
      <a href="#ed-int" data-sec>Entrevistas <small>${v.entrevistas.length}</small></a>
      <a href="#ed-not" data-sec>Noticias <small>${v.noticias.length + v.trayectoria.filter(t => t.noticia).length}</small></a>
    </div></nav>
    <div class="wrap ed-body">
      <section class="ed-sec" id="ed-tray" aria-labelledby="h-tray">
        <h3 class="ed-h" id="h-tray">Trayectoria</h3>
        ${v.staff ? `<p class="ed-staff">${e(v.staff)}</p>` : ''}
        <ol class="ed-tl">${v.trayectoria.map((t, i) => `<li class="${t.final ? 'is-final' : ''}">
          <span class="ed-dot" aria-hidden="true">${t.final ? '🏆' : String(i + 1).padStart(2, '0')}</span>
          <div class="ed-step">
            ${t.img ? `<img src="${t.img}" alt="" loading="lazy">` : ''}
            <div><small>${e(t.fase)} · ${fecha(t.fecha)}</small><p>${e(t.texto)}</p>
              ${t.noticia ? `<a href="${noticia(t.noticia)}">Leer la crónica <svg class="i" viewBox="0 0 24 24"><path d="M5 12h14M13 6l6 6-6 6"/></svg></a>` : ''}</div>
          </div></li>`).join('')}</ol>
      </section>
      <section class="ed-sec" id="ed-videos" aria-labelledby="h-vid">
        <h3 class="ed-h" id="h-vid">Vídeos <a href="https://www.youtube.com/user/FedEspPadel" target="_blank" rel="noopener">Canal de YouTube →</a></h3>
        ${v.videos.length ? `<div class="ed-vgrid">${v.videos.map(video).join('')}</div>` : vacio('Los vídeos de este especial (resúmenes, mejores puntos, celebraciones) aparecerán aquí en cuanto se publiquen.')}
      </section>
      <section class="ed-sec" id="ed-int" aria-labelledby="h-int">
        <h3 class="ed-h" id="h-int">Entrevistas</h3>
        ${v.entrevistas.length ? `<div class="ed-igrid">${v.entrevistas.map(entrevista).join('')}</div>` : vacio('Aquí irán las entrevistas a jugadores, jugadoras y seleccionadores. Aún no hay ninguna publicada para este especial.')}
      </section>
      <section class="ed-sec" id="ed-not" aria-labelledby="h-not">
        <h3 class="ed-h" id="h-not">Todas las noticias <a href="https://www.padelfederacion.es/Archivos_Multimedia">Galería de fotos →</a></h3>
        <div class="ed-ngrid">${v.noticias.concat(v.trayectoria.filter(t => t.noticia).map(t => ({ id: t.noticia, fecha: t.fecha, img: t.img, titulo: `${t.fase}: ${t.texto}` })))
          .sort((a, b) => b.fecha.localeCompare(a.fecha))
          .map(n => `<a class="ed-n" href="${noticia(n.id)}"><img src="${n.img}" alt="" loading="lazy"><span><time>${fecha(n.fecha)}</time><b>${e(n.titulo)}</b></span></a>`).join('')}</div>
      </section>
      ${otros.length ? `<section class="ed-sec" aria-labelledby="h-otros"><h3 class="ed-h" id="h-otros">Otros especiales</h3><div class="el-grid el-mini">${otros.map(tarjeta).join('')}</div></section>` : ''}
    </div>`;
    document.title = `${v.nombre} ${v.edicion} · Especiales · FEP`;
  };

  // Vídeos y entrevistas de YouTube: se reproducen en su sitio (sin cookies hasta pulsar)
  det.addEventListener('click', ev => {
    const b = ev.target.closest('[data-yt]');
    if (!b) return;
    const f = document.createElement('iframe');
    f.src = `https://www.youtube-nocookie.com/embed/${encodeURIComponent(b.dataset.yt)}?autoplay=1&rel=0`;
    f.title = b.textContent.trim();
    f.allow = 'autoplay; encrypted-media; picture-in-picture; fullscreen';
    f.className = 'ev-frame';
    b.replaceWith(f);
  });
  // Índice de secciones: desplazamiento sin cambiar la dirección del especial
  det.addEventListener('click', ev => {
    const a = ev.target.closest('a[data-sec]');
    if (!a) return;
    ev.preventDefault();
    document.querySelector(a.getAttribute('href')).scrollIntoView({ behavior: 'smooth', block: 'start' });
  });

  // ---------- Rutas: especiales.html · #mundiales · #europeos · #<slug> ----------
  const route = () => {
    const h = decodeURIComponent(location.hash.slice(1));
    const v = E.find(x => x.slug === h);
    if (v) {
      lista.hidden = true; det.hidden = false; pintaDetalle(v); document.body.classList.add('is-detail');
      filtro.querySelectorAll('a').forEach(a => a.setAttribute('aria-current', a.dataset.f === v.tipo ? 'true' : 'false'));
      window.scrollTo(0, 0);
      return;
    }
    det.hidden = true; lista.hidden = false; document.title = baseTitle; document.body.classList.remove('is-detail');
    pintaLista(h === 'mundiales' ? 'mundial' : h === 'europeos' ? 'europeo' : 'todos');
  };
  window.addEventListener('hashchange', route);
  route();
})();
