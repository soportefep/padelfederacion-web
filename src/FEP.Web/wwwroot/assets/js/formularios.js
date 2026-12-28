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

  // Veteranos y menores: solo las categorías en las que caben los años de nacimiento escritos y, en veteranos, que tiene el
  // torneo para el género de las dos licencias. Al enviar lo comprueba el servidor.
  zona.querySelectorAll("[data-categorias-edad]").forEach((bloque) => {
    const lista = bloque.querySelector("select"), aviso = bloque.querySelector("[data-categorias-aviso]");
    const form = bloque.closest("form"), porFechas = aviso.textContent;
    const fechas = [...form.querySelectorAll("input[type=date]")], licencias = [...form.querySelectorAll("[data-licencia]:not([data-tecnico])")];
    const filtrar = () => {
      const anios = fechas.map((f) => Number(f.value.slice(0, 4))).filter((a) => a > 1900);
      const generos = licencias.map((l) => l.dataset.genero).filter(Boolean);
      const genero = generos.length < 2 ? "" : generos[0] === generos[1] ? generos[0] : "X";   // hasta tener los dos, no se sabe
      let quedan = 0, delGenero = 0;
      [...lista.options].forEach((o) => {
        if (!o.value) return;
        const rangos = o.dataset.rangos.split(" ").map((r) => r.split(":")).filter(([g]) => !genero || g === genero);
        const cabe = rangos.some(([, min, max]) => anios.every((a) => (!min || a >= Number(min)) && (!max || a <= Number(max))));
        if (rangos.length) delGenero++;
        o.hidden = o.disabled = !cabe;
        if (cabe) quedan++;
      });
      if (lista.selectedOptions[0]?.disabled) lista.value = "";
      aviso.textContent = delGenero ? porFechas : `Este torneo no tiene ninguna categoría ${{ M: "masculina", F: "femenina" }[genero] ?? "mixta"}.`;
      aviso.hidden = quedan > 0;
    };
    fechas.forEach((f) => f.addEventListener("change", filtrar));
    form.addEventListener("licencia-leida", filtrar);
    addEventListener("pageshow", filtrar);
    filtrar();
  });

  // Inscripción de parejas: de quién es la licencia que se acaba de escribir. Si no responde, el formulario sigue igual.
  zona.querySelectorAll("form[data-nombres]").forEach((form) => {
    form.querySelectorAll("[data-licencia]").forEach((campo) => {
      const salida = document.getElementById(campo.dataset.licencia);
      if (!salida) return;
      let ultima = "";
      const buscar = async () => {
        const licencia = campo.value.trim();
        if (licencia === ultima) return;
        ultima = licencia;
        salida.textContent = "";
        const leida = (genero) => { campo.dataset.genero = genero ?? ""; form.dispatchEvent(new Event("licencia-leida")); };
        leida();
        if (!/^[1-9][0-9]{0,8}$/.test(licencia)) return;
        try {
          const r = await fetch(`${form.dataset.nombres}&licencia=${licencia}&tecnico=${"tecnico" in campo.dataset}`);
          const d = r.status === 200 ? await r.json() : null;
          if (!d || licencia !== ultima) return;   // mientras respondía se ha escrito otra
          salida.textContent = d.texto;
          salida.classList.toggle("is-mal", !d.bien);
          leida(d.genero);
        } catch { /* sin nombre: al enviar se comprueba todo */ }
      };
      campo.addEventListener("change", buscar);
      addEventListener("pageshow", buscar);
    });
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
