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

  // Alineaciones: la suma de la pareja (años o puntos) al elegir a cada jugador/a. Al guardar lo comprueba el servidor.
  zona.querySelectorAll("[data-pareja]").forEach((pareja) => {
    const texto = pareja.querySelector(".ali-suma"), salida = texto?.querySelector("output");
    if (!salida) return;
    const minimo = Number(pareja.dataset.minimo);
    const sumar = () => {
      const valores = [...pareja.querySelectorAll("select")].map((s) => s.selectedOptions[0]?.dataset.valor);
      const completa = valores.every((v) => v !== undefined && v !== "");
      const suma = completa ? Math.round(valores.reduce((t, v) => t + Number(v), 0) * 100) / 100 : null;
      const corta = completa && minimo > 0 && suma < minimo;
      salida.textContent = completa ? suma.toLocaleString("es-ES") + (corta ? ` (mínimo ${minimo})` : "") : "—";
      texto.classList.toggle("is-mal", corta);
    };
    pareja.addEventListener("change", sumar);
    sumar();
  });
})();
