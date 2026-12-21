/* Ficha de una federación (Federacion.cshtml): en el gráfico de categorías, casillas para elegir categorías y ver su
   suma de licencias y su porcentaje del total. Sin JavaScript el gráfico se ve igual, sin casillas. */
(function () {
  "use strict";
  var fig = document.querySelector(".fd-cats");
  if (!fig) return;
  var total = parseInt(fig.getAttribute("data-total"), 10) || 0;
  var checks = Array.prototype.slice.call(fig.querySelectorAll(".fd-cat-check"));
  var suma = fig.querySelector(".fd-cats-suma");
  // Con punto de miles también en las de cuatro cifras (Intl no lo pone en «4700»), como el resto de la página.
  function num(n) { return String(n).replace(/\B(?=(\d{3})+(?!\d))/g, "."); }
  var pct = new Intl.NumberFormat("es-ES", { maximumFractionDigits: 1 });

  function nombre(c) {
    return c.closest("label").querySelector(".fd-cat-nombre").firstChild.textContent.trim();
  }

  function actualizar() {
    var marcadas = checks.filter(function (c) { return c.checked; });
    checks.forEach(function (c) { c.closest("li").classList.toggle("fd-cat-on", c.checked); });
    if (!marcadas.length) {
      suma.innerHTML = "Ninguna categoría marcada.";
      return;
    }
    var n = marcadas.reduce(function (s, c) { return s + (parseInt(c.value, 10) || 0); }, 0);
    var p = total ? pct.format(n * 100 / total) + " %" : "0 %";
    suma.textContent = "";
    var b = document.createElement("b");
    b.textContent = num(n) + " licencias";
    suma.append("Suma de " + (marcadas.length === checks.length ? "todas las categorías" : marcadas.map(nombre).join(", ")) + ": ", b, " (" + p + " del total)");
  }

  checks.forEach(function (c) { c.hidden = false; c.addEventListener("change", actualizar); });
  fig.querySelectorAll("[data-grupo]").forEach(function (b) {
    if (b.tagName !== "BUTTON") return;
    b.addEventListener("click", function () {
      var g = b.getAttribute("data-grupo");
      checks.forEach(function (c) {
        c.checked = g === "todas" || (g !== "ninguna" && c.getAttribute("data-grupo") === g);
      });
      actualizar();
    });
  });
  fig.querySelectorAll("[hidden]").forEach(function (el) { if (!el.classList.contains("fd-cat-check")) el.hidden = false; });
  fig.classList.add("fd-cats-js");
  actualizar();
})();
