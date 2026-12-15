// Renovación de la licencia (renovar-licencia): el justificante solo con transferencia. Sin JavaScript funciona igual.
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
})();
