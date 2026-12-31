import { useEffect, useState } from "react";
import { assessmentsApi, routinesApi } from "../gymApi.js";
import { labelOf, meals as mealOptions, mealStatuses } from "../assessmentOptions.js";
import { formatDayLabel } from "../dates.js";

const mealTone = {
  Done: "bg-emerald-100 text-emerald-800 dark:bg-emerald-950/50 dark:text-emerald-300",
  Partial: "bg-amber-100 text-amber-800 dark:bg-amber-950/50 dark:text-amber-300",
  Skipped: "bg-rose-100 text-rose-700 dark:bg-rose-950/50 dark:text-rose-300",
};

// Cumplida = 1, a medias = 0,5, no = 0, sobre las comidas que marco.
const mealScore = { Done: 1, Partial: 0.5, Skipped: 0 };

const windows = [
  { days: 7, label: "7 dias" },
  { days: 30, label: "30 dias" },
  { days: 90, label: "90 dias" },
];

function formatKg(value) {
  return value == null ? "—" : Number(value).toLocaleString("es-CO", { maximumFractionDigits: 2 });
}

function formatSet(set) {
  return `${set.weightKg != null ? `${formatKg(set.weightKg)} kg` : "—"} × ${set.reps ?? "—"}`;
}

function minutesBetween(start, end) {
  const minutes = Math.round((new Date(end) - new Date(start)) / 60000);
  return minutes > 0 ? `${minutes} min` : null;
}

/**
 * "Seguimiento": lo que el socio hizo de verdad, dia por dia, para el entrenador — cada serie con su
 * peso y repeticiones y si aviso dolor, y lo que marco de su dieta.
 *
 * La adherencia dice cuantas series de las mandadas se hicieron; esto dice con cuanto peso, y si la
 * dieta se sigue — lo que hace falta para decidir si subir la carga o cambiar el plan. Debajo, por
 * ejercicio, el mejor peso y la evolucion del maximo de cada dia. Las comidas solo llegan si el socio
 * autorizo compartirlas.
 */
export default function MemberTrainingLog({ member }) {
  const [days, setDays] = useState(30);
  const [state, setState] = useState({ loading: true, error: "", log: null, meals: null });
  const memberId = member?.memberId;

  useEffect(() => {
    if (!memberId) return undefined;

    let cancelled = false;
    setState((current) => ({ ...current, loading: true, error: "" }));
    Promise.all([routinesApi.log(memberId, days), assessmentsApi.meals(memberId, days)]).then(([logResult, mealsResult]) => {
      if (cancelled) return;
      setState(
        logResult.ok
          ? { loading: false, error: "", log: logResult.data, meals: mealsResult.ok ? mealsResult.data : null }
          : { loading: false, error: logResult.message || "No se pudo cargar el registro.", log: null, meals: null },
      );
    });

    return () => {
      cancelled = true;
    };
  }, [memberId, days]);

  if (!member) {
    return null;
  }

  const log = state.log;
  const sessions = log?.sessions || [];
  const mealLogs = state.meals?.logs || [];
  const progression = (log?.progression || []).filter((item) => item.bestWeightKg != null);
  const painCount = sessions.reduce(
    (count, session) => count + session.exercises.filter((exercise) => exercise.pain).length,
    0,
  );
  const dietPercent = mealLogs.length
    ? Math.round((mealLogs.reduce((sum, item) => sum + (mealScore[item.status] ?? 0), 0) / mealLogs.length) * 100)
    : null;

  // Un dia aparece si entreno o si marco alguna comida.
  const sessionByDate = Object.fromEntries(sessions.map((session) => [session.date, session]));
  const mealsByDate = mealLogs.reduce((map, item) => ({ ...map, [item.date]: [...(map[item.date] || []), item] }), {});
  const timeline = [...new Set([...Object.keys(sessionByDate), ...Object.keys(mealsByDate)])]
    .sort((a, b) => (a < b ? 1 : -1))
    .map((date) => ({ date, session: sessionByDate[date], meals: mealsByDate[date] || [] }));

  return (
    <section className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-lg font-bold">Seguimiento de {member.fullName}</h2>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Lo que hizo en cada serie (peso, repeticiones, dolor) y lo que marco de su dieta.
          </p>
          {state.meals && !state.meals.consentAt ? (
            <p className="mt-1 text-xs text-amber-700 dark:text-amber-300">
              Las comidas no se muestran: el socio no ha autorizado compartir sus datos de salud y habitos.
            </p>
          ) : null}
        </div>
        <div className="flex gap-1.5" role="group" aria-label="Periodo">
          {windows.map((option) => (
            <button
              key={option.days}
              type="button"
              onClick={() => setDays(option.days)}
              aria-pressed={days === option.days}
              className={`h-8 rounded-full border px-3 text-xs font-semibold transition ${
                days === option.days
                  ? "border-emerald-500 bg-emerald-500 text-white"
                  : "border-slate-300 text-slate-600 hover:border-slate-400 dark:border-slate-600 dark:text-slate-300"
              }`}
            >
              {option.label}
            </button>
          ))}
        </div>
      </div>

      {state.loading ? (
        <p className="mt-6 text-sm text-slate-500">Cargando entrenamientos...</p>
      ) : state.error ? (
        <p className="mt-6 rounded-xl bg-rose-50 px-4 py-3 text-sm text-rose-700 dark:bg-rose-950/40 dark:text-rose-300">
          {state.error}
        </p>
      ) : timeline.length === 0 ? (
        <p className="mt-6 text-sm text-slate-500 dark:text-slate-400">
          No registro entrenamientos ni comidas en los ultimos {days} dias.
        </p>
      ) : (
        <>
          <dl className="mt-5 grid grid-cols-2 gap-3 sm:grid-cols-4">
            <Stat label="Dias entrenados" value={sessions.length} />
            <Stat label="Ejercicios con peso" value={progression.length} />
            <Stat
              label="Avisos de dolor"
              value={painCount}
              tone={painCount > 0 ? "text-rose-600 dark:text-rose-400" : undefined}
            />
            <Stat
              label="Dieta cumplida"
              value={dietPercent == null ? "—" : `${dietPercent}%`}
              tone={dietPercent != null && dietPercent < 60 ? "text-amber-600 dark:text-amber-400" : undefined}
            />
          </dl>

          {progression.length > 0 ? (
            <div className="mt-6">
              <h3 className="text-sm font-bold uppercase tracking-wide text-slate-500">Progresion por ejercicio</h3>
              <ul className="mt-2 divide-y divide-slate-100 rounded-xl border border-slate-100 dark:divide-slate-800 dark:border-slate-800">
                {progression.map((item) => {
                  const points = item.points.filter((point) => point.maxWeightKg != null);
                  const first = points[0];
                  const last = points[points.length - 1];
                  const delta = first && last ? last.maxWeightKg - first.maxWeightKg : 0;
                  return (
                    <li key={item.exerciseId} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3">
                      <div className="min-w-0">
                        <p className="truncate text-sm font-semibold">{item.exerciseName}</p>
                        <p className="text-xs text-slate-500 dark:text-slate-400">
                          {points.map((point) => `${formatKg(point.maxWeightKg)}`).join(" → ")} kg
                        </p>
                      </div>
                      <div className="text-right">
                        <p className="text-sm font-bold">Mejor: {formatKg(item.bestWeightKg)} kg</p>
                        {points.length > 1 ? (
                          <p
                            className={`text-xs font-semibold ${
                              delta > 0
                                ? "text-emerald-600 dark:text-emerald-400"
                                : delta < 0
                                  ? "text-rose-600 dark:text-rose-400"
                                  : "text-slate-500"
                            }`}
                          >
                            {delta > 0 ? "+" : ""}
                            {formatKg(delta)} kg en el periodo
                          </p>
                        ) : null}
                      </div>
                    </li>
                  );
                })}
              </ul>
            </div>
          ) : null}

          <div className="mt-6 space-y-4">
            <h3 className="text-sm font-bold uppercase tracking-wide text-slate-500">Dia por dia</h3>
            {timeline.map(({ date, session, meals }) => (
              <article key={date} className="rounded-xl border border-slate-100 dark:border-slate-800">
                <header className="flex flex-wrap items-center justify-between gap-2 border-b border-slate-100 px-4 py-2.5 dark:border-slate-800">
                  <p className="text-sm font-bold first-letter:uppercase">{formatDayLabel(date)}</p>
                  <p className="text-xs text-slate-500">
                    {session ? minutesBetween(session.startedAt, session.endedAt) || "" : "Sin entrenamiento"}
                  </p>
                </header>
                {meals.length > 0 ? (
                  <div className="flex flex-wrap gap-2 border-b border-slate-100 px-4 py-2.5 dark:border-slate-800">
                    {mealOptions.map(([key, label]) => {
                      const item = meals.find((meal) => meal.meal === key);
                      if (!item) return null;
                      return (
                        <span
                          key={key}
                          title={item.note || undefined}
                          className={`rounded-full px-2.5 py-1 text-xs font-semibold ${mealTone[item.status] || ""}`}
                        >
                          {label}: {labelOf(mealStatuses, item.status)}
                          {item.note ? ` · ${item.note}` : ""}
                        </span>
                      );
                    })}
                  </div>
                ) : null}
                {session ? (
                  <div className="overflow-x-auto">
                    <table className="min-w-full text-sm">
                      <thead className="text-left text-[11px] font-semibold uppercase text-slate-500">
                        <tr>
                          <th className="px-4 py-2">Ejercicio</th>
                          <th className="px-4 py-2">Indicado</th>
                          <th className="px-4 py-2">Hecho (kg × reps)</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                        {session.exercises.map((exercise) => (
                          <tr key={exercise.routineExerciseId}>
                            <td className="px-4 py-2.5 font-semibold">
                              {exercise.exerciseName}
                              {exercise.pain ? (
                                <span className="ml-2 rounded-full bg-rose-100 px-2 py-0.5 text-[11px] font-bold text-rose-700 dark:bg-rose-950/50 dark:text-rose-300">
                                  Dolor
                                </span>
                              ) : null}
                            </td>
                            <td className="whitespace-nowrap px-4 py-2.5 text-slate-600 dark:text-slate-300">
                              {exercise.prescribedSets} × {exercise.prescribedReps}
                              {exercise.targetWeightKg != null ? ` · ${formatKg(exercise.targetWeightKg)} kg` : ""}
                            </td>
                            <td className="px-4 py-2.5 text-slate-700 dark:text-slate-200">
                              {exercise.sets.map(formatSet).join(" · ")}
                              {exercise.sets.length < exercise.prescribedSets ? (
                                <span className="ml-2 text-xs text-amber-600 dark:text-amber-400">
                                  ({exercise.sets.length} de {exercise.prescribedSets})
                                </span>
                              ) : null}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                ) : null}
              </article>
            ))}
          </div>
        </>
      )}
    </section>
  );
}

function Stat({ label, value, tone }) {
  return (
    <div className="rounded-xl bg-slate-50 px-4 py-3 dark:bg-slate-800/60">
      <dt className="text-xs font-semibold text-slate-500 dark:text-slate-400">{label}</dt>
      <dd className={`mt-1 text-2xl font-black ${tone || ""}`}>{value}</dd>
    </div>
  );
}
