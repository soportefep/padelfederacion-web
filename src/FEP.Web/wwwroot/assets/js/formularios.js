// Formularios: ver u ocultar la clave y no enviar dos veces. Sin JavaScript, los formularios funcionan igual.
(() => {
  const zona = document.querySelector('.fm');
  if (!zona) return;

  zona.querySelectorAll('input[type=password]').forEach((campo) => {
    const caja = document.createElement('span');
    caja.className = 'fm-clave';
    campo.before(caja);
    const boton = document.createElement('button');
    boton.type = 'button';
    const pintar = () => {
      const visible = campo.type === 'text';
      boton.textContent = visible ? 'Ocultar' : 'Ver';
      boton.setAttribute('aria-label', visible ? 'Ocultar la clave' : 'Ver la clave');
    };
    boton.addEventListener('click', () => { campo.type = campo.type === 'text' ? 'password' : 'text'; pintar(); });
    caja.append(campo, boton);
    pintar();
    campo.form?.addEventListener('submit', () => { campo.type = 'password'; pintar(); });   // que el navegador la guarde como clave
  });

  // Los botones vuelven solos a los 8 segundos: hay envíos que descargan un PDF y dejan la misma página abierta.
  zona.querySelectorAll('form[method=post]').forEach((form) => {
    const soltar = () => form.querySelectorAll('button[data-enviando]').forEach((b) => { b.disabled = false; delete b.dataset.enviando; });
    form.addEventListener('submit', (e) => {
      if (e.defaultPrevented) return;
      setTimeout(() => form.querySelectorAll('button[type=submit]:not([disabled])').forEach((b) => { b.dataset.enviando = ''; b.disabled = true; }));
      setTimeout(soltar, 8000);
    });
    addEventListener('pageshow', soltar);
  });
})();
