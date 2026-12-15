// Selección Española (requisito 16): una entrada por equipo (Absoluta · Menores · Veteranos).
//   logros: resultados de la temporada (medalla: oro · plata · bronce)
//   noticias: la primera sale en grande. Enlace: noticia?id={id} (antes noticia.asp?Idnoticia={id} en la web antigua)
// Fuente: noticias de www.padelfederacion.es (2026).
window.FEP_SELECCION = [
  {
    key: 'abs', nombre: 'Absoluta', lema: 'Doble campeona del mundo en Qatar',
    logros: [
      { medalla: 'oro', titulo: 'Campeones del mundo · masculino y femenino', evento: 'FIP World Cup · Qatar 2026' },
      { medalla: 'oro', titulo: 'Dos oros y una plata', evento: 'Juegos Mediterráneos · Taranto 2026' }
    ],
    noticias: [
      { id: 2976, fecha: '2026-11-09', img: 'assets/img/noticias/1208982169.jpg', titulo: 'Histórico doblete en Qatar' },
      { id: 2986, fecha: '2026-11-18', img: 'assets/img/noticias/8058683097.jpg', titulo: 'Javier Rodríguez Piris presenta al presidente del COE las dos Copas del Mundo' },
      { id: 2942, fecha: '2026-09-24', img: 'assets/img/noticias/9055280387.jpg', titulo: 'España ya tiene equipo para conquistar el FIP World Cup 2026' },
      { id: 2918, fecha: '2026-08-28', img: 'assets/img/noticias/6469236075.jpg', titulo: 'Doble oro y una plata en el histórico debut del pádel en los Juegos Mediterráneos' }
    ]
  },
  {
    key: 'men', nombre: 'Menores', lema: 'Campeona de Europa sin ceder un set',
    logros: [
      { medalla: 'oro', titulo: 'Campeones de Europa · masculino y femenino', evento: 'FIP Junior Euro Padel Cup · Oporto 2026' }
    ],
    noticias: [
      { id: 2893, fecha: '2026-07-06', img: 'assets/img/noticias/5648145377.jpg', titulo: 'España conquista Europa y reafirma el futuro del pádel nacional' },
      { id: 2901, fecha: '2026-07-14', img: 'assets/img/noticias/8111142814.jpg', titulo: 'Daniela Portilla, campeona de Europa con la Selección Española' },
      { id: 2888, fecha: '2026-07-02', img: 'assets/img/noticias/9306455314.jpg', titulo: 'España firma pleno de victorias y pasa a las semifinales del FIP Junior Euro Padel Cup' },
      { id: 2853, fecha: '2026-05-20', img: 'assets/img/noticias/3847074210.jpg', titulo: 'Convocatoria oficial de España para el Campeonato de Europa de Pádel de Menores' }
    ]
  },
  {
    key: 'vet', nombre: 'Veteranos', lema: 'Oro y plata en el Mundial de Buenos Aires',
    logros: [
      { medalla: 'oro', titulo: 'Campeonas del mundo · femenino', evento: 'FIP Senior World Cup · Buenos Aires 2026' },
      { medalla: 'plata', titulo: 'Subcampeones del mundo · masculino', evento: 'FIP Senior World Cup · Buenos Aires 2026' }
    ],
    noticias: [
      { id: 2937, fecha: '2026-09-19', img: 'assets/img/noticias/2499738395.jpg', titulo: 'España vuelve a tocar el cielo: ¡Campeonas del Mundo!' },
      { id: 2938, fecha: '2026-09-21', img: 'assets/img/noticias/5333387076.jpg', titulo: 'España, subcampeona del mundo tras una final inolvidable ante Argentina' },
      { id: 2933, fecha: '2026-09-15', img: 'assets/img/noticias/4025464713.jpg', titulo: 'España arranca con paso firme en el FIP Senior World Cup de Buenos Aires' },
      { id: 2910, fecha: '2026-08-11', img: 'assets/img/noticias/5048291862.jpg', titulo: 'Convocatoria de lujo para el FIP Senior World Cup 2026 de Buenos Aires' }
    ]
  }
];
