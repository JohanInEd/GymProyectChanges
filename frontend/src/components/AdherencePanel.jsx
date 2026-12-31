import { useEffect, useMemo, useState } from "react";
import { routinesApi } from "../gymApi.js";
import { formatDate } from "../dates.js";

/**
 * Cuanto esta cumpliendo cada socio de lo que se le mando.
 *
 * Es la contrapartida de la pantalla del socio: alli marca sus series, aqui es donde el gimnasio las
 * ve. Sin esto el registro de entrenamiento existe en la base y es invisible para quien paga el
 * producto, que es justamente quien pregunta "?la estan siguiendo?".
 *
 * Pide sus propios datos en lugar de recibirlos por props: es una consulta de solo lectura con su
 * propia ventana de dias, y subirla a `App.jsx` obligaria a recargarla entera cada vez que cambia
 * cualquier otra cosa del estado global.
 */
export default function AdherencePanel({ trainerId, onlyMine }) {
  const [days, setDays] = useState(7);
  const [rows, setRows] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState(null);

  // El filtro no se decide aqui: es el mismo "Solo mis clientes" que ya gobierna el resto de la
  // pantalla, para que la tabla de arriba y la lista de abajo no puedan contar cosas distintas.
  const scopedTrainerId = onlyMine && trainerId ? trainerId : undefined;

  useEffect(() => {
    let cancelled = false;
    setLoading(true);

    routinesApi.adherence({ days, trainerId: scopedTrainerId }).then((result) => {
      if (cancelled) {
        return;
      }

      if (result.ok) {
        setRows(result.data || []);
        setError(null);
      } else {
        setError(result.message);
      }

      setLoading(false);
    });

    return () => {
      cancelled = true;
    };
  }, [days, scopedTrainerId]);

  const summary = useMemo(() => {
    if (rows.length === 0) {
      return { average: 0, missing: 0, total: 0 };
    }

    const total = rows.reduce((sum, row) => sum + row.adherencePercent, 0);

    return {
      average: Math.round(total / rows.length),
      // "Sin entrenar" es no haber marcado nada en toda la ventana. Es la cifra por la que se abre
      // esta pantalla, mas que el promedio.
      missing: rows.filter((row) => row.completedSets === 0).length,
      total: rows.length,
    };
  }, [rows]);

  return (
    <section className="mb-6 rounded-2xl border border-slate-200 bg-white p-5 shadow-sm dark:border-slate-700 dark:bg-slate-800">
      <div className="mb-4 flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="text-lg font-semibold text-slate-900 dark:text-slate-100">
            Cumplimiento de rutinas
          </h3>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Series marcadas por el socio frente a las que le asignaste.
          </p>
        </div>

        <div className="flex gap-1 rounded-lg bg-slate-100 p-1 dark:bg-slate-900">
          {[7, 30].map((option) => (
            <button
              key={option}
              type="button"
              onClick={() => setDays(option)}
              className={`rounded-md px-3 py-1.5 text-sm font-medium transition ${
                days === option
                  ? "bg-white text-slate-900 shadow-sm dark:bg-slate-700 dark:text-slate-100"
                  : "text-slate-600 hover:text-slate-900 dark:text-slate-400 dark:hover:text-slate-200"
              }`}
            >
              {option} dias
            </button>
          ))}
        </div>
      </div>

      {error ? (
        <p className="rounded-lg bg-rose-50 px-4 py-3 text-sm text-rose-700 dark:bg-rose-950/40 dark:text-rose-300">
          {error}
        </p>
      ) : loading ? (
        <p className="py-6 text-center text-sm text-slate-500 dark:text-slate-400">Cargando...</p>
      ) : rows.length === 0 ? (
        <p className="py-6 text-center text-sm text-slate-500 dark:text-slate-400">
          Todavia no hay rutinas asignadas en estos {days} dias. Asigna una abajo y el cumplimiento
          aparecera aqui en cuanto el socio empiece a marcar sus series.
        </p>
      ) : (
        <>
          <div className="mb-4 grid grid-cols-3 gap-3">
            <Stat label="Promedio" value={`${summary.average}%`} />
            <Stat label="Socios" value={summary.total} />
            <Stat
              label="Sin entrenar"
              value={summary.missing}
              tone={summary.missing > 0 ? "warn" : "ok"}
            />
          </div>

          {/* La tabla desborda en horizontal dentro de su propio contenedor y no arrastra la pagina. */}
          <div className="overflow-x-auto">
            <table className="w-full min-w-[640px] text-sm">
              <thead>
                <tr className="border-b border-slate-200 text-left text-xs uppercase tracking-wide text-slate-500 dark:border-slate-700 dark:text-slate-400">
                  <th className="pb-2 pr-3 font-medium">Socio</th>
                  <th className="pb-2 pr-3 font-medium">Cumplimiento</th>
                  <th className="pb-2 pr-3 font-medium">Series</th>
                  <th className="pb-2 pr-3 font-medium">Dias</th>
                  <th className="pb-2 font-medium">Ultima sesion</th>
                </tr>
              </thead>
              <tbody>
                {rows.map((row) => (
                  <AdherenceRow key={row.memberId} row={row} />
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </section>
  );
}

function Stat({ label, value, tone = "ok" }) {
  const valueTone =
    tone === "warn"
      ? "text-amber-600 dark:text-amber-400"
      : "text-slate-900 dark:text-slate-100";

  return (
    <div className="rounded-xl bg-slate-50 px-4 py-3 dark:bg-slate-900">
      <p className="text-xs uppercase tracking-wide text-slate-500 dark:text-slate-400">{label}</p>
      <p className={`text-xl font-semibold ${valueTone}`}>{value}</p>
    </div>
  );
}

function AdherenceRow({ row }) {
  // Los tres tramos son los que un entrenador usa de verdad: quien va bien, quien se esta descolgando
  // y quien ha dejado de venir. Un degradado continuo se lee peor de un vistazo.
  const tone =
    row.adherencePercent >= 70
      ? { bar: "bg-emerald-600", text: "text-emerald-700 dark:text-emerald-400" }
      : row.adherencePercent >= 35
        ? { bar: "bg-amber-500", text: "text-amber-700 dark:text-amber-400" }
        : { bar: "bg-rose-600", text: "text-rose-700 dark:text-rose-400" };

  return (
    <tr className="border-b border-slate-100 last:border-0 dark:border-slate-700/60">
      <td className="py-3 pr-3">
        <p className="font-medium text-slate-900 dark:text-slate-100">{row.memberName}</p>
        {row.trainerName ? (
          <p className="text-xs text-slate-500 dark:text-slate-400">{row.trainerName}</p>
        ) : (
          <p className="text-xs text-slate-400 dark:text-slate-500">Sin entrenador</p>
        )}
      </td>

      <td className="py-3 pr-3">
        <div className="flex items-center gap-2">
          <div className="h-2 w-24 overflow-hidden rounded-full bg-slate-200 dark:bg-slate-700">
            <div
              className={`h-full rounded-full ${tone.bar}`}
              style={{ width: `${row.adherencePercent}%` }}
            />
          </div>
          <span className={`text-sm font-semibold ${tone.text}`}>{row.adherencePercent}%</span>
        </div>
      </td>

      <td className="py-3 pr-3 tabular-nums text-slate-600 dark:text-slate-300">
        {row.completedSets} / {row.assignedSets}
      </td>

      <td className="py-3 pr-3 tabular-nums text-slate-600 dark:text-slate-300">
        {row.trainedDays} / {row.assignedDays}
      </td>

      <td className="py-3 text-slate-600 dark:text-slate-300">
        {row.lastWorkoutDate ? (
          <>
            {formatDate(row.lastWorkoutDate)}
            <span className="ml-1 text-xs text-slate-400 dark:text-slate-500">
              {row.daysSinceLastWorkout === 0 ? "(hoy)" : `(hace ${row.daysSinceLastWorkout} d)`}
            </span>
          </>
        ) : (
          <span className="text-rose-600 dark:text-rose-400">Sin registro</span>
        )}
      </td>
    </tr>
  );
}
