import { useId } from "react";
import pechoImage from "../assets/pecho.png";

/**
 * El mapa corporal: que musculos trabaja un ejercicio, de frente y de espalda.
 *
 * Es un SVG dibujado con datos, no una imagen. Se hizo asi y no con fotos por tres razones que
 * pesaban mas que el realismo de una ilustracion:
 *
 * - **Ya existe el dato.** Cada ficha lleva sus musculos (o los de su grupo, resueltos en el
 *   servidor por MuscleRules), asi que los 39 del catalogo tienen mapa desde el primer dia sin que
 *   nadie suba un solo archivo.
 * - **No pesa nada ni se puede perder.** No hay bytes en Postgres, ni endpoint autenticado, ni
 *   respaldo que mantener — y ninguna licencia de nadie.
 * - **Sigue el tema.** Los colores salen de la paleta de la aplicacion, asi que en modo oscuro no
 *   aparece un recuadro blanco, que es justo lo que haria un PNG.
 *
 * La silueta es esquematica: no pretende ser una lamina de anatomia, tiene que leerse a 120 pixeles
 * en un telefono, entre serie y serie. Pero sus formas si son curvas y afiladas — se rehizo el
 * 11 de agosto de 2026, cuando el filtro de la biblioteca empezo a ensenar primeros planos de cada
 * zona (ver `focusViewBox`). Con cajas de esquinas redondeadas el cuerpo entero se leia bien, y
 * ampliado dos veces y media se veia lo que era: rectangulos. Lo que aguanta el zoom son curvas.
 *
 * El lienzo es 242 x 400 y el eje del cuerpo es x = 121. Los musculos pares se dibujan una vez y se
 * reflejan a mano con x' = 242 - x, asi que un retoque en el lado izquierdo hay que copiarlo al
 * derecho: no hay `transform` que lo haga solo, porque cada musculo es un unico trazo.
 */

/** Los nombres del enum Muscle del backend, tal y como viajan en el JSON. */
const FRONT = {
  Pectoral:
    "M 119 105 C 107 104 96 107 90 113 C 85 118 87 133 94 141 C 102 149 114 148 119 141 Z M 123 105 C 135 104 146 107 152 113 C 157 118 155 133 148 141 C 140 149 128 148 123 141 Z",
  Abdominal:
    "M 106 152 C 106 150 136 150 136 152 C 137 170 136 189 133 203 C 132 209 110 209 109 203 C 106 189 105 170 106 152 Z",
  Oblicuo:
    "M 101 155 C 97 170 97 188 101 202 C 94 202 89 195 88 187 C 86 173 89 160 93 154 Z M 141 155 C 145 170 145 188 141 202 C 148 202 153 195 154 187 C 156 173 153 160 149 154 Z",
  DeltoidesAnterior:
    "M 90 101 C 79 105 72 115 71 127 C 70 136 79 140 85 135 C 89 130 90 114 90 101 Z M 152 101 C 163 105 170 115 171 127 C 172 136 163 140 157 135 C 153 130 152 114 152 101 Z",
  DeltoidesLateral:
    "M 71 127 C 65 132 63 143 64 153 C 68 157 76 154 78 147 C 80 140 79 132 78 128 Z M 171 127 C 177 132 179 143 178 153 C 174 157 166 154 164 147 C 162 140 163 132 164 128 Z",
  Biceps:
    "M 77 139 C 80 145 83 157 81 169 C 79 178 70 179 67 169 C 65 157 68 145 74 140 Z M 165 139 C 162 145 159 157 161 169 C 163 178 172 179 175 169 C 177 157 174 145 168 140 Z",
  Antebrazo:
    "M 75 188 C 78 199 79 216 77 231 C 75 238 66 239 64 231 C 63 216 64 199 68 188 Z M 167 188 C 164 199 163 216 165 231 C 167 238 176 239 178 231 C 179 216 178 199 174 188 Z",
  Cuadriceps:
    "M 110 228 C 114 239 115 260 112 280 C 110 294 97 294 94 280 C 90 260 90 239 96 228 Z M 132 228 C 128 239 127 260 130 280 C 132 294 145 294 148 280 C 152 260 152 239 146 228 Z",
  Aductor:
    "M 114 226 C 111 241 111 259 114 271 C 118 274 124 274 128 271 C 131 259 131 241 128 226 Z",
  Gemelo:
    "M 109 318 C 112 327 113 341 112 353 C 111 361 105 363 101 357 C 98 346 98 330 101 318 Z M 133 318 C 130 327 129 341 130 353 C 131 361 137 363 141 357 C 144 346 144 330 141 318 Z"
};

const BACK = {
  Trapecio:
    "M 121 88 C 134 88 146 94 155 103 C 147 114 138 126 130 138 C 124 142 118 142 112 138 C 104 126 95 114 87 103 C 96 94 108 88 121 88 Z",
  Dorsal:
    "M 101 124 C 93 137 89 154 89 172 C 97 180 108 184 118 184 L 118 142 C 112 134 107 129 101 124 Z M 141 124 C 149 137 153 154 153 172 C 145 180 134 184 124 184 L 124 142 C 130 134 135 129 141 124 Z",
  Lumbar:
    "M 105 188 C 103 198 103 208 105 216 C 112 220 130 220 137 216 C 139 208 139 198 137 188 C 128 192 114 192 105 188 Z",
  DeltoidesPosterior:
    "M 90 101 C 79 105 72 115 71 127 C 70 136 79 140 85 135 C 89 130 90 114 90 101 Z M 152 101 C 163 105 170 115 171 127 C 172 136 163 140 157 135 C 153 130 152 114 152 101 Z",
  Triceps:
    "M 74 136 C 78 143 81 155 79 168 C 77 177 68 178 65 169 C 63 157 65 144 70 136 Z M 168 136 C 164 143 161 155 163 168 C 165 177 174 178 177 169 C 179 157 177 144 172 136 Z",
  Gluteo:
    "M 121 216 C 110 216 100 220 96 229 C 92 240 97 253 107 257 C 115 260 119 252 121 246 C 123 252 127 260 135 257 C 145 253 150 240 146 229 C 142 220 132 216 121 216 Z",
  Isquiotibial:
    "M 96 250 C 92 262 92 282 96 298 C 100 308 111 308 113 298 C 116 280 115 262 111 250 C 106 254 101 254 96 250 Z M 146 250 C 150 262 150 282 146 298 C 142 308 131 308 129 298 C 126 280 127 262 131 250 C 136 254 141 254 146 250 Z",
  Gemelo:
    "M 109 308 C 113 320 114 336 112 350 C 111 360 104 362 100 354 C 96 340 96 320 100 308 Z M 133 308 C 129 320 128 336 130 350 C 131 360 138 362 142 354 C 146 340 146 320 142 308 Z"
};

/** Etiquetas en espanol para la leyenda y el texto alternativo. */
const LABELS = {
  Pectoral: "Pectoral",
  Abdominal: "Abdominales",
  Oblicuo: "Oblicuos",
  DeltoidesAnterior: "Deltoides anterior",
  DeltoidesLateral: "Deltoides lateral",
  DeltoidesPosterior: "Deltoides posterior",
  Biceps: "Biceps",
  Triceps: "Triceps",
  Antebrazo: "Antebrazo",
  Trapecio: "Trapecio",
  Dorsal: "Dorsal",
  Lumbar: "Lumbar",
  Gluteo: "Gluteos",
  Cuadriceps: "Cuadriceps",
  Isquiotibial: "Isquiotibiales",
  Aductor: "Aductores",
  Gemelo: "Gemelos"
};

/** Los nueve grupos gruesos, con el nombre que ve el usuario. */
export const MUSCLE_GROUP_LABELS = {
  Pecho: "Pecho",
  Espalda: "Espalda",
  Pierna: "Pierna",
  Hombro: "Hombro",
  Biceps: "Biceps",
  Triceps: "Triceps",
  Core: "Core",
  Gluteo: "Gluteo",
  FullBody: "Cuerpo completo",
};

/**
 * Los musculos que dibuja cada grupo.
 *
 * 🔴 Es el espejo exacto de `MuscleRules.DefaultsFor` en el backend y tiene que seguir siendolo. Esa
 * es la lista que el servidor resuelve para un ejercicio que no declara musculos — o sea, para el
 * 100% de los que existen hoy. Si las dos se separan, el icono del filtro promete una zona y la
 * ficha del ejercicio pinta otra, que es peor que no dibujar nada.
 */
export const MUSCLE_GROUP_MUSCLES = {
  Pecho: ["Pectoral"],
  Espalda: ["Dorsal", "Trapecio"],
  Pierna: ["Cuadriceps", "Isquiotibial", "Gemelo"],
  Hombro: ["DeltoidesAnterior", "DeltoidesLateral", "DeltoidesPosterior"],
  Biceps: ["Biceps"],
  Triceps: ["Triceps"],
  Core: ["Abdominal", "Oblicuo"],
  Gluteo: ["Gluteo"],
  // Cuerpo completo no pinta el cuerpo entero: seria una mancha de un solo color. Se marcan las
  // cadenas grandes, igual que hace el backend.
  FullBody: ["Pectoral", "Dorsal", "Cuadriceps", "Gluteo", "Abdominal"],
};

/** Los musculos de un grupo, ya en espanol, para leyendas y tooltips. */
export function muscleGroupMuscleLabels(group) {
  return (MUSCLE_GROUP_MUSCLES[group] ?? []).map((muscle) => LABELS[muscle] ?? muscle);
}

/** El cuerpo entero, recortado al contorno de la figura. Es el encuadre de "Todos". */
const FULL_BODY_VIEW_BOX = "55 28 132 370";

/**
 * Los topes del encuadre cercano, en unidades del dibujo (el cuerpo entero mide 140 x 350).
 * 150 de alto es algo mas de un tercio del cuerpo: se acerca hasta unas dos veces y media y se
 * sigue viendo de que parte se trata.
 */
const MIN_FOCUS_WIDTH = 120;
const MIN_FOCUS_HEIGHT = 150;
const MIN_FOCUS_ASPECT = 0.75;
const MAX_FOCUS_ASPECT = 1.35;

/**
 * Los limites de un trazo, leidos del propio `d`.
 *
 * Se calculan aqui y no a mano en una tabla de cajas porque una tabla se separa de los trazos en
 * cuanto alguien mueve un musculo un pixel, y el sintoma seria un encuadre que corta justo por la
 * mitad de la zona que venia a ensenar. Leyendo el trazo, mover el dibujo mueve el encuadre solo.
 *
 * Entiende `M`/`L`/`H`/`V`/`C`/`S`/`Q`/`T`/`A`/`Z`, absolutos y relativos, que es de sobra para lo
 * que hay en FRONT y BACK. Mide tambien los puntos de control de las curvas, no solo sus extremos:
 * una curva nunca sale de la envolvente de sus puntos, asi que el encuadre puede quedar un pelo
 * holgado pero jamas corta el musculo por la mitad, que es el unico error que se notaria.
 */
function pathBounds(d) {
  const tokens = d.match(/[a-z]|-?\d*\.?\d+/gi) ?? [];
  let x = 0;
  let y = 0;
  let startX = 0;
  let startY = 0;
  let command = "";
  let i = 0;
  const box = { minX: Infinity, minY: Infinity, maxX: -Infinity, maxY: -Infinity };

  const mark = (px, py) => {
    box.minX = Math.min(box.minX, px);
    box.maxX = Math.max(box.maxX, px);
    box.minY = Math.min(box.minY, py);
    box.maxY = Math.max(box.maxY, py);
  };

  while (i < tokens.length) {
    if (/[a-z]/i.test(tokens[i])) {
      command = tokens[i++];
    }

    // Un comando relativo parte del punto actual; uno absoluto, del origen. Se lee antes de mover
    // el lapiz porque los puntos de control de una curva van todos respecto al mismo punto.
    const relative = command === command.toLowerCase();
    const baseX = relative ? x : 0;
    const baseY = relative ? y : 0;
    const next = () => Number(tokens[i++]);

    switch (command.toUpperCase()) {
      case "M":
        x = baseX + next();
        y = baseY + next();
        startX = x;
        startY = y;
        mark(x, y);
        // Las parejas que siguen a un `M` son lineas, no mas `M`.
        command = relative ? "l" : "L";
        break;
      case "L":
        x = baseX + next();
        y = baseY + next();
        mark(x, y);
        break;
      case "H":
        x = baseX + next();
        mark(x, y);
        break;
      case "V":
        y = baseY + next();
        mark(x, y);
        break;
      case "C":
        mark(baseX + next(), baseY + next());
        mark(baseX + next(), baseY + next());
        x = baseX + next();
        y = baseY + next();
        mark(x, y);
        break;
      case "S":
      case "Q":
        mark(baseX + next(), baseY + next());
        x = baseX + next();
        y = baseY + next();
        mark(x, y);
        break;
      case "T":
        x = baseX + next();
        y = baseY + next();
        mark(x, y);
        break;
      case "A":
        // Los dos radios, la rotacion y las dos banderas no mueven el lapiz.
        i += 5;
        x = baseX + next();
        y = baseY + next();
        mark(x, y);
        break;
      case "Z":
        x = startX;
        y = startY;
        break;
      default:
        // Un comando que no se entiende: se descarta el token para no quedarse en bucle.
        i += 1;
        break;
    }
  }

  return box;
}

/** Los trazos no cambian nunca, asi que sus limites se miden una sola vez por sesion. */
const boundsCache = new Map();

function boundsOf(d) {
  let box = boundsCache.get(d);
  if (!box) {
    box = pathBounds(d);
    boundsCache.set(d, box);
  }
  return box;
}

/**
 * El encuadre cerrado sobre los musculos que se marcan: un primer plano de la zona, no el monigote
 * entero con una mancha diminuta encima.
 *
 * Nueve figuras completas puestas en fila se parecen demasiado entre si — a 48 pixeles la diferencia
 * entre "Pecho" y "Core" son cuatro pixeles de color en el mismo sitio del mismo cuerpo. Acercando,
 * cada control ensena una silueta distinta y se distinguen de un vistazo, sin leer la etiqueta.
 *
 * Dos topes, y los dos se pusieron mirando el resultado, no de entrada:
 *
 * - **Un tamano minimo de recorte** (`MIN_*`). Ajustado al musculo y nada mas, el pectoral salia
 *   como un cuadrilatero verde flotando sobre un trozo de gris: se veia perfectamente la zona y no
 *   se entendia que era un cuerpo. Con el minimo entra siempre una referencia — la cabeza, los
 *   hombros o la cadera — que es lo que convierte una mancha en "el pecho".
 * - **La proporcion, entre 0,75 y 1,35.** Los brazos dan una franja muy apaisada y las piernas una
 *   tira muy estrecha; sin el tope una de las dos quedaria como una linea dentro del marco.
 *
 * El recorte nunca deforma el dibujo: solo crece, y siempre alrededor del centro de la zona.
 */
export function focusViewBox(muscles, paths) {
  let box = null;
  muscles.forEach((muscle) => {
    const d = paths[muscle];
    if (!d) {
      return;
    }
    const muscleBox = boundsOf(d);
    box = box
      ? {
          minX: Math.min(box.minX, muscleBox.minX),
          minY: Math.min(box.minY, muscleBox.minY),
          maxX: Math.max(box.maxX, muscleBox.maxX),
          maxY: Math.max(box.maxY, muscleBox.maxY),
        }
      : muscleBox;
  });

  // Sin musculos que enmarcar (el "Todos" del filtro) el encuadre correcto es el cuerpo entero:
  // ahi el mensaje es justamente que no se recorta nada.
  if (!box) {
    return FULL_BODY_VIEW_BOX;
  }

  let width = box.maxX - box.minX;
  let height = box.maxY - box.minY;
  const margin = Math.max(width, height) * 0.35 + 8;
  let x = box.minX - margin;
  let y = box.minY - margin;
  width += margin * 2;
  height += margin * 2;

  const grow = (size, minimum) => Math.max(size, minimum);
  const nextWidth = grow(width, MIN_FOCUS_WIDTH);
  const nextHeight = grow(height, MIN_FOCUS_HEIGHT);
  x -= (nextWidth - width) / 2;
  y -= (nextHeight - height) / 2;
  width = nextWidth;
  height = nextHeight;

  const aspect = width / height;
  if (aspect > MAX_FOCUS_ASPECT) {
    const target = width / MAX_FOCUS_ASPECT;
    y -= (target - height) / 2;
    height = target;
  } else if (aspect < MIN_FOCUS_ASPECT) {
    const target = height * MIN_FOCUS_ASPECT;
    x -= (target - width) / 2;
    width = target;
  }

  return [x, y, width, height].map((value) => Math.round(value * 10) / 10).join(" ");
}

/**
 * La silueta sobre la que se pintan los musculos. Un solo trazo neutro: el cuerpo es el fondo y lo
 * que tiene que saltar a la vista es el color, no el contorno.
 */
function Silhouette() {
  return (
    // slate-300 y no slate-200 en claro: en el filtro la figura va sobre una ventana casi blanca y
    // con el tono anterior el cuerpo desaparecia, dejando el musculo flotando sobre nada.
    <g className="fill-slate-300 dark:fill-slate-700">
      <ellipse cx="121" cy="60" rx="20" ry="24" />
      {/* Tronco: cuello, hombros, la cintura estrechandose y la cadera. */}
      <path d="M 121 84 C 112 84 107 86 107 92 C 107 97 104 99 96 102 C 88 105 80 111 77 119 C 73 131 75 145 79 161 C 83 177 85 192 86 208 C 87 216 90 222 97 224 L 145 224 C 152 222 155 216 156 208 C 157 192 159 177 163 161 C 167 145 169 131 165 119 C 162 111 154 105 146 102 C 138 99 135 97 135 92 C 135 86 130 84 121 84 Z" />
      {/* Brazos: caen algo separados del tronco para que el hueco marque donde acaba el torso. */}
      <path d="M 79 108 C 69 112 64 121 63 133 C 62 147 64 161 67 173 C 69 183 69 191 68 201 C 67 215 65 229 64 241 C 63 249 67 253 73 253 C 79 253 81 249 81 241 C 82 227 83 213 84 199 C 85 187 86 175 87 163 C 88 147 89 129 89 116 C 87 110 83 107 79 108 Z" />
      <path d="M 163 108 C 173 112 178 121 179 133 C 180 147 178 161 175 173 C 173 183 173 191 174 201 C 175 215 177 229 178 241 C 179 249 175 253 169 253 C 163 253 161 249 161 241 C 160 227 159 213 158 199 C 157 187 156 175 155 163 C 154 147 153 129 153 116 C 155 110 159 107 163 108 Z" />
      {/* Piernas: muslo, rodilla y pantorrilla en un solo trazo por lado. */}
      <path d="M 94 218 C 87 218 85 226 86 238 C 88 256 91 274 94 292 C 96 302 97 308 98 316 C 99 328 101 342 103 354 C 104 366 105 376 105 384 C 105 389 112 389 113 384 C 115 368 117 350 117 332 C 118 308 119 282 119 256 C 119 242 119 230 119 218 Z" />
      <path d="M 148 218 C 155 218 157 226 156 238 C 154 256 151 274 148 292 C 146 302 145 308 144 316 C 143 328 141 342 139 354 C 138 366 137 376 137 384 C 137 389 130 389 129 384 C 127 368 125 350 125 332 C 124 308 123 282 123 256 C 123 242 123 230 123 218 Z" />
    </g>
  );
}

/**
 * El relleno de un musculo: un degradado en diagonal en lugar de un color plano.
 *
 * Emerald es el color de la marca y el que ya significa "esto es lo tuyo" en el resto de la
 * aplicacion; el degradado solo le pone volumen, que es lo que hace que una forma organica parezca
 * un musculo y no una silueta recortada con tijeras.
 *
 * El id tiene que ser unico en toda la pagina: en el filtro hay diez mapas a la vez y con un id fijo
 * los diez apuntarian al primero que se monte, asi que al desmontarse ese los otros nueve se
 * quedarian sin relleno.
 */
function MuscleGradient({ id }) {
  return (
    <defs>
      <linearGradient id={id} x1="0.15" y1="0" x2="0.85" y2="1">
        <stop offset="0%" stopColor="#6ee7b7" />
        <stop offset="55%" stopColor="#10b981" />
        <stop offset="100%" stopColor="#047857" />
      </linearGradient>
    </defs>
  );
}

/** Los atributos comunes de un musculo pintado: el relleno y el borde que redondea las uniones. */
function musclePaint(gradientId) {
  return {
    fill: `url(#${gradientId})`,
    stroke: "#34d399",
    strokeWidth: 2,
    strokeLinejoin: "round",
  };
}

function Figure({ paths, primary, secondary, title }) {
  const gradientId = `muscle-fill-${useId()}`;

  return (
    <figure className="flex min-w-0 flex-1 flex-col items-center">
      <svg
        viewBox="0 0 242 400"
        role="img"
        aria-label={title}
        className="h-auto w-full max-w-[130px]"
      >
        <MuscleGradient id={gradientId} />
        <Silhouette />
        {Object.entries(paths).map(([muscle, d]) => {
          const isPrimary = primary.includes(muscle);
          const isSecondary = !isPrimary && secondary.includes(muscle);
          if (!isPrimary && !isSecondary) {
            return null;
          }

          return (
            <path
              key={muscle}
              d={d}
              {...musclePaint(gradientId)}
              // El secundario es el mismo verde al 42%: una escala de intensidad se entiende sin
              // leyenda, y dos colores distintos habrian pedido una.
              opacity={isPrimary ? 1 : 0.42}
            >
              <title>{`${LABELS[muscle] ?? muscle}${isPrimary ? "" : " (secundario)"}`}</title>
            </path>
          );
        })}
      </svg>
      <figcaption className="mt-1 text-[10px] font-semibold uppercase tracking-[0.12em] text-slate-400 dark:text-slate-500">
        {title}
      </figcaption>
    </figure>
  );
}

/**
 * El mismo cuerpo, pero en primer plano sobre la zona que trabaja el grupo. Sirve para que un
 * control diga con un dibujo la zona que trabaja, en lugar de solo nombrarla.
 *
 * El encuadre lo calcula `focusViewBox` a partir de los propios trazos, asi que aqui no hay ninguna
 * tabla de recortes que mantener: se ve de cerca el pectoral, el dorsal o el cuadriceps, con el
 * trozo de silueta que hace falta alrededor para saber que parte del cuerpo es.
 *
 * @param {string}  group  Clave de MUSCLE_GROUP_MUSCLES. Una desconocida (por ejemplo "Todos")
 *                         dibuja el cuerpo entero sin nada marcado, que es justo lo que significa.
 * @param {boolean} muted  Baja la intensidad del color sin apagarlo: el dibujo tiene que seguir
 *                         leyendose cuando el grupo no esta seleccionado, porque su trabajo es
 *                         ensenar la zona, no indicar el estado.
 */
export function MuscleGroupIcon({ group, muted = false, className = "" }) {
  if (group === "Pecho") {
    return (
      <img
        src={pechoImage}
        alt="Pecho"
        className={`h-full w-full object-contain ${
          muted ? "opacity-75" : "opacity-100 drop-shadow-[0_0_8px_rgba(6,182,212,0.65)]"
        } ${className}`}
      />
    );
  }

  const muscles = MUSCLE_GROUP_MUSCLES[group] ?? [];
  const front = muscles.filter((muscle) => FRONT[muscle]);
  const back = muscles.filter((muscle) => BACK[muscle]);

  // Se ensena la cara que muestra mas musculos del grupo. El triceps y el gluteo solo existen por
  // detras: con la vista de frente fija esos dos iconos saldrian en blanco.
  const showBack = back.length > front.length;
  const paths = showBack ? BACK : FRONT;
  const marked = showBack ? back : front;

  const gradientId = `muscle-fill-${useId()}`;

  return (
    <svg
      viewBox={focusViewBox(marked, paths)}
      role="presentation"
      focusable="false"
      className={className}
    >
      <MuscleGradient id={gradientId} />
      <Silhouette />
      {marked.map((muscle) => (
        <path
          key={muscle}
          d={paths[muscle]}
          {...musclePaint(gradientId)}
          // El halo separa el musculo de la silueta ahora que se ve de cerca: a este tamano el
          // color plano se confundia con el cuerpo, sobre todo en modo oscuro.
          className={`transition-opacity duration-300 [filter:drop-shadow(0_0_5px_rgba(16,185,129,0.5))] ${
            muted ? "opacity-75" : "opacity-100"
          }`}
        />
      ))}
    </svg>
  );
}

/**
 * @param {string[]} primary   Nombres del enum Muscle, ya resueltos por el servidor.
 * @param {string[]} secondary Los que ayudan; se pintan mas suaves.
 * @param {boolean}  showLegend Nombra los musculos debajo. Se apaga en las fichas pequenas, donde
 *                              la lista ocuparia mas que el dibujo.
 */
export default function MuscleMap({ primary = [], secondary = [], showLegend = true, className = "" }) {
  // Sin datos no se pinta un monigote vacio: un cuerpo gris sin nada marcado parece un error de
  // carga, y no decir nada es mas honesto que decir "no trabaja ningun musculo".
  if (primary.length === 0 && secondary.length === 0) {
    return null;
  }

  return (
    <div className={className}>
      <div className="flex items-start justify-center gap-2">
        <Figure paths={FRONT} primary={primary} secondary={secondary} title="Frente" />
        <Figure paths={BACK} primary={primary} secondary={secondary} title="Espalda" />
      </div>

      {showLegend ? (
        <ul className="mt-2 flex flex-wrap justify-center gap-1">
          {primary.map((muscle) => (
            <li
              key={muscle}
              className="rounded-md bg-emerald-500/15 px-1.5 py-0.5 text-[11px] font-semibold text-emerald-700 dark:text-emerald-300"
            >
              {LABELS[muscle] ?? muscle}
            </li>
          ))}
          {secondary.map((muscle) => (
            <li
              key={muscle}
              className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[11px] font-medium text-slate-500 dark:bg-slate-800 dark:text-slate-400"
            >
              {LABELS[muscle] ?? muscle}
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
