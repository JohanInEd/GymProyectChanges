import { useEffect, useState } from "react";
import { assessmentsApi } from "../gymApi.js";
import { activityLevels, experiences, goals, labelOf, schedules } from "../assessmentOptions.js";
import { zoneLabel } from "../contraindications.js";
import { formatDate, gymDateOf } from "../dates.js";
import AssessmentForm from "./AssessmentForm.jsx";

export function useMemberAssessments(memberId) {
  const [state, setState] = useState({ loading: Boolean(memberId), error: "", data: null });

  useEffect(() => {
    if (!memberId) {
      setState({ loading: false, error: "", data: null });
      return undefined;
    }
    let cancelled = false;
    setState({ loading: true, error: "", data: null });
    assessmentsApi.list(memberId).then((result) => {
      if (cancelled) return;
      setState(
        result.ok
          ? { loading: false, error: "", data: result.data }
          : { loading: false, error: result.message || "No se pudo cargar la evaluacion.", data: null },
      );
    });
    return () => {
      cancelled = true;
    };
  }, [memberId]);

  return [state, (data) => setState({ loading: false, error: "", data })];
}

function renderInjuriesValue(injuredZones, injuries) {
  const zones = Array.isArray(injuredZones) ? injuredZones : [];
  if (zones.length === 0 && !injuries) {
    return null;
  }

  return (
    <div className="space-y-1">
      {zones.length > 0 ? (
        <div className="flex flex-wrap gap-1">
          {zones.map((zone) => (
            <span
              key={zone}
              className="inline-flex items-center rounded-full border border-rose-200 bg-rose-50 px-2 py-0.5 text-xs font-bold text-rose-700 dark:border-rose-800 dark:bg-rose-950/60 dark:text-rose-200"
            >
              {zoneLabel(zone)}
            </span>
          ))}
        </div>
      ) : null}
      {injuries ? <span>{injuries}</span> : null}
    </div>
  );
}

const number = (value, unit) => (value == null ? null : `${Number(value).toLocaleString("es-CO")} ${unit}`);

/** Las respuestas, agrupadas como en el cuestionario. Solo las que tienen algo. */
function AssessmentDetails({ assessment }) {
  const groups = [
    [
      "Su dia a dia",
      [
        ["Ocupacion", assessment.occupation],
        ["Actividad diaria", labelOf(activityLevels, assessment.activityLevel)],
        ["Sueno", number(assessment.sleepHours, "horas")],
        ["Otras actividades", assessment.otherActivities],
      ],
    ],
    [
      "Disponibilidad",
      [
        ["Dias por semana", assessment.daysPerWeek],
        ["Horario", labelOf(schedules, assessment.preferredSchedule)],
        ["Por sesion", number(assessment.sessionMinutes, "min")],
        ["Experiencia", labelOf(experiences, assessment.trainingExperience)],
      ],
    ],
    [
      "Salud",
      [
        ["Lesiones", renderInjuriesValue(assessment.injuredZones, assessment.injuries)],
        ["Condiciones", assessment.medicalConditions],
        ["Medicamentos", assessment.medications],
        ["Aval medico", assessment.medicalClearance == null ? null : assessment.medicalClearance ? "Si" : "No"],
      ],
    ],
    [
      "Objetivo y alimentacion",
      [
        ["Objetivo", labelOf(goals, assessment.goal)],
        ["Detalle", assessment.goalNotes],
        ["Comidas al dia", assessment.mealsPerDay],
        ["Agua", number(assessment.waterLiters, "L")],
        ["Alergias", assessment.allergies],
        ["Restricciones", assessment.dietaryRestrictions],
        ["Suplementos", assessment.supplements],
        ["Un dia normal", assessment.eatingNotes],
      ],
    ],
  ];

  return (
    <div className="grid gap-4 sm:grid-cols-2">
      {groups.map(([title, rows]) => {
        const filled = rows.filter(([, value]) => value != null && value !== "");
        return (
          <div key={title} className="rounded-xl border border-slate-100 p-4 dark:border-slate-800">
            <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-emerald-600 dark:text-emerald-400">{title}</p>
            {filled.length === 0 ? (
              <p className="mt-2 text-sm text-slate-400">Sin respuestas.</p>
            ) : (
              <dl className="mt-2 space-y-1.5 text-sm">
                {filled.map(([label, value]) => (
                  <div key={label} className="flex gap-2">
                    <dt className="w-32 shrink-0 text-slate-500 dark:text-slate-400">{label}</dt>
                    <dd className={`min-w-0 flex-1 ${title === "Salud" ? "font-semibold text-rose-700 dark:text-rose-300" : ""}`}>
                      {value}
                    </dd>
                  </div>
                ))}
              </dl>
            )}
          </div>
        );
      })}
    </div>
  );
}

function sourceLabel(assessment) {
  return assessment.source === "Member" ? "la lleno el socio" : `la lleno ${assessment.recordedBy || "el entrenador"}`;
}

const noConsentText =
  "El socio todavia no dio su autorizacion para compartir sus datos de salud y habitos. La app se la pide al entrar; sin ella no se puede ver ni registrar su evaluacion.";

/**
 * La pestana "Evaluacion" del perfil: como es el dia del socio, su salud, su objetivo y como come. La
 * ultima arriba; las anteriores quedan para comparar. El entrenador puede agregar una nueva (primera
 * sesion o re-evaluacion), siempre que el socio haya dado su autorizacion en la app.
 */
export default function MemberAssessment({ member }) {
  const [state, setData] = useMemberAssessments(member?.memberId);
  const [creating, setCreating] = useState(false);
  const [selectedId, setSelectedId] = useState(null);

  if (!member) return null;

  const data = state.data;
  const assessments = data?.assessments || [];
  const shown = assessments.find((item) => item.id === selectedId) || assessments[0];

  return (
    <section className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-sm dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h2 className="text-lg font-bold">Evaluacion de {member.fullName}</h2>
          <p className="text-sm text-slate-500 dark:text-slate-400">
            Su dia a dia, salud, objetivo y alimentacion. Datos sensibles: solo los ve el entrenador y la administracion.
          </p>
        </div>
        {data?.consentAt && !creating ? (
          <button
            type="button"
            onClick={() => setCreating(true)}
            className="h-10 rounded-xl bg-emerald-600 px-4 text-sm font-bold text-white hover:bg-emerald-700"
          >
            Nueva evaluacion
          </button>
        ) : null}
      </div>

      {state.loading ? (
        <p className="mt-6 text-sm text-slate-500">Cargando evaluacion...</p>
      ) : state.error ? (
        <p className="mt-6 rounded-xl bg-rose-50 px-4 py-3 text-sm text-rose-700 dark:bg-rose-950/40 dark:text-rose-300">{state.error}</p>
      ) : !data?.consentAt ? (
        <p className="mt-6 rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-800 dark:bg-amber-950/40 dark:text-amber-200">
          {noConsentText}
        </p>
      ) : creating ? (
        <div className="mt-6">
          <AssessmentForm
            initial={assessments[0] || null}
            submitLabel="Guardar evaluacion"
            onCancel={() => setCreating(false)}
            onSubmit={async (payload) => {
              const result = await assessmentsApi.create(member.memberId, payload);
              if (result.ok) {
                setData(result.data);
                setSelectedId(null);
                setCreating(false);
              }
              return result;
            }}
          />
        </div>
      ) : !shown ? (
        <p className="mt-6 text-sm text-slate-500 dark:text-slate-400">
          Autorizo compartir sus datos el {formatDate(gymDateOf(data.consentAt))}, pero todavia no hay evaluacion. Puede llenarla el
          socio desde su app o tu con "Nueva evaluacion".
        </p>
      ) : (
        <div className="mt-5 space-y-4">
          <div className="flex flex-wrap items-center gap-2 text-sm">
            <span className="font-semibold">{formatDate(gymDateOf(shown.createdAt))}</span>
            <span className="text-slate-500">· {sourceLabel(shown)}</span>
            {shown === assessments[0] && data.stale ? (
              <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-bold text-amber-800 dark:bg-amber-950/50 dark:text-amber-300">
                Tiene mas de 90 dias: conviene repetirla
              </span>
            ) : null}
          </div>

          <AssessmentDetails assessment={shown} />

          {assessments.length > 1 ? (
            <div>
              <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">Evaluaciones anteriores</p>
              <div className="mt-2 flex flex-wrap gap-2">
                {assessments.map((item) => (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => setSelectedId(item.id)}
                    aria-pressed={item.id === shown.id}
                    className={`rounded-full border px-3 py-1 text-xs font-semibold ${
                      item.id === shown.id
                        ? "border-emerald-500 bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-300"
                        : "border-slate-200 text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300"
                    }`}
                  >
                    {formatDate(gymDateOf(item.createdAt))}
                  </button>
                ))}
              </div>
            </div>
          ) : null}
        </div>
      )}
    </section>
  );
}

/**
 * Lo que el entrenador tiene que tener a la vista al armar la rutina: lesiones, condiciones, objetivo,
 * disponibilidad y nivel. Sale arriba del formulario de Rutinas al elegir un socio, con un aviso si no
 * hay evaluacion o si ya es vieja.
 */
export function AssessmentSummary({ memberId, state: preloadedState, assessmentState }) {
  const externalState = preloadedState ?? assessmentState;
  const [fetchedState] = useMemberAssessments(externalState ? null : memberId);
  const state = externalState ?? fetchedState;

  if (!memberId || state.loading || state.error) return null;

  const data = state.data;
  const latest = data?.assessments?.[0];
  const box = "rounded-xl border px-4 py-3 text-sm";

  if (!data?.consentAt) {
    return (
      <div className={`${box} border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-900 dark:bg-amber-950/40 dark:text-amber-200`}>
        Sin evaluacion: el socio no ha autorizado compartir sus datos de salud. Revisa con el antes de recetar.
      </div>
    );
  }

  if (!latest) {
    return (
      <div className={`${box} border-amber-200 bg-amber-50 text-amber-800 dark:border-amber-900 dark:bg-amber-950/40 dark:text-amber-200`}>
        Este socio no tiene evaluacion todavia. Puedes hacerla en su perfil, pestana "Evaluacion".
      </div>
    );
  }

  const items = [
    ["Lesiones", renderInjuriesValue(latest.injuredZones, latest.injuries), true],
    ["Condiciones", latest.medicalConditions, true],
    ["Objetivo", labelOf(goals, latest.goal)],
    ["Disponibilidad", [latest.daysPerWeek ? `${latest.daysPerWeek} dias/sem` : null, latest.sessionMinutes ? `${latest.sessionMinutes} min` : null, labelOf(schedules, latest.preferredSchedule) || null].filter(Boolean).join(" · ")],
    ["Experiencia", labelOf(experiences, latest.trainingExperience)],
  ].filter(([, value]) => value);

  return (
    <div className={`${box} border-slate-200 bg-slate-50 dark:border-slate-700 dark:bg-slate-800/50`}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <p className="text-xs font-bold uppercase tracking-wide text-slate-500">Evaluacion del {formatDate(gymDateOf(latest.createdAt))}</p>
        {data.stale ? (
          <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-bold text-amber-800 dark:bg-amber-950/50 dark:text-amber-300">
            Mas de 90 dias
          </span>
        ) : null}
      </div>
      {items.length === 0 ? (
        <p className="mt-1 text-slate-500">Sin respuestas relevantes.</p>
      ) : (
        <dl className="mt-1.5 grid gap-x-4 gap-y-1 sm:grid-cols-2">
          {items.map(([label, value, alert]) => (
            <div key={label} className="flex gap-2">
              <dt className="shrink-0 text-slate-500">{label}:</dt>
              <dd className={alert ? "font-semibold text-rose-700 dark:text-rose-300" : ""}>{value}</dd>
            </div>
          ))}
        </dl>
      )}
    </div>
  );
}
