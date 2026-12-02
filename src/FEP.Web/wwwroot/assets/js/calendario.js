// Próximas citas FEP (calendario tentativo): datos del bloque «Calendario FEP» de la portada (calendario por meses).
// Los eventos con cartel, cuenta atrás e inscripción de «Agenda FEP · Eventos» están en Pages/Index.cshtml.
// Fuente: Calendario oficial FEP 2026 y 2027 (www.padelfederacion.es/CalendarioFEP). Las citas ya terminadas
// se ocultan solas. Para añadir una, copia una línea y cambia los datos.
//   cat: abs (Absoluto) · men (Menores) · vet (Veteranos) · sil (Pádel en silla)
//   inicio / fin: AAAA-MM-DD · enlace: página del torneo o del calendario
//   inscInicio (opcional): apertura de la inscripción, AAAA-MM-DDTHH:MM:SS+01:00
//   cierre (opcional): «Fecha tope de inscripción» del torneo, mismo formato. Mientras esté abierta, la tarjeta del
//     calendario lleva «Inscripción abierta». Sin inscInicio, se entiende abierta hasta el cierre.
// Último año con calendario OFICIAL. Las pruebas de años posteriores salen marcadas como «calendario tentativo»
// (fechas y sedes provisionales, pendientes de aprobación). Cuando se apruebe el calendario de 2027, pon 2027 aquí.
window.FEP_CALENDARIO_OFICIAL_HASTA = 2026;

window.FEP_CALENDARIO = [
  { titulo: 'Cto. España Absoluto por Parejas en Silla', cat: 'sil', inicio: '2026-12-11', fin: '2026-12-13', sede: 'CDB Padel G24 · Arroyomolinos (Madrid)', enlace: 'https://www.padelfederacion.es/Torneos_Previo.asp?idtorneo=31320', cierre: '2026-12-02T12:00:00+01:00' },
  { titulo: 'XXI Cto. España Selecciones Autonómicas Absolutas', cat: 'abs', inicio: '2027-01-15', fin: '2027-01-17', sede: 'Sede por designar', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Open Nacional de pádel en silla · Enero', cat: 'sil', inicio: '2027-01-22', fin: '2027-01-24', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Circuito Nacional de Menores · Prueba 1', cat: 'men', inicio: '2027-02-05', fin: '2027-02-07', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Open Nacional de pádel en silla · Febrero', cat: 'sil', inicio: '2027-02-05', fin: '2027-02-07', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'XLIII Cto. España por Equipos de 1ª', cat: 'abs', inicio: '2027-02-12', fin: '2027-02-14', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Circuito Nacional de Veteranos por edades · Prueba 1', cat: 'vet', inicio: '2027-02-19', fin: '2027-02-21', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Cto. España por Equipos Cadete', cat: 'men', inicio: '2027-03-05', fin: '2027-03-07', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Cto. España por Equipos de 2ª', cat: 'abs', inicio: '2027-03-12', fin: '2027-03-14', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Circuito Nacional de Menores · Prueba 2', cat: 'men', inicio: '2027-03-19', fin: '2027-03-21', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'Circuito Nacional de Veteranos por edades · Prueba 2', cat: 'vet', inicio: '2027-04-02', fin: '2027-04-04', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
  { titulo: 'V Cto. España por Equipos por edades (+55 masc. · +50 fem.)', cat: 'vet', inicio: '2027-04-30', fin: '2027-05-02', sede: 'Sede en licitación', enlace: 'https://www.padelfederacion.es/CalendarioFEP' },
];
