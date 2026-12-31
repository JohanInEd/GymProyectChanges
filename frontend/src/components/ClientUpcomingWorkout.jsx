import { useEffect, useState } from "react";
import ExerciseMedia from "./ExerciseMedia.jsx";
import { addDaysIso, formatDayLabel } from "../dates.js";
import { formatWeight, loadWeightUnit, onWeightUnitChange } from "../weightUnits.js";

/**
 * El proximo dia con entrenamiento despues de `today`, con sus ejercicios: los sin fecha (de todos los
 * dias de su rutina) y los de ese dia en concreto, de todas las rutinas que lo incluyen. Null si no hay
 * ninguno en lo que mando el servidor (una semana, `RoutineRules.UpcomingDays`).
 */
export function nextWorkout(routines, today) {
  const day = (routines || [])
    .flatMap((routine) => routine.days || [])
    .filter((date) => date > today)
    .sort()[0];

  if (!day) {
    return null;
  }

  const dayRoutines = routines.filter((routine) => (routine.days || []).includes(day));
  return {
    day,
    names: [...new Set(dayRoutines.map((routine) => routine.name?.trim()).filter(Boolean))],
    items: dayRoutines.flatMap((routine) =>
      (routine.exercises || []).filter((item) => !item.date || item.date === day),
    ),
  };
}

/**
 * "Proximo entrenamiento": lo que el entrenador le asigno para el siguiente dia que entrena. Antes una
 * rutina de manana no le aparecia hasta manana, y en un dia de descanso la app le decia que no tenia
 * rutina asignada.
 *
 * Solo lectura — no hay series que marcar, y el servidor rechaza guardar las de un dia que no es hoy.
 * Con entrenamiento hoy va debajo y plegada, para no empujar lo de hoy; en un dia de descanso
 * (`restDay`) ocupa el lugar de la rutina y va abierta.
 */
export default function ClientUpcomingWorkout({ routines, today, restDay = false }) {
  const [open, setOpen] = useState(restDay);
  const [unit, setUnit] = useState(loadWeightUnit);
  useEffect(() => onWeightUnitChange(setUnit), []);

  const next = nextWorkout(routines, today);
  if (!next) {
    return null;
  }

  const isTomorrow = next.day === addDaysIso(today, 1);
  const dayLabel = formatDayLabel(next.day);
  const headline = restDay
    ? `Tu proximo entrenamiento es ${isTomorrow ? "manana" : `el ${dayLabel}`}`
    : isTomorrow
      ? `Manana · ${dayLabel}`
      : dayLabel;
  const count = `${next.items.length} ${next.items.length === 1 ? "ejercicio" : "ejercicios"}`;

  return (
    <section className="mt-5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <button
        type="button"
        onClick={() => setOpen((current) => !current)}
        aria-expanded={open}
        className="flex w-full items-start justify-between gap-3 text-left"
      >
        <div className="min-w-0">
          <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
            {restDay ? "Hoy es dia de descanso" : "Proximo entrenamiento"}
          </p>
          <p className="mt-1 text-lg font-bold first-letter:uppercase">{headline}</p>
          <p className="mt-0.5 truncate text-sm text-slate-500 dark:text-slate-400">
            {[...next.names, count].join(" · ")}
          </p>
        </div>
        <svg
          viewBox="0 0 20 20"
          aria-hidden="true"
          className={`mt-1 h-5 w-5 shrink-0 text-slate-400 transition-transform ${open ? "rotate-180" : ""}`}
          fill="none"
          stroke="currentColor"
          strokeWidth="2"
        >
          <path d="m5 8 5 5 5-5" strokeLinecap="round" strokeLinejoin="round" />
        </svg>
      </button>

      {open ? (
        <>
          <ul className="mt-4 space-y-2">
            {next.items.map((item) => (
              <li
                key={item.id}
                className="flex items-center gap-3 rounded-xl border border-slate-100 p-2.5 dark:border-slate-800"
              >
                <ExerciseMedia
                  url={item.imageUrl}
                  alt={item.exerciseName}
                  emptyLabel="—"
                  className="h-11 w-11 shrink-0 rounded-lg object-cover"
                />
                <div className="min-w-0 flex-1">
                  <p className="truncate text-sm font-semibold">{item.exerciseName}</p>
                  <p className="text-xs text-slate-500 dark:text-slate-400">
                    {item.sets} series x {item.reps}
                    {item.targetWeightKg ? ` · ${formatWeight(item.targetWeightKg, unit)} sugerido` : ""}
                  </p>
                </div>
              </li>
            ))}
          </ul>
          <p className="mt-3 text-xs text-slate-500 dark:text-slate-400">
            Podras marcar las series ese dia.
          </p>
        </>
      ) : null}
    </section>
  );
}
