import { useState } from "react";
import { zoneLabel } from "../contraindications.js";
import { formatDate, gymDateOf } from "../dates.js";
import AssessmentForm from "./AssessmentForm.jsx";

const dismissKey = "gymassist-assessment-later";

function dismissedToday() {
  try {
    return localStorage.getItem(dismissKey) === new Date().toDateString();
  } catch {
    return false;
  }
}

/**
 * Lo que el socio le cuenta a su entrenador: primero el consentimiento, despues el cuestionario.
 *
 * Son datos de salud (Ley 1581 de 2012), asi que el orden no es negociable: el socio lee para que se
 * usan y acepta de forma explicita, y solo entonces puede llenarlos. El servidor lo exige igual — sin
 * consentimiento rechaza el guardado —; esta tarjeta es la unica forma de darlo y de retirarlo.
 *
 * Tres estados: sin consentimiento (se lo pide), con consentimiento y sin evaluacion (le ofrece el
 * cuestionario) y con evaluacion (una linea discreta con "Actualizar" y "Retirar consentimiento").
 */
export default function ClientAssessmentCard({ state, gymName, onConsent, onRevoke, onSave }) {
  const [accepted, setAccepted] = useState(false);
  const [busy, setBusy] = useState(false);
  const [editing, setEditing] = useState(false);
  const [error, setError] = useState("");
  const [hidden, setHidden] = useState(dismissedToday);

  const consentAt = state?.consentAt;
  const latest = state?.latest;

  async function run(action) {
    setBusy(true);
    setError("");
    const result = await action();
    setBusy(false);
    if (!result?.ok) setError(result?.message || "No se pudo completar. Intenta de nuevo.");
    return result;
  }

  const shell = "mt-5 rounded-2xl border bg-white p-4 shadow-sm sm:p-6 dark:bg-slate-900";

  if (!consentAt) {
    if (hidden) {
      return null;
    }

    return (
      <section className={`${shell} border-emerald-200 dark:border-emerald-900`}>
        <h2 className="text-lg font-bold">Ayuda a tu entrenador a conocerte</h2>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-300">
          Con unas preguntas sobre tu dia a dia, tu salud y como comes, tu entrenador puede armar una
          rutina y una dieta hechas para ti, y registrar lo que comes cada dia.
        </p>

        <div className="mt-4 rounded-xl bg-slate-50 p-4 text-sm text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          <p className="font-semibold text-slate-800 dark:text-slate-100">Antes, tu autorizacion</p>
          <p className="mt-1">
            Algunas respuestas son datos de salud (lesiones, enfermedades, medicamentos). Solo los ven tu
            entrenador y la administracion del gimnasio, para cuidarte al entrenar y alimentarte; recepcion
            no tiene acceso. Puedes retirar esta autorizacion cuando quieras desde esta misma pantalla, y
            desde ese momento dejan de verlos.
          </p>
          <label className="mt-3 flex items-start gap-2 font-medium text-slate-800 dark:text-slate-100">
            <input
              type="checkbox"
              checked={accepted}
              onChange={(event) => setAccepted(event.target.checked)}
              className="mt-0.5 h-5 w-5 shrink-0 rounded border-slate-300 text-emerald-600"
            />
            <span>
              Autorizo a mi entrenador y a {gymName || "mi gimnasio"} a tratar mis datos de salud y habitos para
              mi seguimiento, segun la{" "}
              <a href="/privacidad" target="_blank" rel="noreferrer" className="underline">
                politica de privacidad
              </a>
              .
            </span>
          </label>
        </div>

        {error ? <p className="mt-3 text-sm text-rose-600">{error}</p> : null}

        <div className="mt-4 flex flex-wrap justify-end gap-2">
          <button
            type="button"
            onClick={() => {
              try {
                localStorage.setItem(dismissKey, new Date().toDateString());
              } catch {
                // Sin almacenamiento solo se oculta mientras la pantalla siga abierta.
              }
              setHidden(true);
            }}
            className="h-11 rounded-xl px-4 text-sm font-semibold text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800"
          >
            Ahora no
          </button>
          <button
            type="button"
            disabled={!accepted || busy}
            onClick={() => run(onConsent)}
            className="h-11 rounded-xl bg-emerald-600 px-5 text-sm font-bold text-white transition hover:bg-emerald-700 disabled:cursor-not-allowed disabled:opacity-50"
          >
            {busy ? "Guardando..." : "Dar mi autorizacion"}
          </button>
        </div>
      </section>
    );
  }

  if (!latest || editing) {
    return (
      <section className={`${shell} border-slate-200 dark:border-slate-800`}>
        <h2 className="text-lg font-bold">Cuentanos de ti</h2>
        <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
          Responde lo que sepas; puedes dejar en blanco lo que no aplique. Tu entrenador lo vera antes de
          armar tu rutina.
        </p>
        <div className="mt-4">
          <AssessmentForm
            stepped
            initial={latest}
            submitLabel="Enviar a mi entrenador"
            onCancel={latest ? () => setEditing(false) : undefined}
            onSubmit={async (payload) => {
              const result = await onSave(payload);
              if (result?.ok) setEditing(false);
              return result;
            }}
          />
        </div>
      </section>
    );
  }

  const injuredZones = Array.isArray(latest.injuredZones) ? latest.injuredZones : [];
  const hasInjuries = injuredZones.length > 0 || Boolean(latest.injuries);

  return (
    <section className={`${shell} border-slate-200 dark:border-slate-800`}>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div className="min-w-0">
          <p className="text-sm font-semibold">Tus datos de salud y evaluación</p>
          <p className="text-xs text-slate-500 dark:text-slate-400">
            Actualizados el {formatDate(gymDateOf(latest.createdAt))}
            {latest.source === "Trainer" && latest.recordedBy ? ` por ${latest.recordedBy}` : ""}
          </p>
          {error ? <p className="mt-1 text-xs text-rose-600">{error}</p> : null}
        </div>
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            onClick={() => setEditing(true)}
            className="h-9 rounded-lg border border-slate-200 px-3 text-xs font-semibold text-slate-700 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-200 dark:hover:bg-slate-800"
          >
            Actualizar
          </button>
          <button
            type="button"
            disabled={busy}
            onClick={() => {
              if (window.confirm("Si retiras tu autorizacion, tu entrenador deja de ver tus datos de salud y lo que comes. ¿Continuar?")) {
                run(onRevoke);
              }
            }}
            className="h-9 rounded-lg px-3 text-xs font-semibold text-slate-500 hover:bg-slate-100 dark:text-slate-400 dark:hover:bg-slate-800"
          >
            Retirar autorizacion
          </button>
        </div>
      </div>

      {hasInjuries ? (
        <div className="mt-3.5 rounded-xl border border-amber-200/80 bg-amber-50/70 p-3.5 dark:border-amber-900/60 dark:bg-amber-950/30">
          <p className="text-xs font-bold uppercase tracking-wide text-amber-900 dark:text-amber-200">
            Lesiones o molestias registradas
          </p>
          {injuredZones.length > 0 ? (
            <div className="mt-2 flex flex-wrap gap-1.5">
              {injuredZones.map((zone) => (
                <span
                  key={zone}
                  className="inline-flex items-center rounded-full border border-rose-200 bg-white px-2.5 py-0.5 text-xs font-bold text-rose-700 dark:border-rose-800 dark:bg-rose-950/70 dark:text-rose-200"
                >
                  {zoneLabel(zone)}
                </span>
              ))}
            </div>
          ) : null}
          {latest.injuries ? (
            <p className="mt-2 text-sm font-medium text-slate-800 dark:text-slate-200">
              {latest.injuries}
            </p>
          ) : null}
          <p className="mt-2 text-xs text-amber-800/90 dark:text-amber-300/90">
            Tu entrenador recibe esta alerta y el sistema filtra ejercicios incompatibles con estas zonas.
          </p>
        </div>
      ) : (
        <div className="mt-3 flex items-center gap-2 rounded-xl bg-slate-50 px-3 py-2 text-xs font-medium text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          <span aria-hidden="true" className="h-2 w-2 shrink-0 rounded-full bg-emerald-500" />
          <span>Sin lesiones registradas actualmente</span>
        </div>
      )}
    </section>
  );
}
