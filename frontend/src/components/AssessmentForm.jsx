import { useEffect, useRef, useState } from "react";
import {
  activityLevels,
  experiences,
  goals,
  schedules,
  toAssessmentForm,
  toAssessmentPayload,
} from "../assessmentOptions.js";
import { CONTRAINDICATION_GROUPS, zoneLabel } from "../contraindications.js";

const inputClass =
  "mt-1 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950";
const areaClass =
  "mt-1 min-h-[72px] w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950";

const range = (from, to) => Array.from({ length: to - from + 1 }, (unused, index) => from + index);

function InjuredZonesField({ selected = [], onChange }) {
  const [open, setOpen] = useState(false);
  const containerRef = useRef(null);

  useEffect(() => {
    if (!open) return undefined;
    function handlePointerDown(event) {
      if (containerRef.current && !containerRef.current.contains(event.target)) {
        setOpen(false);
      }
    }
    function handleKeyDown(event) {
      if (event.key === "Escape") setOpen(false);
    }
    document.addEventListener("mousedown", handlePointerDown);
    document.addEventListener("keydown", handleKeyDown);
    return () => {
      document.removeEventListener("mousedown", handlePointerDown);
      document.removeEventListener("keydown", handleKeyDown);
    };
  }, [open]);

  function toggleZone(zoneKey) {
    if (selected.includes(zoneKey)) {
      onChange(selected.filter((item) => item !== zoneKey));
    } else {
      onChange([...selected, zoneKey]);
    }
  }

  return (
    <div ref={containerRef} className="block text-sm">
      <span id="injured-zones-label" className="font-semibold text-slate-700 dark:text-slate-200">
        Zonas con lesión o molestia
      </span>
      <span className="block text-xs text-slate-500 dark:text-slate-400">
        Selecciona una o varias zonas para proteger tu rutina automáticamente
      </span>

      <div className="relative mt-1">
        <button
          type="button"
          aria-expanded={open}
          aria-labelledby="injured-zones-label"
          onClick={() => setOpen((current) => !current)}
          className="flex h-11 w-full items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3 text-left text-sm transition hover:border-slate-300 dark:border-slate-700 dark:bg-slate-950 dark:hover:border-slate-600"
        >
          <span className={`truncate ${selected.length === 0 ? "text-slate-500 dark:text-slate-400" : "font-medium text-slate-900 dark:text-slate-100"}`}>
            {selected.length === 0
              ? "Elegir zonas afectadas (ninguna seleccionada)..."
              : `${selected.length} ${selected.length === 1 ? "zona seleccionada" : "zonas seleccionadas"}: ${selected.map(zoneLabel).join(", ")}`}
          </span>
          <span aria-hidden="true" className={`shrink-0 text-slate-400 transition-transform ${open ? "rotate-180" : ""}`}>
            ▾
          </span>
        </button>

        {open ? (
          <div className="mt-1.5 rounded-xl border border-slate-200 bg-white p-3 shadow-lg dark:border-slate-700 dark:bg-slate-900">
            <div className="grid gap-3 sm:grid-cols-2">
              {CONTRAINDICATION_GROUPS.map((group) => (
                <div key={group.label}>
                  <p className="text-[11px] font-bold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                    {group.label}
                  </p>
                  <div className="mt-1.5 space-y-1">
                    {group.options.map((option) => {
                      const isChecked = selected.includes(option.key);
                      return (
                        <label
                          key={option.key}
                          className={`flex cursor-pointer items-center gap-2.5 rounded-lg px-2.5 py-2 text-sm transition ${
                            isChecked
                              ? "bg-rose-50 font-semibold text-rose-800 dark:bg-rose-950/40 dark:text-rose-200"
                              : "text-slate-700 hover:bg-slate-50 dark:text-slate-200 dark:hover:bg-slate-800/60"
                          }`}
                        >
                          <input
                            type="checkbox"
                            checked={isChecked}
                            onChange={() => toggleZone(option.key)}
                            className="h-4 w-4 rounded border-slate-300 text-rose-600 focus:ring-rose-500"
                          />
                          <span>{option.label}</span>
                        </label>
                      );
                    })}
                  </div>
                </div>
              ))}
            </div>

            <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-slate-100 pt-2.5 dark:border-slate-800">
              <button
                type="button"
                onClick={() => {
                  onChange([]);
                  setOpen(false);
                }}
                className="rounded-lg px-2.5 py-1.5 text-xs font-semibold text-slate-600 hover:bg-slate-100 dark:text-slate-300 dark:hover:bg-slate-800"
              >
                {selected.length > 0 ? "Limpiar selección" : "Ninguna lesión activa"}
              </button>
              <button
                type="button"
                onClick={() => setOpen(false)}
                className="rounded-lg bg-emerald-600 px-3 py-1.5 text-xs font-bold text-white hover:bg-emerald-700"
              >
                Listo
              </button>
            </div>
          </div>
        ) : null}
      </div>

      {selected.length > 0 ? (
        <div className="mt-2 flex flex-wrap items-center gap-1.5">
          {selected.map((zoneKey) => (
            <span
              key={zoneKey}
              className="inline-flex items-center gap-1 rounded-full border border-rose-200 bg-rose-50 px-2.5 py-1 text-xs font-semibold text-rose-700 dark:border-rose-800 dark:bg-rose-950/50 dark:text-rose-200"
            >
              <span>{zoneLabel(zoneKey)}</span>
              <button
                type="button"
                onClick={() => toggleZone(zoneKey)}
                aria-label={`Quitar ${zoneLabel(zoneKey)}`}
                className="ml-0.5 inline-flex h-4 w-4 items-center justify-center rounded-full text-rose-600 hover:bg-rose-200/70 dark:text-rose-300 dark:hover:bg-rose-800/60"
              >
                ×
              </button>
            </span>
          ))}
          <button
            type="button"
            onClick={() => onChange([])}
            className="px-1.5 py-0.5 text-xs font-semibold text-slate-500 underline-offset-2 hover:text-slate-700 hover:underline dark:text-slate-400 dark:hover:text-slate-200"
          >
            Limpiar
          </button>
        </div>
      ) : (
        <p className="mt-1.5 text-xs text-slate-500 dark:text-slate-400">
          Ninguna lesión activa seleccionada.
        </p>
      )}
    </div>
  );
}

/**
 * Las preguntas de la evaluacion, en cuatro bloques: su dia, disponibilidad, salud, objetivo y comida.
 *
 * La usa el socio en su app (`stepped`: un bloque por pantalla, que en un telefono se responde sin
 * perderse) y el entrenador en el perfil (todo a la vista, porque lo llena conversando con el socio).
 * Nada es obligatorio: dejar algo vacio es una respuesta valida.
 */
export default function AssessmentForm({ initial = null, onSubmit, onCancel, stepped = false, submitLabel = "Guardar" }) {
  const [form, setForm] = useState(() => toAssessmentForm(initial));
  const [step, setStep] = useState(0);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  const set = (field) => (event) => setForm((current) => ({ ...current, [field]: event.target.value }));

  const field = (label, control, hint) => (
    <label className="block text-sm">
      <span className="font-semibold text-slate-700 dark:text-slate-200">{label}</span>
      {hint ? <span className="block text-xs text-slate-500 dark:text-slate-400">{hint}</span> : null}
      {control}
    </label>
  );

  // Si el valor guardado no es una de las opciones (6,5 horas de sueno), se agrega para no perderlo.
  const select = (name, options, placeholder = "Elegir...") => (
    <select value={form[name]} onChange={set(name)} className={inputClass}>
      <option value="">{placeholder}</option>
      {(form[name] && !options.some(([value]) => value === form[name]) ? [...options, [form[name], form[name]]] : options).map(([value, label]) => (
        <option key={value} value={value}>
          {label}
        </option>
      ))}
    </select>
  );

  const sections = [
    {
      title: "Tu dia a dia",
      body: (
        <>
          {field("Ocupacion", <input value={form.occupation} onChange={set("occupation")} maxLength={120} placeholder="Ej: oficinista, estudiante, mesero" className={inputClass} />)}
          {field("Nivel de actividad diaria", select("activityLevel", activityLevels))}
          {field(
            "Horas de sueno por noche",
            select("sleepHours", range(3, 12).map((hours) => [String(hours), `${hours} horas`])),
          )}
          {field(
            "Otras actividades fisicas",
            <input value={form.otherActivities} onChange={set("otherActivities")} maxLength={500} placeholder="Ej: futbol los domingos, bicicleta al trabajo" className={inputClass} />,
          )}
        </>
      ),
    },
    {
      title: "Disponibilidad y experiencia",
      body: (
        <>
          {field("Dias por semana para entrenar", select("daysPerWeek", range(1, 7).map((days) => [String(days), `${days} ${days === 1 ? "dia" : "dias"}`])))}
          {field("Horario preferido", select("preferredSchedule", schedules))}
          {field(
            "Minutos por sesion",
            select("sessionMinutes", [30, 45, 60, 75, 90, 120].map((minutes) => [String(minutes), `${minutes} minutos`])),
          )}
          {field("Experiencia entrenando", select("trainingExperience", experiences))}
        </>
      ),
    },
    {
      title: "Salud",
      body: (
        <>
          <InjuredZonesField
            selected={form.injuredZones}
            onChange={(nextZones) => setForm((current) => ({ ...current, injuredZones: nextZones }))}
          />
          {field(
            "Detalle de lesiones o dolores (opcional)",
            <textarea
              value={form.injuries}
              onChange={set("injuries")}
              maxLength={500}
              placeholder="Ej: esguince en tobillo derecho hace 2 meses, evitar salto"
              className={areaClass}
            />,
            "Actuales o pasadas que todavia molesten",
          )}
          {field("Condiciones medicas", <textarea value={form.medicalConditions} onChange={set("medicalConditions")} maxLength={500} placeholder="Ej: hipertension, diabetes, asma, embarazo" className={areaClass} />)}
          {field("Medicamentos", <input value={form.medications} onChange={set("medications")} maxLength={500} className={inputClass} />)}
          {field(
            "Tiene aval medico para hacer ejercicio",
            select("medicalClearance", [["si", "Si"], ["no", "No"]], "No sabe / no aplica"),
          )}
        </>
      ),
    },
    {
      title: "Objetivo y alimentacion",
      body: (
        <>
          {field("Objetivo principal", select("goal", goals))}
          {field("Mas sobre el objetivo", <input value={form.goalNotes} onChange={set("goalNotes")} maxLength={500} placeholder="Ej: bajar 5 kg antes de diciembre" className={inputClass} />)}
          {field("Comidas al dia", select("mealsPerDay", range(1, 8).map((count) => [String(count), String(count)])))}
          {field(
            "Agua al dia",
            select("waterLiters", ["0.5", "1", "1.5", "2", "2.5", "3", "4"].map((liters) => [liters, `${liters.replace(".", ",")} litros`])),
          )}
          {field("Alergias o intolerancias", <input value={form.allergies} onChange={set("allergies")} maxLength={500} placeholder="Ej: mani, lactosa" className={inputClass} />)}
          {field("Restricciones o preferencias", <input value={form.dietaryRestrictions} onChange={set("dietaryRestrictions")} maxLength={500} placeholder="Ej: vegetariano, no come cerdo" className={inputClass} />)}
          {field("Suplementos", <input value={form.supplements} onChange={set("supplements")} maxLength={500} className={inputClass} />)}
          {field("Como come un dia normal", <textarea value={form.eatingNotes} onChange={set("eatingNotes")} maxLength={500} placeholder="Ej: desayuno cafe, almuerzo corrientazo, ceno tarde" className={areaClass} />)}
        </>
      ),
    },
  ];

  const isLast = !stepped || step === sections.length - 1;

  async function handleSubmit(event) {
    event.preventDefault();
    if (!isLast) {
      setStep((current) => current + 1);
      return;
    }

    setSaving(true);
    setError("");
    const result = await onSubmit(toAssessmentPayload(form));
    setSaving(false);
    if (!result?.ok) {
      setError(result?.message || "No se pudo guardar. Intenta de nuevo.");
    }
  }

  const visible = stepped ? [sections[step]] : sections;

  return (
    <form onSubmit={handleSubmit} className="space-y-5">
      {stepped ? (
        <div className="flex items-center gap-1.5" aria-label={`Paso ${step + 1} de ${sections.length}`}>
          {sections.map((section, index) => (
            <span
              key={section.title}
              className={`h-1.5 flex-1 rounded-full ${index <= step ? "bg-emerald-500" : "bg-slate-200 dark:bg-slate-700"}`}
            />
          ))}
        </div>
      ) : null}

      {visible.map((section) => (
        <fieldset key={section.title} className="space-y-3">
          <legend className="mb-1 text-[11px] font-bold uppercase tracking-[0.12em] text-emerald-600 dark:text-emerald-400">
            {section.title}
          </legend>
          {section.body}
        </fieldset>
      ))}

      {error ? (
        <p role="alert" className="rounded-xl bg-rose-50 px-3 py-2 text-sm text-rose-700 dark:bg-rose-950/40 dark:text-rose-300">
          {error}
        </p>
      ) : null}

      <div className="flex flex-wrap items-center justify-end gap-2">
        {onCancel ? (
          <button type="button" onClick={onCancel} className="h-11 rounded-xl px-4 text-sm font-semibold text-slate-500 hover:bg-slate-100 dark:hover:bg-slate-800">
            Cancelar
          </button>
        ) : null}
        {stepped && step > 0 ? (
          <button
            type="button"
            onClick={() => setStep((current) => current - 1)}
            className="h-11 rounded-xl border border-slate-200 px-4 text-sm font-semibold text-slate-600 dark:border-slate-700 dark:text-slate-300"
          >
            Atras
          </button>
        ) : null}
        <button
          type="submit"
          disabled={saving}
          className="h-11 rounded-xl bg-emerald-600 px-5 text-sm font-bold text-white transition hover:bg-emerald-700 disabled:cursor-wait disabled:opacity-60"
        >
          {saving ? "Guardando..." : isLast ? submitLabel : "Siguiente"}
        </button>
      </div>
    </form>
  );
}
