// Solicitar certificados: enseña solo los campos del tipo de certificado y de quien lo pide. Sin JavaScript se ven todos
// (cada uno dice para qué es) y FEP.Api comprueba lo que falte.
(() => {
  const f = document.querySelector('[data-certificado]');
  if (!f) return;
  const marcado = n => f.querySelector(`input[name="${n}"]:checked`)?.value;
  const ver = () => {
    const tipo = marcado('TipoCertificado');
    const quien = marcado('TipoSolicitante');
    f.querySelectorAll('[data-si-tipo]').forEach(e => { e.hidden = e.dataset.siTipo !== tipo; });
    f.querySelectorAll('[data-si-quien]').forEach(e => { e.hidden = !quien || !e.dataset.siQuien.split(' ').includes(quien); });
  };
  f.addEventListener('change', ver);
  ver();
})();
