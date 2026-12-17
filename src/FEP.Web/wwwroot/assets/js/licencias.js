// Licencias (renovar-licencia y alta-licencia): el justificante solo con transferencia y, en el alta, los datos del tutor solo
// para menores, los de residencia solo para quien no es español y el precio según la edad. Sin JavaScript funciona igual.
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

  const alta = document.querySelector('[data-licencia-alta]');
  if (!alta) return;
  const nacimiento = alta.querySelector('[data-alta-nacimiento]');
  const dni = alta.querySelector('[data-alta-dni]');
  const menor = alta.querySelector('[data-alta-menor]');
  const precio = alta.querySelector('[data-alta-precio]');
  const nacionalidad = alta.querySelector('[data-alta-nacionalidad]');
  const tarifas = JSON.parse(alta.dataset.tarifas || '[]');

  const pintarEdad = () => {
    const [a, m, d] = nacimiento.value.split('-').map(Number);
    const valida = a > 1900;
    const hoy = new Date();
    const edad = valida ? hoy.getFullYear() - a - (hoy.getMonth() + 1 < m || (hoy.getMonth() + 1 === m && hoy.getDate() < d) ? 1 : 0) : 99;
    menor.hidden = edad >= 18;
    menor.querySelectorAll('input').forEach((c) => { c.required = edad < 18; });
    dni.required = edad >= 14;
    const tarifa = valida && tarifas.find((t) => (t.de ?? 0) <= a && (t.a ?? 9999) >= a);
    precio.textContent = tarifa ? tarifa.precio : '';
  };
  nacimiento.addEventListener('input', pintarEdad);
  pintarEdad();

  const pintarNacionalidad = () => {
    const espanol = nacionalidad.value === '71';
    alta.querySelectorAll('[data-alta-extranjero]').forEach((c) => { c.hidden = espanol; });
  };
  nacionalidad.addEventListener('change', pintarNacionalidad);
  pintarNacionalidad();
})();
