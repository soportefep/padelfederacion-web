// Pago de varios equipos de una federación en la Copa (pago-copa): al elegir la federación se cargan sus equipos, se
// suma lo marcado y no se manda el pago sin ningún equipo marcado. Sin JavaScript funciona igual con los botones.
(() => {
  const sel = document.querySelector('[data-copa-federacion]');
  sel?.addEventListener('change', () => { if (sel.value) sel.form.submit(); });

  const form = document.querySelector('[data-copa-pago]');
  if (!form) return;
  const total = form.querySelector('[data-copa-total]');
  const importe = form.querySelector('[data-copa-importe]');
  const euros = new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'EUR', maximumFractionDigits: 2, minimumFractionDigits: 0 });
  const marcados = () => [...form.querySelectorAll('input[name="Equipos"]:checked')];
  const pintar = () => {
    const suma = marcados().reduce((s, c) => s + Number(c.dataset.cuota || 0), 0);
    if (total && importe) {
      importe.textContent = euros.format(suma) + (marcados().length ? ` (${marcados().length} ${marcados().length === 1 ? 'equipo' : 'equipos'})` : '');
      total.hidden = false;
    }
  };
  form.addEventListener('change', pintar);
  form.addEventListener('submit', (e) => {
    if (marcados().length === 0) {
      e.preventDefault();
      alert('Marca al menos un equipo para pagar.');
    }
  });
  pintar();
})();
