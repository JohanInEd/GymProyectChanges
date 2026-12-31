import { useMemo, useState } from "react";
import { formatDayLabel } from "../dates.js";
import {
  filterByMuscleGroup,
  historyDays,
  muscleGroupCounts,
  totalExercises,
} from "../exerciseHistory.js";

/**
 * Colores por grupo muscular. Sirven a la vez para la pastilla del filtro y para el punto de cada
 * ejercicio, de modo que al elegir "Pecho" el ojo encuentre las mismas filas rosas en la lista.
 *
 * Se quedan aqui, y no en un modulo compartido, porque hoy los usa una sola pantalla. Cuando la
 * biblioteca de ejercicios quiera los mismos colores, este mapa es lo que hay que mover.
 */
const muscleGroupStyles = {
  Pecho: { dot: "bg-rose-500", chip: "border-rose-400 bg-rose-50 text-rose-700 dark:bg-rose-950/50 dark:text-rose-300" },
  Espalda: { dot: "bg-sky-500", chip: "border-sky-400 bg-sky-50 text-sky-700 dark:bg-sky-950/50 dark:text-sky-300" },
  Pierna: { dot: "bg-violet-500", chip: "border-violet-400 bg-violet-50 text-violet-700 dark:bg-violet-950/50 dark:text-violet-300" },
  Hombro: { dot: "bg-amber-500", chip: "border-amber-400 bg-amber-50 text-amber-700 dark:bg-amber-950/50 dark:text-amber-300" },
  Biceps: { dot: "bg-emerald-500", chip: "border-emerald-400 bg-emerald-50 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300" },
  Triceps: { dot: "bg-teal-500", chip: "border-teal-400 bg-teal-50 text-teal-700 dark:bg-teal-950/50 dark:text-teal-300" },
  Core: { dot: "bg-fuchsia-500", chip: "border-fuchsia-400 bg-fuchsia-50 text-fuchsia-700 dark:bg-fuchsia-950/50 dark:text-fuchsia-300" },
  Gluteo: { dot: "bg-orange-500", chip: "border-orange-400 bg-orange-50 text-orange-700 dark:bg-orange-950/50 dark:text-orange-300" },
  FullBody: { dot: "bg-slate-500", chip: "border-slate-400 bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200" },
};

const fallbackStyle = {
  dot: "bg-slate-400",
  chip: "border-slate-400 bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-200",
};

const styleFor = (group) => muscleGroupStyles[group] || fallbackStyle;

/** Cuantos dias se muestran antes de pedir "ver mas". */
const pageSize = 5;

/**
 * El historial de ejercicios, con filtro por parte del cuerpo.
 *
 * Deliberadamente **sin imagenes de los ejercicios**, a diferencia de la rutina de hoy. Cada
 * miniatura es una descarga autenticada aparte (ver `ExerciseMedia`), y noventa dias de historial
 * son cientos: el socio pagaria varios megas de datos del movil por decorar una lista que se lee
 * igual de bien con el nombre y un punto de color.
 */
export default function ClientExerciseHistory({ routines }) {
  const [group, setGroup] = useState(null);
  const [visibleDays, setVisibleDays] = useState(pageSize);

  const days = useMemo(() => historyDays(routines), [routines]);
  const groups = useMemo(() => muscleGroupCounts(days), [days]);
  const filtered = useMemo(() => filterByMuscleGroup(days, group), [days, group]);

  const chooseGroup = (next) => {
    setGroup(next);
    // Volver al principio al cambiar de filtro: dejar "ver mas" abierto de un filtro anterior hace
    // que el nuevo parezca tener mas dias de los que tiene.
    setVisibleDays(pageSize);
  };

  if (days.length === 0) {
    return (
      <section className="mt-5 rounded-2xl border border-dashed border-slate-300 bg-white p-6 text-center dark:border-slate-700 dark:bg-slate-900">
        <p className="font-bold">Historial de ejercicios</p>
        <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">
          Todavia no tienes entrenamientos anteriores. Aqui apareceran los ejercicios que te asignen,
          y podras filtrarlos por parte del cuerpo.
        </p>
      </section>
    );
  }

  const shown = filtered.slice(0, visibleDays);

  return (
    <section className="mt-5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 className="text-lg font-bold sm:text-xl">Historial de ejercicios</h2>
        <p className="text-sm text-slate-500 dark:text-slate-400">
          {totalExercises(days)} ejercicios · {days.length} {days.length === 1 ? "dia" : "dias"}
        </p>
      </div>
      <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
        Lo que tu entrenador te asigno en dias anteriores.
      </p>

      <div className="mt-4 flex flex-wrap gap-2" role="group" aria-label="Filtrar por parte del cuerpo">
        <FilterChip isActive={group === null} onClick={() => chooseGroup(null)}>
          Todos <span className="opacity-60">({totalExercises(days)})</span>
        </FilterChip>
        {groups.map(({ group: name, count }) => (
          <FilterChip
            key={name}
            isActive={group === name}
            activeClassName={styleFor(name).chip}
            onClick={() => chooseGroup(name)}
          >
            <span aria-hidden="true" className={`mr-1.5 inline-block h-2 w-2 rounded-full ${styleFor(name).dot}`} />
            {name} <span className="opacity-60">({count})</span>
          </FilterChip>
        ))}
      </div>

      {filtered.length === 0 ? (
        <p className="mt-5 rounded-xl bg-slate-50 px-4 py-6 text-center text-sm text-slate-500 dark:bg-slate-800/60 dark:text-slate-400">
          No entrenaste {group} en este periodo.
        </p>
      ) : (
        <ol className="mt-5 space-y-5">
          {shown.map(({ day, items }) => (
            <li key={day}>
              <div className="flex items-baseline justify-between gap-2">
                <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
                  {formatDayLabel(day)}
                </p>
                <p className="text-xs text-slate-400">
                  {items.length} {items.length === 1 ? "ejercicio" : "ejercicios"}
                </p>
              </div>

              <ul className="mt-2 space-y-1.5">
                {items.map((item) => (
                  <li
                    key={item.id}
                    className="flex items-center gap-3 rounded-xl border border-slate-100 px-3 py-2.5 dark:border-slate-800"
                  >
                    <span
                      aria-hidden="true"
                      className={`h-2.5 w-2.5 shrink-0 rounded-full ${styleFor(item.primaryMuscleGroup).dot}`}
                    />
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-sm font-semibold">{item.exerciseName}</p>
                      <p className="truncate text-xs text-slate-500 dark:text-slate-400">
                        {item.primaryMuscleGroup ? `${item.primaryMuscleGroup} · ` : ""}
                        {item.sets} x {item.reps}
                      </p>
                    </div>
                  </li>
                ))}
              </ul>
            </li>
          ))}
        </ol>
      )}

      {filtered.length > visibleDays ? (
        <button
          type="button"
          onClick={() => setVisibleDays((current) => current + pageSize)}
          className="mt-4 w-full rounded-xl border border-slate-200 py-2.5 text-sm font-semibold text-slate-600 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
        >
          Ver mas dias ({filtered.length - visibleDays})
        </button>
      ) : null}
    </section>
  );
}

function FilterChip({ isActive, activeClassName, onClick, children }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={isActive}
      className={`rounded-full border px-3 py-1.5 text-xs font-bold transition ${
        isActive
          ? activeClassName || "border-slate-900 bg-slate-900 text-white dark:border-white dark:bg-white dark:text-slate-900"
          : "border-slate-200 text-slate-600 hover:border-slate-400 dark:border-slate-700 dark:text-slate-300 dark:hover:border-slate-500"
      }`}
    >
      {children}
    </button>
  );
}
