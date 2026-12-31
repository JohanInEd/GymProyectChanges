export default {
  darkMode: "class",
  future: {
    relativeContentPathsByDefault: true,
  },
  content: ["./index.html", "./src/**/*.{js,jsx}"],
  theme: {
    extend: {
      keyframes: {
        float: {
          "0%, 100%": { transform: "translate(0, 0) scale(1)" },
          "50%": { transform: "translate(10px, -22px) scale(1.05)" },
        },
        "float-slow": {
          "0%, 100%": { transform: "translate(0, 0) scale(1)" },
          "50%": { transform: "translate(-16px, 18px) scale(1.08)" },
        },
        "pop-in": {
          "0%": { opacity: "0", transform: "translateY(8px) scale(0.97)" },
          "100%": { opacity: "1", transform: "translateY(0) scale(1)" },
        },
        // Un balanceo leve del icono de las tarjetas de metricas mientras el mouse esta encima.
        // Los valores son pequenos (2px y 4 grados) a proposito: se busca que el icono parezca
        // vivo, no que salte. Vuelve a 0% al terminar: la clase se aplica con group-hover, y si
        // el ultimo fotograma dejara el icono desplazado, al salir el mouse pegaria un salto seco
        // al quitarse la animacion. Cerrando en reposo, entra y sale sin cortes.
        "icon-nudge": {
          "0%, 100%": { transform: "translateY(0) rotate(0deg)" },
          "50%": { transform: "translateY(-2px) rotate(-4deg)" },
        },
        // La entrada escalonada de las tarjetas del filtro por grupo muscular.
        "tile-in": {
          "0%": { opacity: "0", transform: "translateY(10px) scale(0.96)" },
          "100%": { opacity: "1", transform: "translateY(0) scale(1)" },
        },
        // El barrido del filtro por grupo muscular: una franja fina que recorre el recorte del
        // cuerpo mientras el mouse esta encima. Empieza y acaba fuera del marco (y transparente)
        // para que no aparezca ni desaparezca a media altura.
        "lens-scan": {
          "0%": { transform: "translateY(-100%)", opacity: "0" },
          "18%": { opacity: "1" },
          "82%": { opacity: "1" },
          "100%": { transform: "translateY(340%)", opacity: "0" },
        },
        // El latido del foco verde detras del musculo elegido. Muy contenido a proposito: son diez
        // tarjetas en fila y cualquier cosa mas marcada convertiria el filtro en un semaforo.
        "lens-pulse": {
          "0%, 100%": { opacity: "0.6", transform: "scale(1)" },
          "50%": { opacity: "1", transform: "scale(1.06)" },
        },
        "bell-ring": {
          "0%, 78%, 100%": { transform: "rotate(0deg)" },
          "80%": { transform: "rotate(13deg)" },
          "83%": { transform: "rotate(-11deg)" },
          "86%": { transform: "rotate(9deg)" },
          "89%": { transform: "rotate(-6deg)" },
          "92%": { transform: "rotate(3deg)" },
          "95%": { transform: "rotate(-1deg)" },
        },
      },
      animation: {
        float: "float 9s ease-in-out infinite",
        "float-slow": "float-slow 14s ease-in-out infinite",
        "pop-in": "pop-in 260ms ease-out both",
        "bell-ring": "bell-ring 4.5s ease-in-out infinite",
        "icon-nudge": "icon-nudge 1.4s ease-in-out infinite",
        // `backwards` y no `both`: con `both` el ultimo fotograma se queda fijado con prioridad de
        // animacion y anularia para siempre el `hover:-translate-y-0.5` de la tarjeta.
        "tile-in": "tile-in 320ms ease-out backwards",
        "lens-scan": "lens-scan 2.6s ease-in-out infinite",
        "lens-pulse": "lens-pulse 3.2s ease-in-out infinite",
      },
    },
  },
  plugins: [],
};
