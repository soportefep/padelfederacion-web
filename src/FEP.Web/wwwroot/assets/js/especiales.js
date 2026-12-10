// Especiales informativos de la Selección Española: mundiales y europeos (especiales.html).
// Un objeto por especial. Para publicar uno nuevo (p. ej. la FIP World Cup 2027), copia un bloque y cambia los datos.
//
//   slug         identificador de la dirección: especiales.html#<slug>
//   tipo         'mundial' o 'europeo'          equipo  'Absoluta' · 'Menores' · 'Veteranos' · 'Universitaria'
//   resultado    medallas: { medalla: 'oro' | 'plata' | 'bronce', texto }
//   datos        cifras destacadas: [cifra, texto]
//   trayectoria  una fase por línea, en orden. noticia = Id de la crónica en padelfederacion.es (opcional)
//   videos       { titulo, img, youtube: 'ID de 11 caracteres' }  → se reproduce dentro de la página
//                { titulo, img, url }                             → abre el vídeo o la noticia
//   entrevistas  { nombre, rol, titulo, img, url }  (o youtube: 'ID' si es una entrevista en vídeo)
//   noticias     resto de noticias del evento: { id, fecha, img, titulo }
window.FEP_ESPECIALES = [
  {
    slug: 'fip-world-cup-qatar-2026', tipo: 'mundial', equipo: 'Absoluta',
    nombre: 'FIP World Cup', edicion: 'Qatar 2026', sede: 'Doha (Qatar)', fechas: 'Noviembre 2026',
    img: 'assets/img/noticias/1208982169.jpg',
    lema: 'Doblete histórico: España, campeona del mundo en masculino y femenino',
    resultado: [
      { medalla: 'oro', texto: 'Campeones del mundo · masculino' },
      { medalla: 'oro', texto: 'Campeonas del mundo · femenino' }
    ],
    datos: [['2', 'Copas del Mundo'], ['16', 'Convocados'], ['45 M', 'Visualizaciones']],
    staff: 'Seleccionadores: Juanjo Gutiérrez (masculino) y Carolina Navarro (femenino)',
    trayectoria: [
      { fase: 'Prelista', fecha: '2026-09-16', texto: 'Doce jugadores y doce jugadoras forman la preselección española.', noticia: 2936, img: 'assets/img/noticias/1914167106.jpg' },
      { fase: 'Convocatoria', fecha: '2026-09-24', texto: 'Presentación en Madrid de los 16 jugadores y jugadoras que representarán a España.', noticia: 2942, img: 'assets/img/noticias/9055280387.jpg' },
      { fase: 'Debut', fecha: '2026-11-02', texto: 'Femenino 3-0 a Alemania · Masculino 3-0 a Suecia.', noticia: 2970, img: 'assets/img/noticias/5490079581.jpg' },
      { fase: 'Fase de grupos', fecha: '2026-11-03', texto: '3-0 a Gran Bretaña (femenino) y a Paraguay (masculino).', noticia: 2972, img: 'assets/img/noticias/7813413321.jpg' },
      { fase: 'Fase de grupos', fecha: '2026-11-04', texto: 'Doble 3-0 ante Brasil y Emiratos Árabes: pleno y a cuartos.', noticia: 2973, img: 'assets/img/noticias/8612394034.jpg' },
      { fase: 'Cuartos de final', fecha: '2026-11-05', texto: 'Las chicas ganan 3-0 a Suecia y las dos selecciones están entre las cuatro mejores del mundo.', noticia: 2974, img: 'assets/img/noticias/8553205192.jpg' },
      { fase: 'Semifinales', fecha: '2026-11-06', texto: 'Victorias ante Portugal y Francia: España jugará las dos finales.', noticia: 2975, img: 'assets/img/noticias/1265699088.jpg' },
      { fase: 'Final', fecha: '2026-11-09', texto: 'Doble victoria ante Argentina. España vuelve a lo más alto del pádel mundial.', noticia: 2976, img: 'assets/img/noticias/1208982169.jpg', final: true }
    ],
    videos: [
      { titulo: '«Road to Qatar»: la serie de cuatro episodios sobre el lado más humano de la Selección', img: 'assets/img/noticias/7572950065.jpg', url: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2957' },
      { titulo: 'La FEP rompe registros: 45 millones de visualizaciones durante el Mundial', img: 'assets/img/noticias/5083860099.jpg', url: 'https://www.padelfederacion.es/noticia.asp?Idnoticia=2980' }
    ],
    entrevistas: [],
    noticias: [
      { id: 2986, fecha: '2026-11-18', img: 'assets/img/noticias/8058683097.jpg', titulo: 'Javier Rodríguez Piris presenta al presidente del COE las dos Copas del Mundo' },
      { id: 2966, fecha: '2026-10-30', img: 'assets/img/noticias/4531247794.jpg', titulo: 'La Federación Española presenta su expedición para la FIP World Cup 2026 de Qatar' },
      { id: 2965, fecha: '2026-10-30', img: 'assets/img/noticias/8885129630.jpg', titulo: 'Javi Leal, convocado para el FIP World Cup 2026 de Qatar ante la baja médica de Alejandro Galán' }
    ]
  },
  {
    slug: 'fip-senior-world-cup-buenos-aires-2026', tipo: 'mundial', equipo: 'Veteranos',
    nombre: 'FIP Senior World Cup', edicion: 'Buenos Aires 2026', sede: 'Buenos Aires (Argentina)', fechas: '14–19 sep 2026',
    img: 'assets/img/noticias/2499738395.jpg',
    lema: 'Las veteranas, campeonas del mundo; los veteranos, plata en una final de cinco partidos',
    resultado: [
      { medalla: 'oro', texto: 'Campeonas del mundo · femenino' },
      { medalla: 'plata', texto: 'Subcampeones del mundo · masculino' }
    ],
    datos: [['3-0', 'Final femenina ante EE. UU.'], ['2-3', 'Final masculina ante Argentina']],
    trayectoria: [
      { fase: 'Convocatoria', fecha: '2026-08-11', texto: 'Una generación que ha escrito la historia del pádel español vuelve a vestir la camiseta de España.', noticia: 2910, img: 'assets/img/noticias/5048291862.jpg' },
      { fase: 'Debut', fecha: '2026-09-15', texto: 'Las dos selecciones debutan con sendos 5-0.', noticia: 2933, img: 'assets/img/noticias/4025464713.jpg' },
      { fase: 'Final femenina', fecha: '2026-09-19', texto: '3-0 a Estados Unidos: España, campeona del mundo.', noticia: 2937, img: 'assets/img/noticias/2499738395.jpg', final: true },
      { fase: 'Final masculina', fecha: '2026-09-21', texto: 'Plata tras llevar a Argentina al quinto partido (3-2).', noticia: 2938, img: 'assets/img/noticias/5333387076.jpg' }
    ],
    videos: [],
    entrevistas: [],
    noticias: []
  },
  {
    slug: 'fip-junior-euro-padel-cup-oporto-2026', tipo: 'europeo', equipo: 'Menores',
    nombre: 'FIP Junior Euro Padel Cup', edicion: 'Oporto 2026', sede: 'Oporto (Portugal)', fechas: '28 jun – 4 jul 2026',
    img: 'assets/img/noticias/5648145377.jpg',
    lema: 'Campeones y campeonas de Europa sin ceder un solo set',
    resultado: [
      { medalla: 'oro', texto: 'Campeones de Europa · masculino' },
      { medalla: 'oro', texto: 'Campeonas de Europa · femenino' }
    ],
    datos: [['2', 'Títulos europeos'], ['0', 'Sets cedidos']],
    trayectoria: [
      { fase: 'Convocatoria', fecha: '2026-05-20', texto: 'Seleccionadores, técnicos y jugadores convocados para Oporto.', noticia: 2853, img: 'assets/img/noticias/3847074210.jpg' },
      { fase: 'Fase final', fecha: '2026-06-30', texto: 'España, entre las ocho mejores selecciones europeas en las dos categorías.', noticia: 2887, img: 'assets/img/noticias/6693219840.jpg' },
      { fase: 'Fase de grupos', fecha: '2026-07-02', texto: 'Pleno de victorias. Semifinales ante Suecia (femenino) e Italia (masculino).', noticia: 2888, img: 'assets/img/noticias/9306455314.jpg' },
      { fase: 'Final', fecha: '2026-07-06', texto: 'Doble título europeo para la cantera española.', noticia: 2893, img: 'assets/img/noticias/5648145377.jpg', final: true }
    ],
    videos: [],
    entrevistas: [],
    noticias: [
      { id: 2901, fecha: '2026-07-14', img: 'assets/img/noticias/8111142814.jpg', titulo: 'Daniela Portilla, campeona de Europa con la Selección Española' }
    ]
  },
  {
    slug: 'fisu-mundial-universitario-malaga-2026', tipo: 'mundial', equipo: 'Universitaria',
    nombre: 'Mundial Universitario FISU', edicion: 'Málaga 2026', sede: 'Málaga', fechas: '7–11 jul 2026',
    img: 'assets/img/noticias/3149305045.jpg',
    lema: 'Cinco medallas en el primer Mundial Universitario de pádel de la historia',
    resultado: [
      { medalla: 'oro', texto: 'Dos oros' },
      { medalla: 'plata', texto: 'Una plata' },
      { medalla: 'bronce', texto: 'Dos bronces' }
    ],
    datos: [['5', 'Medallas'], ['1ª', 'Edición']],
    trayectoria: [
      { fase: 'Presentación', fecha: '2026-07-02', texto: 'La Universidad de Málaga presenta el primer Mundial Universitario de pádel.', noticia: 2889, img: 'assets/img/noticias/9846158683.jpg' },
      { fase: 'Convocatoria', fecha: '2026-07-08', texto: 'La Selección Española Universitaria, lista para competir en casa.', noticia: 2894, img: 'assets/img/noticias/5424436271.jpg' },
      { fase: 'Medallero', fecha: '2026-07-11', texto: 'Dos oros, una plata y dos bronces para España.', noticia: 2900, img: 'assets/img/noticias/3149305045.jpg', final: true }
    ],
    videos: [],
    entrevistas: [],
    noticias: []
  }
];
