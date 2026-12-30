/* Circuito de menores: categoría por año de nacimiento (guía), calculadora de puntos y calendario del año.
   Los torneos y las normas de la temporada llegan en el JSON #mnDatos (PruebasMenores.Json). */
(() => {
  'use strict';
  const $ = id => document.getElementById(id);
  const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
  const op = (v, t, s) => `<option value="${esc(v)}"${s ? ' selected' : ''}>${esc(t)}</option>`;

  /* ---------- Guía ---------- */
  const nac = $('mnNac');
  if (nac) {
    const pinta = () => {
      document.querySelectorAll('#mnCats li').forEach(li => {
        const on = +nac.value >= +li.dataset.desde && +nac.value <= +li.dataset.hasta;
        li.classList.toggle('on', on);
        if (on) { $('mnCatRes').textContent = 'Juega en ' + li.querySelector('b').textContent; }
      });
    };
    nac.addEventListener('change', pinta);
    pinta();   // el navegador puede recordar otro año al volver atrás
    const enlaces = [...document.querySelectorAll('.mn-indice a')];
    const obs = new IntersectionObserver(es => es.forEach(e => {
      if (!e.isIntersecting) { return; }
      enlaces.forEach(a => a.getAttribute('href').endsWith('#' + e.target.id) ? a.setAttribute('aria-current', 'true') : a.removeAttribute('aria-current'));
    }), { rootMargin: '-20% 0px -70% 0px' });
    document.querySelectorAll('.mn-guia .cp-sec').forEach(s => obs.observe(s));
  }

  const json = $('mnDatos');
  if (!json) { return; }
  const D = JSON.parse(json.textContent);
  const TIPOS = Object.fromEntries(D.tipos.map(t => [t.k, t]));
  const MESES = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'];
  const COMUN = -1;
  const T = D.torneos.map(t => ({ ...t, id: [t.f ?? 0, t.a, t.n].join('|') }));
  const fmt = n => n.toLocaleString('es-ES', { useGrouping: 'always' });

  /* Lo elegido se recuerda solo en este dispositivo. */
  const CLAVE = 'fep-menores-' + D.anio;
  let com = '', mios = [];
  try {
    const g = JSON.parse(localStorage.getItem(CLAVE));
    if (g) {
      com = D.comunidades.some(c => String(c.id) === g.com) ? g.com : '';
      mios = (g.mios || []).filter(m => T.some(t => t.id === m.id) && [m.r, m.p, m.x].every(Number.isInteger) && (!m.y || TIPOS[m.y]));
    }
  } catch { /* sin almacenamiento o con otro formato: se empieza de cero */ }
  const guarda = () => { try { localStorage.setItem(CLAVE, JSON.stringify({ com, mios })); } catch { /* modo privado */ } };

  const comunidad = () => D.comunidades.find(c => String(c.id) === com);
  /* Las comunidades sin calendario publicado usan las pruebas comunes. */
  const esMia = t => com !== '' && (String(t.f) === com || (t.f === COMUN && !comunidad().c));
  const color = t => t.t === 'EQ' ? 'e' : t.t === 'CE' || t.t === 'CA' || t.t === 'PT' || t.t === 'PO' ? 'w' : t.t === 'CI' && /clasificatorio/i.test(t.n) ? 'c' : '';

  document.querySelectorAll('[data-mn-com]').forEach(s => {
    s.innerHTML = op('', 'Elige tu comunidad') + D.comunidades.map(c => op(c.id, c.n, String(c.id) === com)).join('');
    s.addEventListener('change', () => { com = s.value; guarda(); lista?.(); pinta?.(); calendario?.(); });
  });
  const avisaSinCalendario = () => document.querySelectorAll('[data-mn-sincal]').forEach(p => {
    p.hidden = !com || comunidad().c;
    if (!p.hidden) { p.textContent = `La federación de ${comunidad().n} aún no tiene publicadas aquí sus pruebas puntuables de ${D.anio}. Salen las fechas comunes a todas las comunidades.`; }
  });

  /* ---------- Calculadora ---------- */
  let lista, pinta;
  if ($('mnMios')) {
    const RONDAS = ['Campeones', 'Finalistas', 'Semifinales', 'Cuartos', 'Octavos', 'Dieciseisavos'];
    const RONDAS_MASTER = ['Campeones', 'Finalistas', 'Semifinales', 'Terceros de grupo', 'Cuartos de grupo'];
    const TRAMOS = ['6-7', '8-11', '12-15', '16 o más'];
    const torneo = m => T.find(t => t.id === m.id);
    const tipo = m => TIPOS[m.y || torneo(m).t];
    const variable = m => tipo(m).e.length > 1;
    const conExtra = m => tipo(m).x && (!variable(m) || m.p === 3);
    const rondas = m => tipo(m).k === 'MF' ? RONDAS_MASTER : RONDAS.slice(0, variable(m) ? [3, 4, 4, 6][m.p] : 6);
    const puntos = m => tipo(m).k === 'MF' ? D.master[m.r]
      : D.puntos[(variable(m) ? tipo(m).e[m.p] : tipo(m).e[0]) + (conExtra(m) ? m.x : 0)][m.r];
    /* Los mejores resultados, con un tope para los de fuera de la comunidad. */
    const queSuman = () => {
      let n = 0, fuera = 0;
      return new Set(mios.map((m, i) => ({ i, p: puntos(m), mia: esMia(torneo(m)) })).sort((a, b) => b.p - a.p).filter(o => {
        if (n >= D.pruebas || (!o.mia && fuera >= D.pruebas - D.propias)) { return false; }
        n++;
        if (!o.mia) { fuera++; }
        return true;
      }).map(o => o.i));
    };

    $('mnMes').innerHTML = op('', 'Todos') + MESES.map((m, i) => op(i + 1, m)).join('');
    $('mnTipo').innerHTML = op('', 'Todos') + D.tipos.map(t => op(t.k, t.n)).join('');

    lista = () => {
      const amb = $('mnAmb').value, mes = $('mnMes').value, ti = $('mnTipo').value;
      const v = T.filter(t => t.t !== 'EQ' && (t.f === null || esMia(t)) && (!amb || (amb === 'N') === (t.f === null))
        && (!mes || (t.a && +t.a.slice(5, 7) === +mes)) && (!ti || t.t === ti));
      const ya = t => t.a && mios.some(m => m.id === t.id);   // los torneos tipo, sin fecha, se pueden repetir
      $('mnLista').innerHTML = v.map(t => `<li class="mn-t"><span class="mn-f ${color(t)}">${esc(t.d)}</span><span><b>${esc(t.n)}</b><small>${esc(t.s)}</small></span><button class="btn btn-sm mn-negro" type="button" data-add="${esc(t.id)}" aria-disabled="${!!ya(t)}" aria-label="${ya(t) ? 'Ya añadido' : 'Añadir'}: ${esc(t.n)}">${ya(t) ? 'Añadido' : 'Añadir'}</button></li>`).join('')
        || `<li class="mn-vacio">${amb === 'C' && !com ? 'Elige tu comunidad para ver sus torneos.' : 'No hay torneos con esos filtros. Cambia el mes o el tipo.'}</li>`;
      avisaSinCalendario();
    };

    pinta = () => {
      const s = queSuman();
      let tot = 0, mia = 0;
      s.forEach(i => { tot += puntos(mios[i]); if (esMia(torneo(mios[i]))) { mia++; } });
      const fuera = s.size - mia, no = mios.length - s.size;
      $('mnTotal').textContent = fmt(tot);
      $('mnResumen').textContent = mios.length
        ? `${s.size === 1 ? 'Cuenta' : 'Cuentan'} ${s.size} de ${D.pruebas} pruebas: ${mia} de tu comunidad y ${fuera} de fuera.${no ? ` ${no} no ${no === 1 ? 'suma' : 'suman'}.` : ''}${com ? '' : ' Elige tu comunidad para contarlas bien.'}`
        : 'Añade torneos y elige hasta dónde llega la pareja.';
      $('mnHuecos').innerHTML = Array.from({ length: D.pruebas }, (_, i) => `<i class="${i < fuera ? 'f' : i < s.size ? 'c' : ''}"></i>`).join('');
      const sel = (i, k, t, opciones, v) => `<label>${t}<select data-i="${i}" data-k="${k}">${opciones.map(([val, txt]) => op(val, txt, val === v)).join('')}</select></label>`;
      const num = l => l.map((t, j) => [j, t]);
      $('mnMios').innerHTML = mios.map((m, i) => {
        const t = torneo(m);
        return `<li class="mn-m${s.has(i) ? '' : ' no'}"><div class="mn-m-c"><span><b>${esc(t.n)}</b><small>${esc(t.d)}, ${esc(t.s)}${s.has(i) ? '' : '. No suma'}</small></span><strong>${fmt(puntos(m))}</strong></div><div class="mn-m-s">${
          sel(i, 'r', '¿Hasta dónde llega?', num(rondas(m)), m.r)}${
          t.q ? sel(i, 'y', 'Tipo de torneo', [['CI', TIPOS.CI.n], ['PR', TIPOS.PR.n], ['CA', TIPOS.CA.n]], m.y || t.t) : ''}${
          variable(m) ? sel(i, 'p', 'Deportistas', num(TRAMOS), m.p) : ''}${
          conExtra(m) ? sel(i, 'x', 'Nivel de las parejas', num(['Normal', '+1 estrella', '+2 estrellas']), m.x) : ''
        }</div><button class="btn btn-line btn-sm" type="button" data-del="${i}" aria-label="Quitar ${esc(t.n)}">Quitar</button></li>`;
      }).join('') || '<li class="mn-vacio">Todavía no hay torneos.</li>';
      guarda();
    };

    let aviso;
    const avisa = t => {
      const p = $('mnToast');
      p.textContent = t;
      p.classList.add('on');
      clearTimeout(aviso);
      aviso = setTimeout(() => p.classList.remove('on'), 2500);
    };
    $('mnLista').addEventListener('click', e => {
      const b = e.target.closest('[data-add]');
      if (!b) { return; }
      if (b.getAttribute('aria-disabled') === 'true') { avisa('Ya está en «Mi temporada».'); return; }
      const id = b.dataset.add;
      mios.push({ id, r: 2, p: 3, x: 0 });
      pinta();
      lista();
      [...$('mnLista').querySelectorAll('[data-add]')].find(x => x.dataset.add === id)?.focus();   // la lista se ha vuelto a pintar
      avisa('Añadido a «Mi temporada».');
    });
    $('mnMios').addEventListener('click', e => {
      const b = e.target.closest('[data-del]');
      if (!b) { return; }
      mios.splice(+b.dataset.del, 1);
      pinta();
      lista();
      ($('mnMios').querySelector('[data-del]') || $('mnVaciar')).focus();
    });
    $('mnMios').addEventListener('change', e => {
      const { i, k } = e.target.dataset, m = mios[i];
      m[k] = k === 'y' ? e.target.value : +e.target.value;
      m.r = Math.min(m.r, rondas(m).length - 1);
      pinta();
      $('mnMios').querySelector(`[data-i="${i}"][data-k="${k}"]`)?.focus();
    });
    $('mnVaciar').addEventListener('click', () => { mios = []; pinta(); lista(); });
    ['mnAmb', 'mnMes', 'mnTipo'].forEach(id => $(id).addEventListener('change', lista));
    lista();
    pinta();
  }

  /* ---------- Calendario del año ---------- */
  let calendario;
  if ($('mnMeses')) {
    const chips = [...document.querySelectorAll('#mnChips button')];
    const iso = (m, d) => `${D.anio}-${String(m).padStart(2, '0')}-${String(d).padStart(2, '0')}`;
    const clase = t => t.t === 'EQ' ? 'E' : t.f === null ? 'N' : 'C';
    calendario = () => {
      const on = new Set(chips.filter(b => b.getAttribute('aria-pressed') === 'true').map(b => b.dataset.c));
      const vis = T.filter(t => t.a && (t.f === null || esMia(t))).map(t => ({ ...t, k: clase(t) }));
      const ev = vis.filter(t => on.has(t.k));
      if (on.has('X')) {
        T.filter(t => t.f === null && t.c).forEach(t => ev.push({
          k: 'X', a: t.c, z: t.c, d: `${+t.c.slice(8)} ${MESES[+t.c.slice(5, 7) - 1].slice(0, 3).toLowerCase()}`, n: 'Cierre: ' + t.n.replace('Circuito ', ''), s: 'a las ' + t.h,
        }));
      }
      ev.sort((x, y) => x.a < y.a ? -1 : x.a > y.a ? 1 : 0);
      $('mnMeses').innerHTML = MESES.map((nombre, i) => {
        const m = i + 1, hueco = (new Date(D.anio, i, 1).getDay() + 6) % 7, dias = new Date(D.anio, m, 0).getDate();
        const de = d => ['N', 'C', 'E'].map(k => ev.find(e => e.k === k && e.a <= iso(m, d) && e.z >= iso(m, d))).find(Boolean);
        let h = '<tr>' + '<td></td>'.repeat(hueco);
        for (let d = 1; d <= dias; d++) {
          const w = (hueco + d - 1) % 7, e = de(d), c = [];
          if (e) {
            c.push(e.k);
            if (d === 1 || w === 0 || de(d - 1) !== e) { c.push('a'); }
            if (d === dias || w === 6 || de(d + 1) !== e) { c.push('z'); }
          }
          if (ev.some(q => q.k === 'X' && q.a === iso(m, d))) { c.push('X'); }
          h += `<td class="${c.join(' ')}"><span>${d}</span></td>${w === 6 && d < dias ? '</tr><tr>' : ''}`;
        }
        const suyos = ev.filter(e => +e.a.slice(5, 7) === m || +e.z.slice(5, 7) === m);
        return `<section class="mn-mes"><h3>${nombre}</h3><table aria-hidden="true"><thead><tr>${[...'LMXJVSD'].map(q => `<th>${q}</th>`).join('')}</tr></thead><tbody>${h}</tr></tbody></table><ul>${
          suyos.map(e => `<li><i class="${e.k}">${esc(e.d)}</i><span><b>${e.u ? `<a href="${esc(e.u)}">${esc(e.n)}</a>` : esc(e.n)}</b><small>${esc(e.s)}</small></span></li>`).join('') || '<li class="mn-nada">Sin fechas este mes</li>'}</ul></section>`;
      }).join('');
      avisaSinCalendario();
    };
    chips.forEach(b => b.addEventListener('click', () => {
      b.setAttribute('aria-pressed', b.getAttribute('aria-pressed') !== 'true');
      calendario();
    }));
    calendario();
  }
})();
