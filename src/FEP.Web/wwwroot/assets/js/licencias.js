// Licencias (renovar-licencia y licencia-silla): el justificante solo con transferencia; las provincias de la comunidad
// elegida; «Resido en España» solo para quien no es español. Sin JavaScript el formulario funciona igual.
(() => {
  const pagos = [...document.querySelectorAll('[data-lic-pago]')];
  const justificante = document.querySelector('[data-lic-justificante]');
  const pintarPago = () => {
    if (!justificante) return;
    const transferencia = pagos.find((r) => r.checked)?.value === 'T';
    justificante.hidden = !transferencia;
    const archivo = justificante.querySelector('input');
    if (archivo) archivo.required = transferencia;
  };
  pagos.forEach((r) => r.addEventListener('change', pintarPago));
  pintarPago();

  const comunidad = document.querySelector('[data-lic-comunidad]');
  const provincia = document.querySelector('[data-lic-provincia]');
  const pintarProvincias = () => {
    if (!comunidad || !provincia) return;
    const c = comunidad.value;
    for (const o of provincia.options) {
      if (!o.value) continue;
      const visible = !c || !o.dataset.comunidad || o.dataset.comunidad === c;
      o.hidden = !visible;
      o.disabled = !visible;
      if (!visible && o.selected) provincia.value = '';
    }
  };
  comunidad?.addEventListener('change', pintarProvincias);
  pintarProvincias();

  const nacionalidad = document.querySelector('[data-lic-nacionalidad]');
  const residente = document.querySelector('[data-lic-residente]');
  const pintarResidente = () => { if (nacionalidad && residente) residente.hidden = nacionalidad.value === '71'; };
  nacionalidad?.addEventListener('change', pintarResidente);
  pintarResidente();
})();
