import { useEffect, useState } from "react";
import {
  fetchClientAssessment,
  fetchClientMealPlans,
  fetchClientMeals,
  fetchClientRoutineHistory,
  fetchClientRoutines,
  fetchClientSummary,
  fetchClientUpcomingRoutines,
  giveHealthConsent,
  revokeHealthConsent,
  saveClientAssessment,
  saveClientMeal,
} from "../clientApi.js";
import { meals as mealOptions, mealStatuses } from "../assessmentOptions.js";
import { formatDate, todayIso } from "../dates.js";
import { getMembershipStatusStyle } from "../membershipStatus.js";
import { resolveApiUrl } from "../apiClient.js";
import ClientAssessmentCard from "./ClientAssessmentCard.jsx";
import ClientExerciseHistory from "./ClientExerciseHistory.jsx";
import ClientMetricsDashboard from "./ClientMetricsDashboard.jsx";
import ClientUpcomingWorkout, { nextWorkout } from "./ClientUpcomingWorkout.jsx";
import ClientWorkout from "./ClientWorkout.jsx";
import GymLogo from "./GymLogo.jsx";

/**
 * La pantalla del socio. Deliberadamente separada del panel de gestion: comparten el login, no la
 * navegacion. El socio no tiene pestanas de Finanzas ni Clientes, y su token tampoco alcanzaria
 * esos endpoints aunque las tuviera.
 *
 * Esta pensada para un telefono en la mano y sudada: los objetivos tactiles son grandes, lo de hoy
 * va primero y el resto se pliega. El entrenamiento en si lo lleva `ClientWorkout`.
 */
export default function ClientHome({ user, onLogout, isDarkMode = false, onToggleTheme }) {
  // Sin pestana de Maquinas: lo que el socio necesita de una maquina ya sale en cada ejercicio de su
  // rutina, y el catalogo completo volvera por el QR pegado en la propia maquina.
  const [activeTab, setActiveTab] = useState("hoy"); // "hoy" | "rendimiento"
  const [summary, setSummary] = useState(null);
  const [routines, setRoutines] = useState([]);
  // Las de la proxima semana, solo para mirar (ver ClientUpcomingWorkout).
  const [upcoming, setUpcoming] = useState([]);
  const [mealPlans, setMealPlans] = useState([]);
  const [history, setHistory] = useState([]);
  // { consentAt, latest }: si autorizo compartir sus datos de salud y su ultima evaluacion.
  const [assessment, setAssessment] = useState(null);
  // Lo que marco hoy de su dieta: { Breakfast: { status, note }, ... }.
  const [mealLogs, setMealLogs] = useState({});
  const [error, setError] = useState("");
  const [isLoading, setIsLoading] = useState(true);

  const applyMealLogs = (data) =>
    setMealLogs(Object.fromEntries((data?.logs || []).map((log) => [log.meal, { status: log.status, note: log.note || "" }])));

  useEffect(() => {
    let cancelled = false;

    (async () => {
      // Todas a la vez: ninguna depende de las otras, y en serie el socio esperaria un viaje por cada una.
      const [summaryResult, routinesResult, mealPlansResult, historyResult, assessmentResult, mealsResult, upcomingResult] = await Promise.all([
        fetchClientSummary(),
        fetchClientRoutines(),
        fetchClientMealPlans(),
        fetchClientRoutineHistory(),
        fetchClientAssessment(),
        fetchClientMeals(1),
        fetchClientUpcomingRoutines(),
      ]);

      if (cancelled) {
        return;
      }

      if (assessmentResult.ok) {
        setAssessment(assessmentResult.data);
      }

      if (mealsResult.ok) {
        applyMealLogs(mealsResult.data);
      }

      if (summaryResult.ok) {
        setSummary(summaryResult.summary);
      } else {
        setError(summaryResult.message);
      }

      // Un fallo al traer la rutina o la dieta no bloquea la pantalla: la mensualidad es lo que el
      // socio viene a ver, y esos bloques se limitan a quedarse vacios.
      if (routinesResult.ok) {
        setRoutines(routinesResult.routines);
      }

      if (upcomingResult.ok) {
        setUpcoming(upcomingResult.routines);
      }

      if (mealPlansResult.ok) {
        setMealPlans(mealPlansResult.mealPlans);
      }

      if (historyResult.ok) {
        setHistory(historyResult.routines);
      }

      setIsLoading(false);
    })();

    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <main className="min-h-screen bg-slate-50 text-slate-950 dark:bg-slate-950 dark:text-white">
      {/* Fija arriba: en un telefono la rutina es larga, y "Salir" y el nombre del gimnasio dejarian
          de estar a mano en cuanto el socio baja al tercer ejercicio. */}
      <header className="sticky top-0 z-20 border-b border-slate-200 bg-white/85 backdrop-blur dark:border-slate-800 dark:bg-slate-900/85">
        <div className="mx-auto flex max-w-3xl items-center gap-3 px-4 py-3 sm:px-5 sm:py-4">
          {summary?.gymLogoUrl ? (
            <GymLogo
              src={resolveApiUrl(summary.gymLogoUrl)}
              name={summary.gymName}
              className="h-10 w-10 rounded-full"
              textClassName="text-sm font-black"
            />
          ) : (
            <span
              aria-hidden="true"
              className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-sm font-black text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300"
            >
              {initialsOf(user.name)}
            </span>
          )}
          <div className="min-w-0 flex-1">
            <p className="truncate font-bold leading-tight">{user.name}</p>
            {summary?.gymName ? (
              <p className="truncate text-sm text-slate-500 dark:text-slate-400">{summary.gymName}</p>
            ) : null}
          </div>
          {/* Mismo tema que el panel del personal: lo guarda App en "gym-theme", asi que el socio que
              entrena de noche lo deja oscuro una vez y se queda asi. */}
          {onToggleTheme ? (
            <button
              type="button"
              onClick={onToggleTheme}
              aria-label={isDarkMode ? "Activar modo claro" : "Activar modo oscuro"}
              aria-pressed={isDarkMode}
              title={isDarkMode ? "Modo claro" : "Modo oscuro"}
              className="flex h-10 w-10 shrink-0 items-center justify-center rounded-xl border border-slate-200 text-slate-600 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
            >
              {isDarkMode ? (
                <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                  <circle cx="12" cy="12" r="4" />
                  <path d="M12 2v2M12 20v2M4.93 4.93l1.42 1.42M17.65 17.65l1.42 1.42M2 12h2M20 12h2M4.93 19.07l1.42-1.42M17.65 6.35l1.42-1.42" strokeLinecap="round" />
                </svg>
              ) : (
                <svg viewBox="0 0 24 24" className="h-5 w-5" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
                  <path d="M21 12.8A9 9 0 1 1 11.2 3 7 7 0 0 0 21 12.8Z" strokeLinejoin="round" />
                </svg>
              )}
            </button>
          ) : null}
          <button
            type="button"
            onClick={onLogout}
            className="h-10 shrink-0 rounded-xl border border-slate-200 px-3 text-sm font-semibold text-slate-600 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
          >
            Salir
          </button>
        </div>

        {/* Pestañas superiores de navegación para el socio */}
        <div className="mx-auto flex max-w-3xl gap-2 px-4 pb-2 pt-0 sm:px-5">
          <button
            type="button"
            onClick={() => setActiveTab("hoy")}
            className={`flex-1 rounded-xl py-2 text-center text-xs font-bold transition sm:text-sm ${
              activeTab === "hoy"
                ? "bg-slate-900 text-white shadow-sm dark:bg-white dark:text-slate-900"
                : "text-slate-600 hover:bg-slate-100 dark:text-slate-400 dark:hover:bg-slate-800"
            }`}
          >
            Hoy
          </button>
          <button
            type="button"
            onClick={() => setActiveTab("rendimiento")}
            className={`flex-1 rounded-xl py-2 text-center text-xs font-bold transition sm:text-sm ${
              activeTab === "rendimiento"
                ? "bg-slate-900 text-white shadow-sm dark:bg-white dark:text-slate-900"
                : "text-slate-600 hover:bg-slate-100 dark:text-slate-400 dark:hover:bg-slate-800"
            }`}
          >
            Mi Rendimiento
          </button>
        </div>
      </header>

      <div className="mx-auto max-w-3xl px-4 py-6 sm:px-5 sm:py-8">
        {isLoading ? (
          <LoadingSkeleton />
        ) : error ? (
          <p
            role="alert"
            className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm font-medium text-rose-700 dark:border-rose-900 dark:bg-rose-950/40 dark:text-rose-200"
          >
            {error}
          </p>
        ) : activeTab === "hoy" ? (
          <>
            {/* Un h1 por pestana para quien navega por encabezados con un lector de pantalla. En Hoy no
                se ve: la pestana marcada arriba ya dice donde esta el socio. Mi Rendimiento lleva el suyo
                visible (ClientMetricsDashboard). */}
            <h1 className="sr-only">Hoy</h1>
            <MembershipCard summary={summary} />

            {assessment ? (
              <ClientAssessmentCard
                state={assessment}
                gymName={summary?.gymName}
                onConsent={async () => {
                  const result = await giveHealthConsent();
                  if (result.ok) setAssessment(result.data);
                  return result;
                }}
                onRevoke={async () => {
                  const result = await revokeHealthConsent();
                  if (result.ok) {
                    setAssessment(result.data);
                    setMealLogs({});
                  }
                  return result;
                }}
                onSave={async (payload) => {
                  const result = await saveClientAssessment(payload);
                  if (result.ok) setAssessment(result.data);
                  return result;
                }}
              />
            ) : null}

            {/* Sin rutina hoy pero con una en los proximos dias es un dia de descanso, no "no te asigno
                nada": la tarjeta del proximo entrenamiento ocupa su lugar, abierta. */}
            {routines.length === 0 ? (
              nextWorkout(upcoming, todayIso()) ? (
                <ClientUpcomingWorkout routines={upcoming} today={todayIso()} restDay />
              ) : (
                <EmptyCard
                  title="Tu rutina"
                  text="Tu entrenador todavia no te asigno una rutina para hoy. Cuando lo haga, aparece aqui."
                />
              )
            ) : (
              <>
                <ClientWorkout
                  memberId={summary.memberId}
                  routines={routines}
                  injuredZones={assessment?.consentAt ? assessment?.latest?.injuredZones || [] : []}
                />
                <ClientUpcomingWorkout routines={upcoming} today={todayIso()} />
              </>
            )}

            {mealPlans.length === 0 ? (
              <EmptyCard
                title="Tu plan de alimentacion"
                text="Tu entrenador todavia no te asigno una dieta para hoy. Cuando lo haga, aparece aqui."
              />
            ) : (
              mealPlans.map((plan) => (
                <ClientMealPlan
                  key={plan.id}
                  plan={plan}
                  canLog={Boolean(assessment?.consentAt)}
                  logs={mealLogs}
                  onLog={async (meal, status, note) => {
                    // Optimista: el boton responde al instante; si el servidor no lo guarda, se revierte.
                    const previous = mealLogs;
                    setMealLogs((current) => {
                      const next = { ...current };
                      if (status) next[meal] = { status, note: note ?? "" };
                      else delete next[meal];
                      return next;
                    });
                    const result = await saveClientMeal(meal, status, note);
                    if (result.ok) applyMealLogs(result.data);
                    else setMealLogs(previous);
                    return result;
                  }}
                />
              ))
            )}
          </>
        ) : (
          <>
            <ClientMetricsDashboard memberId={summary?.memberId} />
            <ClientExerciseHistory routines={history} />
          </>
        )}
      </div>
    </main>
  );
}

/** "Johan Perez" -> "JP". Dos letras como mucho: en un circulo de 40 px no cabe mas. */
function initialsOf(name) {
  return (name || "")
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0].toUpperCase())
    .join("");
}

/**
 * La mensualidad del socio.
 *
 * El estado sale del mapa compartido (`membershipStatus.js`) y no de una lista propia: esta pantalla
 * tenia la suya con la clave `Expiring`, pero el backend manda `ExpiringSoon` (MemberStatus), asi que
 * al socio por vencer le aparecia "ExpiringSoon" en crudo en la insignia. Con el mapa compartido
 * ademas se le pone el mismo color que ve la recepcion.
 */
function MembershipCard({ summary }) {
  const style = getMembershipStatusStyle(summary.status, summary.tailwindClass);
  const percent = periodPercent(summary.startDate, summary.endDate);

  return (
    <section className="overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="p-5 sm:p-6">
        <div className="flex flex-wrap items-center justify-between gap-3">
          <h2 className="text-lg font-bold sm:text-xl">Tu mensualidad</h2>
          <span className={`rounded-full px-3 py-1 text-xs font-bold ${style.badge}`}>{style.label}</span>
        </div>

        {summary.planName ? (
          <>
            <div className="mt-5 flex items-end gap-3">
              <p className="text-4xl font-black leading-none sm:text-5xl">
                {summary.daysToExpire > 0 ? summary.daysToExpire : 0}
              </p>
              <p className="pb-1 text-sm font-semibold text-slate-500 dark:text-slate-400">
                {summary.daysToExpire === 1 ? "dia restante" : "dias restantes"}
              </p>
            </div>

            {/* La barra convierte "faltan 3 dias" en algo que se ve: cuanto del plan queda por usar. */}
            {percent === null ? null : (
              <div className="mt-3 h-2 w-full overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800">
                <div className={`h-full rounded-full ${style.progress}`} style={{ width: `${percent}%` }} />
              </div>
            )}

            <dl className="mt-5 grid grid-cols-2 gap-x-4 gap-y-4 sm:grid-cols-3">
              <Field label="Plan" value={summary.planName} />
              <Field label="Inicio" value={formatDate(summary.startDate)} />
              <Field label="Vence" value={formatDate(summary.endDate)} />
            </dl>
          </>
        ) : (
          <p className="mt-4 text-sm text-slate-500 dark:text-slate-400">
            Todavia no tienes una mensualidad registrada. Acercate a la recepcion de tu gimnasio.
          </p>
        )}
      </div>
    </section>
  );
}

function Field({ label, value }) {
  return (
    <div>
      <dt className="text-xs font-semibold uppercase tracking-wide text-slate-400">{label}</dt>
      <dd className="mt-1 font-bold">{value}</dd>
    </div>
  );
}

/**
 * Cuanto del plan queda por consumir, en porcentaje. `null` cuando no hay fechas o el periodo no
 * tiene duracion, para que la barra no aparezca en lugar de aparecer vacia y sin explicacion.
 */
function periodPercent(startDate, endDate) {
  if (!startDate || !endDate) {
    return null;
  }

  const start = toUtcMs(startDate);
  const end = toUtcMs(endDate);
  const total = end - start;

  if (total <= 0) {
    return null;
  }

  const remaining = end - toUtcMs(todayIso());
  return Math.max(0, Math.min(100, Math.round((remaining / total) * 100)));
}

/** "2026-08-19" a milisegundos UTC, sin que la zona horaria del navegador corra la fecha un dia. */
function toUtcMs(value) {
  const [year, month, day] = value.split("-").map(Number);
  return Date.UTC(year, month - 1, day);
}

function EmptyCard({ title, text }) {
  return (
    <section className="mt-5 rounded-2xl border border-dashed border-slate-300 bg-white p-6 text-center dark:border-slate-700 dark:bg-slate-900">
      <p className="font-bold">{title}</p>
      <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">{text}</p>
    </section>
  );
}

/** Marcos grises con la forma de lo que va a llegar, en vez de una linea de texto de "Cargando...". */
function LoadingSkeleton() {
  return (
    <div className="animate-pulse space-y-5" aria-label="Cargando tu informacion" role="status">
      <div className="h-44 rounded-2xl bg-slate-200 dark:bg-slate-800" />
      <div className="h-28 rounded-2xl bg-slate-200 dark:bg-slate-800" />
      <div className="h-64 rounded-2xl bg-slate-200 dark:bg-slate-800" />
    </div>
  );
}

/**
 * La dieta que el socio tiene para hoy: las tres comidas tal y como las escribio su entrenador, y debajo
 * de cada una si la cumplio. Ese registro es lo que le dice al entrenador si la dieta funciona o
 * simplemente no se sigue; solo aparece con la autorizacion del socio.
 */
function ClientMealPlan({ plan, canLog = false, logs = {}, onLog }) {
  const textByMeal = { Breakfast: plan.breakfast, Lunch: plan.lunch, Dinner: plan.dinner };
  const meals = mealOptions
    .map(([key, label]) => [label, textByMeal[key], key])
    .filter(([, text]) => Boolean(text));

  return (
    <section className="mt-5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <h2 className="text-lg font-bold sm:text-xl">{plan.name}</h2>
        <span className="rounded-full bg-emerald-100 px-3 py-1 text-xs font-bold text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
          Vigente hoy
        </span>
      </div>
      <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
        {formatDate(plan.startDate)}
        {plan.endDate !== plan.startDate ? ` → ${formatDate(plan.endDate)}` : ""}
        {plan.trainerName ? ` · ${plan.trainerName}` : ""}
      </p>

      {plan.notes ? (
        <p className="mt-3 rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          {plan.notes}
        </p>
      ) : null}

      <div className="mt-4 grid gap-3 sm:grid-cols-3">
        {meals.map(([label, text, key]) => (
          <div key={label} className="flex flex-col rounded-xl border border-slate-200 p-4 dark:border-slate-800">
            <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
              {label}
            </p>
            {/* whitespace-pre-line: se lee con los saltos de linea que escribio el entrenador. */}
            <p className="mt-2 whitespace-pre-line text-sm text-slate-700 dark:text-slate-200">{text}</p>
            {canLog ? <MealLogControls meal={key} label={label} log={logs[key]} onLog={onLog} /> : null}
          </div>
        ))}
      </div>

      {!canLog ? (
        <p className="mt-3 text-xs text-slate-500 dark:text-slate-400">
          Para marcar lo que comes cada dia, da tu autorizacion en "Ayuda a tu entrenador a conocerte".
        </p>
      ) : null}
    </section>
  );
}

/**
 * Si cumplio una comida: tres botones y, una vez elegido, una nota opcional de lo que comio. Tocar el
 * boton ya elegido lo desmarca.
 */
function MealLogControls({ meal, label, log, onLog }) {
  const [note, setNote] = useState(log?.note || "");
  const status = log?.status || null;

  useEffect(() => {
    setNote(log?.note || "");
  }, [log?.note]);

  const tone = {
    Done: "border-emerald-500 bg-emerald-500 text-white",
    Partial: "border-amber-400 bg-amber-400 text-slate-900",
    Skipped: "border-rose-400 bg-rose-500 text-white",
  };

  return (
    <div className="mt-auto pt-3">
      <div className="grid grid-cols-3 gap-1.5" role="group" aria-label={`Como te fue con el ${label.toLowerCase()}`}>
        {mealStatuses.map(([value, text]) => (
          <button
            key={value}
            type="button"
            onClick={() => onLog(meal, status === value ? null : value, note)}
            aria-pressed={status === value}
            className={`h-9 rounded-lg border text-xs font-semibold transition active:scale-95 ${
              status === value
                ? tone[value]
                : "border-slate-200 text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
            }`}
          >
            {text}
          </button>
        ))}
      </div>
      {status ? (
        <input
          value={note}
          onChange={(event) => setNote(event.target.value)}
          onBlur={() => {
            if ((log?.note || "") !== note.trim()) onLog(meal, status, note.trim());
          }}
          maxLength={500}
          placeholder="¿Que comiste? (opcional)"
          aria-label={`Que comiste en el ${label.toLowerCase()}`}
          className="mt-2 h-9 w-full rounded-lg border border-slate-200 bg-white px-2.5 text-xs dark:border-slate-700 dark:bg-slate-950"
        />
      ) : null}
    </div>
  );
}
