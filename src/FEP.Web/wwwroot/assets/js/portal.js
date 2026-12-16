// Portal de atención al federado/a: cuenta de caracteres y botón que no envía dos veces. Sin JavaScript, el formulario funciona igual.
(() => {
  const form = document.querySelector('.pf-form');
  if (!form) return;

  const texto = form.querySelector('textarea');
  const cuenta = form.querySelector('.pf-cuenta');
  const pintar = () => { cuenta.textContent = `${texto.value.length.toLocaleString('es-ES')} / ${texto.maxLength.toLocaleString('es-ES')}`; };
  texto.addEventListener('input', pintar);
  cuenta.hidden = false;
  pintar();

  const boton = form.querySelector('button[type=submit]');
  const etiqueta = boton.textContent;
  form.addEventListener('submit', () => { boton.disabled = true; boton.textContent = 'Enviando…'; });
  addEventListener('pageshow', () => { boton.disabled = false; boton.textContent = etiqueta; });   // al volver atrás
})();
