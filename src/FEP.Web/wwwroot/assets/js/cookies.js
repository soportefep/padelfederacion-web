// Aviso y configuración de cookies (Pages/Shared/_BannerCookies.cshtml).
// La elección se guarda un año en la cookie «fep_cookies» (v1.a1 = acepta análisis, v1.a0 = solo técnicas), legible
// también desde el servidor. Otros scripts la consultan con window.FEP_COOKIES.analitica o escuchan «fep:cookies»
// antes de cargar nada de análisis (hoy la web nueva no carga ninguno).
(() => {
  const NOMBRE = 'fep_cookies';
  const leer = () => {
    const m = document.cookie.match(/(?:^|;\s*)fep_cookies=v1\.a([01])/);
    return m ? { analitica: m[1] === '1' } : null;
  };

  const ck = document.getElementById('ck');
  if (!ck) return;
  const cfg = document.getElementById('ckCfg');
  const cfgB = document.getElementById('ckCfgB');
  const save = document.getElementById('ckSave');
  const ana = document.getElementById('ckAnaSw');
  const titulo = document.getElementById('ckT');
  let volverA = null;

  const publicar = eleccion => {
    window.FEP_COOKIES = { ...eleccion, configurar: abrir };
    document.dispatchEvent(new CustomEvent('fep:cookies', { detail: eleccion }));
  };

  function verConfig(si) {
    cfg.hidden = !si;
    save.hidden = !si;
    cfgB.hidden = si;
    cfgB.setAttribute('aria-expanded', si);
  }

  // Desde el pie («Configurar cookies»): directamente en la segunda capa y con el foco en el aviso
  function abrir(desde) {
    volverA = desde instanceof HTMLElement ? desde : document.activeElement;
    ana.checked = !!leer()?.analitica;
    verConfig(true);
    ck.hidden = false;
    titulo.focus();
  }

  function guardar(analitica) {
    const seguro = location.protocol === 'https:' ? '; Secure' : '';
    document.cookie = `${NOMBRE}=v1.a${analitica ? 1 : 0}; Max-Age=${365 * 24 * 3600}; Path=/; SameSite=Lax${seguro}`;
    ck.hidden = true;
    verConfig(false);
    publicar({ analitica });
    // el foco vuelve a donde estaba (p. ej. al botón del pie) en lugar de perderse al ocultar el aviso
    if (volverA && document.contains(volverA)) volverA.focus();
    volverA = null;
  }

  ck.querySelectorAll('[data-ck]').forEach(b => b.addEventListener('click', () => guardar(b.dataset.ck === '1')));
  save.addEventListener('click', () => guardar(ana.checked));
  cfgB.addEventListener('click', () => { verConfig(true); ana.focus(); });
  // Escape cierra el panel solo si ya había una elección guardada (la primera vez hay que elegir)
  ck.addEventListener('keydown', e => {
    if (e.key === 'Escape' && leer()) { ck.hidden = true; verConfig(false); volverA?.focus(); volverA = null; }
  });
  document.querySelectorAll('[data-cookies-config]').forEach(b => b.addEventListener('click', () => abrir(b)));

  const previa = leer();
  if (previa) publicar(previa);
  else { window.FEP_COOKIES = { analitica: false, configurar: abrir }; ck.hidden = false; }
})();
