// Preinscripción de un club (preinscribir-club). En un torneo abierto, el club se busca escribiendo su nombre entre todos
// los de la FEP: según se escribe salen los que más se parecen. En uno cerrado se elige de la lista del torneo. También
// calcula el importe total y enseña lo de la transferencia solo si se paga así. Si el club elegido ya tiene preinscripciones
// en el torneo, se le avisa en una ventana (puede seguir: es otra solicitud). Sin JavaScript el formulario funciona igual.
(() => {
  const form = document.querySelector('[data-pre]');
  if (!form) return;

  const select = form.querySelector('[data-pre-club]');
  const total = form.querySelector('[data-pre-total]');
  const euros = new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'EUR', minimumFractionDigits: 0, maximumFractionDigits: 2 });
  // sin tildes, en minúsculas y sin signos: «C.D. Pádel-Sur» → «c d padel sur»
  const normal = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().replace(/[^a-z0-9ñ]+/g, ' ').trim();
  // palabras que no cuentan para buscar
  const vacias = new Set(['de', 'del', 'la', 'las', 'el', 'los', 'y', 'e']);

  // Aviso del club que ya está preinscrito: una vez por club, al elegirlo. «Elegir otro club» deja la elección vacía.
  const dialogo = document.querySelector('[data-pre-ya-dialogo]');
  const nota = form.querySelector('[data-pre-ya-nota]');
  const ya = JSON.parse(document.querySelector('[data-pre-ya-datos]')?.textContent || '{}');
  const avisados = new Set(select?.value ? [select.value] : []);
  let alElegirOtro = () => select.focus();
  const avisar = () => {
    nota?.remove();
    const texto = select?.value ? ya[select.value] : null;
    if (!texto || !dialogo || avisados.has(select.value)) return;
    avisados.add(select.value);
    dialogo.querySelector('[data-pre-ya-texto]').textContent = texto;
    dialogo.returnValue = '';
    dialogo.showModal();
  };
  // Los botones cierran la ventana diciendo cuál se ha pulsado (Escape la cierra como «seguir»).
  dialogo?.addEventListener('click', (e) => {
    const b = e.target.closest('button[value]');
    if (b) dialogo.close(b.value);
  });
  dialogo?.addEventListener('close', () => {
    if (dialogo.returnValue !== 'otro') return;
    avisados.delete(select.value);
    select.value = '';
    alElegirOtro();
  });
  select?.addEventListener('change', avisar);

  const abierto = form.querySelector('[data-pre-abierto]');
  if (abierto && select) {
    const caja = abierto.querySelector('[data-pre-buscador]');
    const input = abierto.querySelector('[data-pre-buscar]');
    const lista = abierto.querySelector('[data-pre-opciones]');
    const ayuda = form.querySelector('[data-pre-ayuda]');
    const noEsta = form.querySelector('[data-pre-noesta]');
    const manual = form.querySelector('[data-pre-manual]');
    const MAX = 8;
    const clubes = [...select.options].filter((o) => o.value).map((o) => {
      const n = normal(o.text);
      return { id: o.value, nombre: o.text, n, palabras: n.split(' ') };
    });
    const porNombre = new Map(clubes.map((c) => [c.n, c]));
    abierto.querySelector('[data-pre-lista]').hidden = true;
    caja.hidden = false;
    input.required = true;

    // Puntos: todo el nombre empieza así > todas las palabras escritas empiezan alguna palabra del club > aparecen dentro.
    const puntuar = (c, q, trozos) => {
      if (c.n === q) return 1000;
      if (c.n.startsWith(q)) return 900 - c.n.length / 100;
      let p = 0;
      for (const t of trozos) {
        if (c.palabras.some((w) => w.startsWith(t))) p += 10;
        else if (c.n.includes(t)) p += 4;
        else return 0;
      }
      return p - c.n.length / 100;
    };

    let vistos = [], activo = -1;
    const resaltar = (nombre, trozos) => {
      // marca en negrita los trozos escritos (sobre el texto original, comparando sin tildes)
      const base = nombre.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
      const marca = new Array(nombre.length).fill(false);
      for (const t of trozos) {
        let i = base.indexOf(t);
        while (i >= 0) { for (let k = i; k < i + t.length; k++) marca[k] = true; i = base.indexOf(t, i + t.length); }
      }
      const li = document.createDocumentFragment();
      let buf = '', b = false;
      const volcar = () => { if (!buf) return; li.append(b ? Object.assign(document.createElement('b'), { textContent: buf }) : buf); buf = ''; };
      [...nombre].forEach((ch, i) => { if (marca[i] !== b) { volcar(); b = marca[i]; } buf += ch; });
      volcar();
      return li;
    };
    const cerrar = () => { lista.hidden = true; input.setAttribute('aria-expanded', 'false'); input.removeAttribute('aria-activedescendant'); activo = -1; };
    const marcarActivo = (i) => {
      activo = i;
      [...lista.children].forEach((li, k) => li.setAttribute('aria-selected', String(k === i)));
      if (i >= 0 && lista.children[i]?.id) { input.setAttribute('aria-activedescendant', lista.children[i].id); lista.children[i].scrollIntoView({ block: 'nearest' }); }
      else input.removeAttribute('aria-activedescendant');
    };
    const pintar = () => {
      const q = normal(input.value);
      lista.replaceChildren();
      if (!q) { cerrar(); return; }
      const trozos = q.split(' ').filter((t) => t && !vacias.has(t));
      if (!trozos.length) trozos.push(q);
      vistos = clubes.map((c) => ({ c, p: puntuar(c, q, trozos) })).filter((x) => x.p > 0)
        .sort((a, b) => b.p - a.p || a.c.nombre.localeCompare(b.c.nombre, 'es')).slice(0, MAX).map((x) => x.c);
      if (!vistos.length) {
        const li = document.createElement('li');
        li.className = 'pre-combo__nada';
        li.textContent = 'Ningún club de la FEP se llama así. Si es el tuyo, marca «Mi club no está en la lista».';
        lista.append(li);
      }
      vistos.forEach((c, i) => {
        const li = document.createElement('li');
        li.id = `pre-club-op-${i}`;
        li.role = 'option';
        li.dataset.i = i;
        li.append(resaltar(c.nombre, trozos));
        lista.append(li);
      });
      lista.hidden = false;
      input.setAttribute('aria-expanded', 'true');
      marcarActivo(vistos.length ? 0 : -1);
    };
    const comprobar = () => {
      const c = porNombre.get(normal(input.value));
      select.value = c?.id ?? '';
      const escrito = input.value.trim() !== '';
      input.setCustomValidity(c || !escrito || noEsta.checked ? '' : 'Elige tu club de los que salen o, si no aparece, marca «Mi club no está en la lista».');
      ayuda?.classList.toggle('pre-club-ayuda--aviso', escrito && !c && lista.hidden);
    };
    const elegir = (c) => { input.value = c.nombre; cerrar(); comprobar(); avisar(); };
    alElegirOtro = () => { input.value = ''; comprobar(); input.focus(); };

    input.addEventListener('input', () => { pintar(); comprobar(); });
    input.addEventListener('focus', () => { if (input.value && !select.value) pintar(); });
    input.addEventListener('keydown', (e) => {
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
        if (lista.hidden) { pintar(); return e.preventDefault(); }
        if (!vistos.length) return;
        e.preventDefault();
        marcarActivo((activo + (e.key === 'ArrowDown' ? 1 : -1) + vistos.length) % vistos.length);
      } else if (e.key === 'Enter' && !lista.hidden && activo >= 0) {
        e.preventDefault();
        elegir(vistos[activo]);
      } else if (e.key === 'Escape' && !lista.hidden) {
        e.preventDefault();
        cerrar(); comprobar();
      }
    });
    // pointerdown (antes del blur) para que la lista no se cierre antes de elegir
    lista.addEventListener('pointerdown', (e) => {
      const li = e.target.closest('[role="option"]');
      if (!li) return;
      e.preventDefault();
      elegir(vistos[+li.dataset.i]);
    });
    input.addEventListener('blur', () => {
      // al salir, si lo escrito es exactamente uno de los sugeridos (sin tildes), se da por elegido
      if (!select.value && vistos.length === 1 && normal(vistos[0].nombre) === normal(input.value)) input.value = vistos[0].nombre;
      cerrar(); comprobar(); avisar();
    });

    // «Mi club no está en la lista»: en lugar del buscador, su nombre escrito (empieza con lo que ya se había buscado).
    const aMano = () => {
      const si = noEsta.checked, nombre = manual.querySelector('input');
      if (si && !nombre.value && !select.value) nombre.value = input.value.trim();
      abierto.hidden = si;
      if (ayuda) ayuda.hidden = si;
      manual.hidden = !si;
      nombre.required = si;
      input.required = !si;
      comprobar();
    };
    noEsta.addEventListener('change', () => { aMano(); if (noEsta.checked) manual.querySelector('input').focus(); });
    aMano();
  }

  const sumar = () => {
    let suma = 0, equipos = 0;
    for (const s of form.querySelectorAll('[data-pre-cuota]')) {
      const n = Number(s.value) || 0;
      equipos += n;
      suma += n * Number(s.dataset.preCuota);
    }
    if (total) total.textContent = equipos === 0 ? '—' : `${equipos} ${equipos === 1 ? 'equipo' : 'equipos'} · ${euros.format(suma)}`;
    if (importe) importe.textContent = equipos === 0 ? 'elige antes los equipos' : euros.format(suma);
  };
  const importe = form.querySelector('[data-pre-importe]');
  const transferencia = form.querySelector('[data-pre-transferencia]');
  const enviar = form.querySelector('[data-pre-enviar]');
  const pagar = () => {
    const t = form.querySelector('[data-pre-pago]:checked')?.value === 'T';
    if (transferencia) {
      transferencia.hidden = !t;
      transferencia.querySelector('input[type=file]').required = t;
    }
    if (enviar) enviar.textContent = t ? enviar.dataset.preEnviar : 'Continuar al pago';
  };
  form.addEventListener('change', (e) => {
    if (e.target.matches('[data-pre-cuota]')) sumar();
    if (e.target.matches('[data-pre-pago]')) pagar();
  });
  sumar();
  pagar();
})();
