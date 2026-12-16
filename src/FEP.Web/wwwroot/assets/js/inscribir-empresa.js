// Inscripción de empresas (inscribir-empresa): enseña solo la lista de la modalidad elegida, las filas que hacen falta
// (las rellenas y una más, o una pareja más), el justificante solo con transferencia y el importe con IVA. Sin JavaScript
// el formulario funciona igual, con todas las filas.
(() => {
  const form = document.querySelector('[data-empresa]');
  if (!form) return;
  const iva = Number(form.dataset.iva || 0.21);
  const euros = new Intl.NumberFormat('es-ES', { style: 'currency', currency: 'EUR' });
  const generos = [...form.querySelectorAll('[data-emp-genero]')];
  const pagos = [...form.querySelectorAll('[data-emp-pago]')];
  const listas = [...form.querySelectorAll('[data-emp-lista]')];
  const justificante = form.querySelector('[data-emp-justificante]');
  const total = form.querySelector('[data-emp-total]');
  const importe = form.querySelector('[data-emp-importe]');

  const rellena = (fila) => [...fila.querySelectorAll('input[name$=".Licencia"], input[name$=".Dni"], input[name$=".Nombre"]')].some((i) => i.value.trim());

  const pintar = () => {
    const g = generos.find((r) => r.checked)?.value;
    let unidades = 0;
    for (const lista of listas) {
      const activa = lista.dataset.empLista === g;
      lista.hidden = !activa;
      lista.querySelectorAll('input, select').forEach((c) => { c.disabled = !activa; });
      if (!activa) continue;
      const filas = [...lista.querySelectorAll('[data-emp-fila]')];
      const paso = g === 'F' ? 2 : 1;
      const ultima = filas.reduce((n, f, i) => (rellena(f) ? i : n), -1);
      const hasta = Math.min(filas.length, (Math.floor(ultima / paso) + 2) * paso);
      filas.forEach((f, i) => { f.hidden = i >= hasta; });
      const llenas = filas.filter(rellena).length;
      unidades = g === 'F' ? Math.ceil(llenas / 2) : llenas;
      const precio = Number(lista.dataset.empBase) + Number(lista.dataset.empUnidad) * unidades;
      if (total && importe) {
        importe.textContent = euros.format(Math.round(precio * (1 + iva) * 100) / 100);
        total.hidden = unidades === 0;
      }
    }
    if (!g && total) total.hidden = true;
    const transferencia = pagos.find((r) => r.checked)?.value === 'T';
    if (justificante) {
      justificante.hidden = !transferencia;
      const archivo = justificante.querySelector('input');
      if (archivo) archivo.required = transferencia;
    }
  };

  form.addEventListener('input', pintar);
  form.addEventListener('change', pintar);
  pintar();
})();
