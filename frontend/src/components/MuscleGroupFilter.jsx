import {
  MUSCLE_GROUP_LABELS,
  MuscleGroupIcon,
  muscleGroupMuscleLabels,
} from "./MuscleMap.jsx";
import pechoImage from "../assets/pecho.png";
import espaldaImage from "../assets/espalda.png";
import piernaImage from "../assets/pierna.png";
import hombroImage from "../assets/hombro.png";
import bicepsImage from "../assets/biceps.png";
import tricepsImage from "../assets/triceps.png";
import coreImage from "../assets/core.png";
import gluteoImage from "../assets/gluteo.png";
import cuerpoCompletoImage from "../assets/cuerpo-completo.png";

// Los iconos hexagonales de cada grupo. "Todos" no tiene uno propio y sigue usando el cuerpo entero
// de `MuscleMap`, que para el es justamente el mensaje.
const GROUP_IMAGES = {
  Pecho: pechoImage,
  Espalda: espaldaImage,
  Pierna: piernaImage,
  Hombro: hombroImage,
  Biceps: bicepsImage,
  Triceps: tricepsImage,
  Core: coreImage,
  Gluteo: gluteoImage,
  FullBody: cuerpoCompletoImage,
};

/**
 * El filtro por grupo muscular, dibujado.
 *
 * Sustituye al desplegable "Todos los grupos". La diferencia no es decorativa: quien filtra una
 * biblioteca de ejercicios esta pensando en una zona del cuerpo, no en una palabra de una lista, y
 * un desplegable obliga a abrirlo para saber siquiera que grupos hay. Aqui los nueve estan a la
 * vista, cada uno con la zona pintada sobre el mismo cuerpo.
 *
 * Cuatro decisiones que conviene no deshacer:
 *
 * - **Cada grupo lleva su icono hexagonal** (`GROUP_IMAGES`, en `src/assets`). Antes el dibujo
 *   salia de `MuscleMap`, pero a este tamano varios recortes no se entendian sin leer la etiqueta.
 *   "Todos" sigue usando `MuscleMap` porque no tiene icono propio.
 * - **Cada tarjeta es un primer plano, no un monigote entero.** Nueve cuerpos completos en fila se
 *   parecian demasiado: a este tamano la unica diferencia entre "Pecho" y "Core" eran cuatro
 *   pixeles de color en el mismo sitio de la misma figura, y habia que leer la etiqueta para
 *   distinguirlos. `focusViewBox` recorta cada uno sobre su zona, con el trozo de silueta que hace
 *   falta para ubicarla. La unica que sigue entera es "Todos", porque ahi el cuerpo completo *es*
 *   el mensaje.
 * - **El contador de cada grupo ignora el propio filtro de grupo** y respeta los demas. Si contara
 *   con el filtro puesto, al elegir "Pierna" los otros ocho caerian a cero y el control dejaria de
 *   decir lo unico util que dice: que hay en la biblioteca.
 * - **Un grupo sin ejercicios se atenua pero sigue pulsable.** El cero es informacion — "no tengo
 *   nada de espalda" — y desactivar el boton la esconderia detras de un control muerto.
 */
export default function MuscleGroupFilter({
  value,
  onChange,
  counts = {},
  allLabel = "Todos",
  className = "",
}) {
  const options = ["Todos", ...Object.keys(MUSCLE_GROUP_LABELS)];
  const selectedMuscles = value === "Todos" ? [] : muscleGroupMuscleLabels(value);

  return (
    <div className={className}>
      <div className="mb-2.5 flex items-baseline justify-between gap-3">
        <span className="text-[11px] font-bold uppercase tracking-[0.18em] text-slate-400 dark:text-slate-500">
          Zona del cuerpo
        </span>
        {value !== "Todos" ? (
          <button
            type="button"
            onClick={() => onChange("Todos")}
            className="text-[11px] font-semibold text-emerald-600 hover:underline dark:text-emerald-400"
          >
            Quitar filtro
          </button>
        ) : null}
      </div>

      {/* Rejilla fluida en vez de `flex-wrap`: las tarjetas reparten el ancho disponible en partes
          iguales, asi que la fila queda cuadrada en cualquier pantalla y no deja un hueco raro a la
          derecha cuando caben nueve y media. `auto-fit` y no `auto-fill`: con `auto-fill` la rejilla
          reserva la columna vacia que sobra y las diez tarjetas se quedan cortas, con un hueco de
          una tarjeta al final de la fila. */}
      <div
        role="group"
        aria-label="Filtrar por grupo muscular"
        className="grid grid-cols-[repeat(auto-fit,minmax(84px,1fr))] gap-2.5"
      >
        {options.map((group, index) => {
          const isAll = group === "Todos";
          const label = isAll ? allLabel : MUSCLE_GROUP_LABELS[group];
          const muscles = muscleGroupMuscleLabels(group);
          const count = counts[group] ?? 0;
          const isActive = value === group;

          return (
            <button
              key={group}
              type="button"
              onClick={() => onChange(group)}
              aria-pressed={isActive}
              title={muscles.length > 0 ? `${label}: ${muscles.join(", ")}` : label}
              // Las diez entran en cascada, no de golpe. El retraso es corto (toda la fila esta
              // dentro de medio segundo) porque es un control, no una presentacion.
              style={{ animationDelay: `${index * 35}ms` }}
              className={`group relative flex animate-tile-in flex-col rounded-2xl border p-1.5 transition duration-300 hover:-translate-y-0.5 focus:outline-none focus-visible:ring-2 focus-visible:ring-emerald-500/70 ${
                isActive
                  ? "border-emerald-500/70 bg-gradient-to-b from-emerald-50 to-white shadow-[0_12px_30px_-14px_rgba(16,185,129,0.85)] dark:from-emerald-500/15 dark:to-slate-950"
                  : "border-slate-200 bg-white hover:border-emerald-400/60 hover:shadow-lg dark:border-slate-800 dark:bg-slate-950/60 dark:hover:border-emerald-500/40"
              } ${count === 0 ? "opacity-60" : ""}`}
            >
              {/* La "ventana": el recorte anatomico. Todo lo que se mueve vive dentro de ella y no
                  en la tarjeta, para que el borde nunca se salga de su sitio. */}
              <span className="relative block aspect-[5/4] w-full overflow-hidden rounded-xl bg-gradient-to-b from-white to-slate-100 dark:from-slate-900 dark:to-slate-950">
                <span className="muscle-lens-grid pointer-events-none absolute inset-0" />
                <span
                  className={`muscle-lens-spot pointer-events-none absolute inset-0 transition-opacity duration-300 ${
                    isActive
                      ? "animate-lens-pulse opacity-100"
                      : "opacity-0 group-hover:opacity-100"
                  }`}
                />
                <span
                  className="absolute inset-0 flex items-center justify-center p-1 transition-transform duration-500 ease-out group-hover:scale-[1.12]"
                >
                  {GROUP_IMAGES[group] ? (
                    <img
                      src={GROUP_IMAGES[group]}
                      alt={label}
                      className={`h-full w-full object-contain transition-all duration-300 ${
                        isActive
                          ? "opacity-100 drop-shadow-[0_0_8px_rgba(6,182,212,0.65)]"
                          : "opacity-85 group-hover:opacity-100 group-hover:drop-shadow-[0_0_6px_rgba(6,182,212,0.45)]"
                      }`}
                    />
                  ) : (
                    <MuscleGroupIcon group={group} muted={!isActive} className="h-full w-full" />
                  )}
                </span>
                {/* La linea de barrido: recorre el recorte mientras el mouse esta encima. Es el
                    guino de "escaner" que hace que la fila se sienta viva sin mover nada de sitio. */}
                <span className="pointer-events-none absolute inset-x-0 top-0 h-6 -translate-y-full bg-gradient-to-b from-transparent via-emerald-400/30 to-transparent group-hover:animate-lens-scan" />
                <span
                  className={`absolute right-1 top-1 rounded-md px-1.5 text-[10px] font-bold leading-[1.15rem] backdrop-blur-sm transition ${
                    isActive
                      ? "bg-emerald-500 text-white shadow-[0_0_12px_rgba(16,185,129,0.7)]"
                      : "bg-white/70 text-slate-500 dark:bg-slate-950/70 dark:text-slate-400"
                  }`}
                >
                  {count}
                </span>
              </span>

              <span className="flex flex-1 items-center justify-center px-0.5 pt-1.5">
                <span
                  className={`text-center text-[11px] font-bold uppercase leading-tight tracking-[0.06em] transition-colors ${
                    isActive
                      ? "text-emerald-600 dark:text-emerald-300"
                      : "text-slate-500 group-hover:text-slate-700 dark:text-slate-400 dark:group-hover:text-slate-200"
                  }`}
                >
                  {label}
                </span>
              </span>

              {/* El subrayado que crece: dice cual esta elegido incluso si el color del borde se
                  pierde contra el fondo de la tarjeta en pantallas malas. */}
              <span
                className={`mx-auto mt-1 block h-0.5 rounded-full bg-gradient-to-r from-emerald-400 to-teal-400 transition-all duration-300 ${
                  isActive ? "w-8" : "w-0 group-hover:w-5"
                }`}
              />
            </button>
          );
        })}
      </div>

      {/* Los musculos del grupo elegido, escritos. En cada tarjeta no caben sin volverlas una
          columna de texto, y aqui responden la pregunta que deja el dibujo: como se llama eso. */}
      {selectedMuscles.length > 0 ? (
        <ul className="mt-3 flex flex-wrap items-center gap-1.5">
          {selectedMuscles.map((muscle) => (
            <li
              key={muscle}
              className="rounded-full border border-emerald-500/25 bg-emerald-500/10 px-2 py-0.5 text-[11px] font-semibold text-emerald-700 dark:text-emerald-300"
            >
              {muscle}
            </li>
          ))}
        </ul>
      ) : null}
    </div>
  );
}
