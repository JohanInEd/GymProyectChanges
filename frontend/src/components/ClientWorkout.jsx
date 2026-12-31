import { useEffect, useMemo, useRef, useState } from "react";
import ExerciseMedia from "./ExerciseMedia.jsx";
import { CheckIcon, PauseIcon, PlayIcon, SpeakerIcon } from "./icons.jsx";
import { matchingZones, zoneLabel } from "../contraindications.js";
import { formatDate, formatDayLabel, todayIso } from "../dates.js";
import { isSoundEnabled, playExerciseDoneChime, setSoundEnabled } from "../sound.js";
import {
  fetchWorkoutSession,
  resetWorkoutSession,
  saveWorkoutSets,
} from "../clientApi.js";
import {
  completedSets,
  formatClock,
  isExerciseDone,
  loadWorkoutDrafts,
  loadWorkoutSession,
  resolveSetRows,
  saveWorkoutDrafts,
  saveWorkoutSession,
  sessionFromServer,
  summarizeSession,
  todayExercises,
} from "../workoutSession.js";
import {
  formatNumber,
  formatWeight,
  fromDisplay,
  loadWeightUnit,
  matchOption,
  saveWeightUnit,
  startingWeight,
  stepOption,
  toDisplay,
  unloadedEquipment,
  weightOptions,
} from "../weightUnits.js";

function sameSets(left = [], right = []) {
  return (
    left.length === right.length &&
    left.every(
      (set, index) =>
        set.setNumber === right[index].setNumber &&
        (set.weightKg ?? null) === (right[index].weightKg ?? null) &&
        (set.reps ?? null) === (right[index].reps ?? null),
    )
  );
}

/**
 * El entrenamiento del socio: lo que le toca hoy, marcable serie a serie.
 *
 * Antes esta pantalla era una lista de lectura — el socio veia "3 series x 10" y tenia que llevar la
 * cuenta de cabeza o en el bloc de notas. Ahora cada serie es un boton, el descanso que prescribio el
 * entrenador se cuenta solo, y el anillo de arriba dice cuanto falta.
 *
 * Lo marcado se guarda en el servidor (`WorkoutSets`), asi que sobrevive a cambiar de telefono y el
 * entrenador puede verlo. `localStorage` se conserva como cache para que la pantalla no espere a la
 * red entre serie y serie — ver el encabezado de `workoutSession.js`.
 */
function formatCareZones(zones) {
  const names = zones.map((zone) => zoneLabel(zone).toLowerCase());
  if (names.length <= 1) return names[0] || "";
  return `${names.slice(0, -1).join(", ")} y ${names[names.length - 1]}`;
}

export default function ClientWorkout({ memberId, routines, injuredZones = [] }) {
  const [session, updateSession] = useWorkoutSession(memberId);

  const items = useMemo(() => todayExercises(routines), [routines]);
  const summary = useMemo(() => summarizeSession(session, items), [session, items]);

  const [rest, setRest] = useState(null);
  const [soundOn, setSoundOn] = useState(isSoundEnabled);
  // kg o lb: solo cambia lo que se ve, el servidor guarda kilos. Se recuerda en el telefono.
  const [weightUnit, setWeightUnit] = useState(loadWeightUnit);
  const changeWeightUnit = (unit) => {
    saveWeightUnit(unit);
    setWeightUnit(unit);
  };

  // Lo elegido y aun no guardado, por ejercicio y numero de serie: { [itemId]: { 2: { weightKg: 45 } } }.
  // Vive aqui y no en cada tarjeta para guardarse toda junta. El peso va siempre en kilos, asi que cambiar de unidad no altera lo elegido. Se
  // guarda en el telefono: al ir a "Mi rendimiento" esta pantalla se desmonta, y volver la dejaba en
  // blanco.
  const [drafts, setDrafts] = useState(() => loadWorkoutDrafts(memberId));
  useEffect(() => {
    saveWorkoutDrafts(memberId, drafts);
  }, [memberId, drafts]);
  const updateDrafts = (itemId, change) =>
    setDrafts((current) => ({ ...current, [itemId]: change(current[itemId] || {}) }));

  const today = todayIso();
  const groupedRoutines = useMemo(() => groupRoutinesByPeriod(routines, today), [routines, today]);
  // Los ejercicios de hoy en el orden en que se pintan, que es el que sigue el avance automatico.
  const shownItems = useMemo(() => groupedRoutines.flatMap((group) => group.todayItems), [groupedRoutines]);

  /**
   * Al completar un ejercicio la pantalla baja sola al siguiente pendiente (o sube al resumen si era el
   * ultimo): la tarjeta terminada se minimiza y el socio, con las manos ocupadas, ya no tiene que
   * buscar donde sigue. Con una pausa breve para que alcance a ver el "Hecho".
   */
  const advanceFrom = (finishedItem) => {
    const pending = (item) => item.id !== finishedItem.id && !isExerciseDone(session, item);
    const index = shownItems.findIndex((item) => item.id === finishedItem.id);
    const next = shownItems.slice(index + 1).find(pending) || shownItems.slice(0, Math.max(index, 0)).find(pending);
    const reduceMotion = window.matchMedia?.("(prefers-reduced-motion: reduce)").matches;

    setTimeout(() => {
      const target = document.getElementById(next ? `exercise-${next.id}` : "workout-summary");
      target?.scrollIntoView({ behavior: reduceMotion ? "auto" : "smooth", block: "start" });
    }, 450);
  };

  /**
   * Guarda el estado de un ejercicio: la lista de series hechas, cada una con su peso y repeticiones
   * (`[{ setNumber, weightKg, reps }]`), y si llega, el aviso de dolor. Es lo que llama cada fila
   * de serie, "Terminar" y las preguntas del final.
   */
  const saveExercise = (item, nextSets, effortPatch = null, { debounce = false } = {}) => {
    const current = completedSets(session, item);
    const next = Math.min(nextSets.length, item.sets);

    // Un ejercicio hecho queda cerrado: sus series ya no cambian, y esto lo cubre tambien por si alguna
    // llamada llegara igual. El aviso de dolor si se puede dar despues de terminar.
    if (current >= item.sets && next !== current) {
      return;
    }

    if (next === current && !effortPatch && sameSets(session.details?.[item.id], nextSets)) {
      return;
    }

    // El aviso suena al **completar** el ejercicio, no en cada serie: con un pitido por serie, una
    // rutina de treinta series se vuelve un despertador. Solo en el cruce hacia completo, para que
    // volver a tocar la ultima serie ya marcada no lo repita.
    if (next >= item.sets && current < item.sets) {
      playExerciseDoneChime();
      advanceFrom(item);
    }

    // Un toque corto en el telefono al marcar, y uno doble al completar el ejercicio: confirma sin
    // mirar la pantalla. Solo Android; Safari en iPhone no permite vibrar desde una pagina.
    if (next > current) {
      try {
        navigator.vibrate?.(next >= item.sets ? [30, 60, 30] : 15);
      } catch {
        // Sin vibracion no pasa nada.
      }
    }

    updateSession(
      (previous) => ({
        ...previous,
        // El cronometro arranca con la primera serie y no al abrir la pantalla: el socio consulta su
        // rutina en el vestuario bastante antes de tocar la primera maquina, y esos minutos no son
        // entrenamiento.
        startedAt: previous.startedAt ?? (next > current ? Date.now() : null),
        // El final del cronometro cuando la rutina se completa. Al desmarcar se deja el anterior: el
        // servidor recalcula cual es ahora la ultima serie y lo corrige al contestar.
        lastSetAt: next > current ? Date.now() : previous.lastSetAt,
        sets: { ...previous.sets, [item.id]: next },
        details: { ...previous.details, [item.id]: nextSets },
        effort: effortPatch
          ? { ...previous.effort, [item.id]: { ...(previous.effort?.[item.id] || {}), ...effortPatch } }
          : previous.effort,
      }),
      () => saveWorkoutSets(item.id, { sets: nextSets, rpe: effortPatch?.rpe, pain: effortPatch?.pain }),
      // Marcar y desmarcar no debe reescribir cuando empezo la sesion — ver `keepStart` en
      // `useWorkoutSession`. `debounce`: corregir una serie hecha espera a que el socio pare de tocar.
      { keepStart: true, key: item.id, debounce },
    );

    // El descanso se ofrece al terminar una serie que no es la ultima. Despues de la ultima no:
    // el ejercicio se acabo, y una cuenta atras ahi solo estorba para pasar al siguiente.
    if (next > current && item.restSeconds && next < item.sets) {
      setRest({
        endsAt: Date.now() + item.restSeconds * 1000,
        total: item.restSeconds,
        name: item.exerciseName,
        itemId: item.id,
      });
    }

    // Al desmarcar, el descanso de ese ejercicio deja de tener sentido: contaba el reposo de una
    // serie que ya no consta. Al completarlo tampoco — con la ultima serie o con "Terminar" en mitad
    // del descanso, la barra seguia contando debajo de una tarjeta que ya decia "Hecho". Por id y no
    // por nombre: el mismo ejercicio en dos rutinas de hoy se cortaria el descanso el uno al otro.
    if (next < current || next >= item.sets) {
      setRest((currentRest) => (currentRest?.itemId === item.id ? null : currentRest));
    }
  };

  const resetSession = () => {
    setRest(null);
    setDrafts({});
    updateSession(
      // "La vez pasada" no es de hoy: reiniciar no la borra.
      (previous) => ({
        date: todayIso(),
        startedAt: null,
        lastSetAt: null,
        sets: {},
        details: {},
        effort: {},
        previous: previous.previous || {},
      }),
      resetWorkoutSession,
      { dropPending: true },
    );
  };

  return (
    <>
      <SessionCard
        summary={summary}
        startedAt={session.startedAt}
        lastSetAt={session.lastSetAt}
        onReset={resetSession}
        soundOn={soundOn}
        onToggleSound={() => {
          const next = !soundOn;
          setSoundEnabled(next);
          setSoundOn(next);
        }}
        unit={weightUnit}
        onUnitChange={changeWeightUnit}
      />

      {groupedRoutines.map(({ routine, todayItems, otherDays }) => (
        <RoutineCard
          key={routine.id}
          routine={routine}
          todayItems={todayItems}
          otherDays={otherDays}
          session={session}
          drafts={drafts}
          onDraftsChange={updateDrafts}
          onSaveExercise={saveExercise}
          unit={weightUnit}
          injuredZones={injuredZones}
        />
      ))}

      {/* Hueco para que la barra de descanso, que va fija abajo, no tape el ultimo ejercicio. */}
      {rest ? <div className="h-24" aria-hidden="true" /> : null}

      <RestBar rest={rest} onDismiss={() => setRest(null)} />
    </>
  );
}

/**
 * La sesion de este socio y la forma de cambiarla.
 *
 * `memberId` no existe en el primer render — llega con `/me/summary` —, asi que el estado se ajusta
 * durante el render cuando cambia. Con un efecto en su lugar, el primer pintado mostraria la sesion
 * vacia y las series ya marcadas apareceria un fotograma despues, que se ve como un parpadeo.
 *
 * Se pinta primero la cache y se pide el servidor despues, por lo mismo: la cache llega en el primer
 * render y la red no. Cuando el servidor contesta, su version gana y se reescribe la cache; si no
 * contesta, el socio entrena con lo que tenia y el marcado se sube con el siguiente toque.
 */
function useWorkoutSession(memberId) {
  const [state, setState] = useState(() => ({ memberId, session: loadWorkoutSession(memberId) }));

  if (state.memberId !== memberId) {
    setState({ memberId, session: loadWorkoutSession(memberId) });
  }

  useEffect(() => {
    if (!memberId) {
      return undefined;
    }

    let cancelled = false;

    fetchWorkoutSession().then((result) => {
      // Sin red no se toca nada: la cache ya esta pintada y es lo mejor que se tiene.
      if (cancelled || !result.ok) {
        return;
      }

      const session = sessionFromServer(result.session);
      saveWorkoutSession(memberId, session);
      setState({ memberId, session });
    });

    return () => {
      cancelled = true;
    };
  }, [memberId]);

  // Las peticiones en curso y las correcciones que esperan su turno (ver `update`).
  const syncQueue = useRef({ tail: Promise.resolve(), pending: 0, timers: new Map() });

  // Lo que esperaba se manda ya si el socio bloquea el telefono, cambia de app o de pestana: si no, una
  // correccion hecha justo antes se quedaria solo en este telefono.
  useEffect(() => {
    const queue = syncQueue.current;
    const flush = () => {
      for (const [key, timer] of queue.timers) {
        clearTimeout(timer.id);
        queue.timers.delete(key);
        timer.send();
      }
    };
    const onVisibility = () => {
      if (document.visibilityState === "hidden") flush();
    };

    document.addEventListener("visibilitychange", onVisibility);
    return () => {
      document.removeEventListener("visibilitychange", onVisibility);
      flush();
    };
  }, []);

  /**
   * Cambia la sesion en local y la sube.
   *
   * Optimista a proposito: el boton responde al instante y la peticion va detras. Es el orden correcto
   * para esta pantalla porque el estado que se manda es absoluto ("voy por la 3"), asi que un fallo no
   * deja nada a medias — el siguiente marcado corrige, y si no lo hay, lo tiene la cache.
   */
  const update = (mutate, sync, { keepStart = false, key = null, debounce = false, dropPending = false } = {}) => {
    const session = mutate(state.session);
    // Se guarda aqui, en la accion, y no en un efecto: en un efecto habria que vigilar que no se
    // escriba la sesion de un socio bajo la clave de otro cuando cambia `memberId`.
    saveWorkoutSession(memberId, session);
    setState({ memberId, session });

    if (!sync) {
      return;
    }

    const queue = syncQueue.current;
    // Lo que esperaba de este ejercicio ya no hace falta: cada guardado manda su estado completo, asi
    // que el nuevo lo incluye. "Reiniciar" descarta todo lo que esperaba.
    for (const [pendingKey, timer] of queue.timers) {
      if (dropPending || pendingKey === key) {
        clearTimeout(timer.id);
        queue.timers.delete(pendingKey);
      }
    }

    const reconcile = (result) => {
      queue.pending -= 1;
      // Solo la ultima respuesta cuenta: con otra peticion detras (o una correccion esperando), esta ya
      // es vieja y pintarla haria saltar la pantalla hacia atras hasta que llegue la siguiente.
      if (!result?.ok || queue.pending > 0 || queue.timers.size > 0) {
        return;
      }

      // Lo que diga el servidor manda: si el socio marco algo en otro telefono, aparece aqui.
      const confirmed = sessionFromServer(result.session);

      // ...salvo el inicio del cronometro. El servidor lo deriva de las series que siguen vivas
      // (`BuildSession`: el minimo `CompletedAt`), asi que desmarcar la serie mas antigua del dia lo
      // mueve hacia adelante, y desmarcar la ultima que quedaba lo borra. El socio ve entonces que
      // "llevas 12:34" salta o desaparece por haberse corregido un toque — que es justo cuando mas
      // molesta. Dentro de un mismo dia el comienzo real no puede retrasarse, asi que se conserva el
      // local cuando es anterior.
      //
      // `Reiniciar` no pide esto (`keepStart` queda en false) y es lo unico que debe poder borrarlo.
      const startedAt =
        keepStart && session.startedAt
          ? Math.min(session.startedAt, confirmed.startedAt ?? session.startedAt)
          : confirmed.startedAt;

      const reconciled = { ...confirmed, startedAt };
      saveWorkoutSession(memberId, reconciled);
      setState({ memberId, session: reconciled });
    };

    const send = () => {
      queue.pending += 1;
      // En cola, una peticion detras de otra: el servidor las aplica en el orden en que se tocaron. Con
      // peticiones en paralelo, "subir a 42,5" podia llegar despues de "subir a 45" y quedar guardado.
      queue.tail = queue.tail
        .then(() => sync())
        .catch(() => ({ ok: false }))
        .then(reconcile);
    };

    // Corregir una serie hecha a toques de +/− espera a que el socio pare (600 ms): cada toque era una
    // peticion, y la respuesta de un toque viejo devolvia el numero a un valor anterior.
    if (debounce && key) {
      queue.timers.set(key, {
        id: setTimeout(() => {
          queue.timers.delete(key);
          send();
        }, 600),
        send,
      });
    } else {
      send();
    }
  };

  return [state.session, update];
}

/** El resumen de arriba: cuanto llevas, cuanto falta y cuanto tiempo llevas dentro. */
function SessionCard({ summary, startedAt, lastSetAt, onReset, soundOn, onToggleSound, unit, onUnitChange }) {
  const elapsed = useElapsedSeconds(startedAt, summary.isComplete ? lastSetAt : null, summary.isComplete);

  if (summary.exercises === 0) {
    return null;
  }

  return (
    <section
      id="workout-summary"
      className={`mt-5 scroll-mt-32 overflow-hidden rounded-2xl border shadow-sm transition-colors ${
        summary.isComplete
          ? "border-emerald-300 bg-emerald-50 dark:border-emerald-800 dark:bg-emerald-950/40"
          : "border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900"
      }`}
    >
      <div className="flex items-center gap-4 p-5 sm:gap-6 sm:p-6">
        <ProgressRing percent={summary.percent} isComplete={summary.isComplete}>
          <span className="text-lg font-black leading-none sm:text-xl">{summary.percent}%</span>
        </ProgressRing>

        <div className="min-w-0 flex-1">
          <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
            Tu entrenamiento de hoy
          </p>
          <p className="mt-1 text-xl font-black sm:text-2xl">
            {summary.isComplete ? "¡Rutina completada!" : `${summary.doneExercises} de ${summary.exercises} ejercicios`}
          </p>
          <p className="mt-0.5 text-sm text-slate-500 dark:text-slate-400">
            {summary.doneSets} de {summary.sets} series
            {startedAt ? ` · ${formatClock(elapsed)}` : ""}
          </p>
          {/* La unidad va aqui, una vez para todo el entrenamiento: antes se repetia en cada ejercicio, y
              es una preferencia que se elige una vez y no se toca mas. */}
          <div className="mt-2 flex items-center gap-2">
            <span className="text-xs text-slate-500 dark:text-slate-400">Peso en</span>
            <UnitToggle unit={unit} onChange={onUnitChange} />
          </div>
        </div>

        {/* Silenciar es del socio, no del gimnasio: la misma pantalla se usa en una sala llena a las
            seis de la tarde y en una vacia a las once de la noche. */}
        <button
          type="button"
          onClick={onToggleSound}
          aria-pressed={soundOn}
          aria-label={soundOn ? "Silenciar el aviso al terminar un ejercicio" : "Activar el aviso al terminar un ejercicio"}
          title={soundOn ? "Sonido activado" : "Sonido silenciado"}
          className="flex h-10 w-10 shrink-0 self-start items-center justify-center rounded-xl border border-slate-200 text-slate-500 transition hover:bg-slate-100 hover:text-slate-700 dark:border-slate-700 dark:text-slate-400 dark:hover:bg-slate-800 dark:hover:text-slate-200"
        >
          <SpeakerIcon muted={!soundOn} className="h-5 w-5" />
        </button>
      </div>

      {/* La barra repite el dato del anillo a proposito: en un telefono estrecho el anillo queda
          pequeno, y una barra de lado a lado se lee de un vistazo entre serie y serie. */}
      <div className="h-1.5 w-full bg-slate-100 dark:bg-slate-800">
        <div
          className={`h-full rounded-r-full transition-[width] duration-500 ease-out ${
            summary.isComplete ? "bg-emerald-500" : "bg-emerald-500/80"
          }`}
          style={{ width: `${summary.percent}%` }}
        />
      </div>

      {startedAt ? (
        <div className="flex items-center justify-between gap-3 px-5 py-3 sm:px-6">
          <p className="text-xs text-slate-500 dark:text-slate-400">
            {summary.isComplete
              ? `Terminaste en ${formatClock(elapsed)}. Buen trabajo.`
              : "Marca cada serie a medida que la terminas."}
          </p>
          <button
            type="button"
            onClick={onReset}
            className="shrink-0 rounded-lg px-2.5 py-1.5 text-xs font-semibold text-slate-500 underline-offset-2 transition hover:bg-slate-100 hover:text-slate-700 hover:underline dark:text-slate-400 dark:hover:bg-slate-800 dark:hover:text-slate-200"
          >
            Reiniciar
          </button>
        </div>
      ) : null}
    </section>
  );
}

const ringRadius = 19;
const ringLength = 2 * Math.PI * ringRadius;

function ProgressRing({ percent, isComplete, children }) {
  return (
    <div
      className="relative shrink-0"
      role="progressbar"
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={percent}
      aria-label="Progreso del entrenamiento de hoy"
    >
      {/* -rotate-90 para que el trazo empiece arriba y no a las 3 en punto. */}
      <svg viewBox="0 0 44 44" className="h-16 w-16 -rotate-90 sm:h-20 sm:w-20">
        <circle
          cx="22"
          cy="22"
          r={ringRadius}
          fill="none"
          strokeWidth="4"
          className="stroke-slate-200 dark:stroke-slate-800"
        />
        <circle
          cx="22"
          cy="22"
          r={ringRadius}
          fill="none"
          strokeWidth="4"
          strokeLinecap="round"
          strokeDasharray={ringLength}
          strokeDashoffset={ringLength * (1 - Math.min(percent, 100) / 100)}
          className={`transition-[stroke-dashoffset] duration-500 ease-out ${
            isComplete ? "stroke-emerald-500" : "stroke-emerald-500/90"
          }`}
        />
      </svg>
      <div className="absolute inset-0 flex items-center justify-center">{children}</div>
    </div>
  );
}

/**
 * Los segundos que lleva la sesion. Al terminar el numero pasa a ser el resultado, y se mide hasta
 * `endedAt` (la ultima serie), no hasta ahora.
 *
 * Antes solo se dejaba de actualizar: el ultimo calculo era "ahora - inicio", y como esta tarjeta se
 * desmonta al cambiar a "Mi rendimiento", al volver se recalculaba con la hora nueva y el tiempo de
 * una rutina terminada seguia creciendo. Lo mismo al recargar o abrirla en otro telefono.
 */
function useElapsedSeconds(startedAt, endedAt, isFrozen) {
  const [seconds, setSeconds] = useState(0);

  useEffect(() => {
    if (!startedAt) {
      setSeconds(0);
      return undefined;
    }

    if (isFrozen && endedAt) {
      setSeconds(Math.max(0, Math.floor((endedAt - startedAt) / 1000)));
      return undefined;
    }

    // Se recalcula desde `startedAt` en cada tic en lugar de sumar uno: el telefono se bloquea entre
    // series y el navegador frena los temporizadores de una pestana en segundo plano, asi que un
    // contador que suma llegaria corto justo cuando el socio vuelve a mirarlo.
    const compute = () => setSeconds(Math.floor((Date.now() - startedAt) / 1000));
    compute();

    // Terminada pero sin hora de la ultima serie: solo pasa con una cache de antes de este cambio, y
    // el servidor la reemplaza en cuanto contesta. Mientras, se queda quieta como antes.
    if (isFrozen) {
      return undefined;
    }

    const id = setInterval(compute, 1000);
    return () => clearInterval(id);
  }, [startedAt, endedAt, isFrozen]);

  return seconds;
}

/**
 * Agrupa las rutinas vigentes que comparten el mismo periodo (misma fecha de inicio y fin).
 *
 * Cuando un entrenador asigna ejercicios en momentos distintos para el mismo periodo, el backend
 * crea registros de rutina independientes. Para el socio es un solo plan de entrenamiento:
 * agruparlas por periodo evita tarjetas duplicadas con la misma fecha y muestra todos los
 * ejercicios de hoy en una sola lista consecutiva (1, 2, 3...).
 */
export function groupRoutinesByPeriod(routines, today) {
  const groups = new Map();

  for (const routine of routines || []) {
    const key = `${routine.startDate}_${routine.endDate}`;
    if (!groups.has(key)) {
      groups.set(key, []);
    }
    groups.get(key).push(routine);
  }

  return Array.from(groups.values())
    .map((periodRoutines) => {
      const first = periodRoutines[0];
      const uniqueNames = [...new Set(periodRoutines.map((r) => r.name?.trim()).filter(Boolean))];
      const uniqueTrainers = [
        ...new Set(periodRoutines.map((r) => r.trainerName?.trim()).filter(Boolean)),
      ];
      const uniqueNotes = [...new Set(periodRoutines.map((r) => r.notes?.trim()).filter(Boolean))];

      // Cada ejercicio lleva cuando se asigno su rutina: la propuesta de peso lo compara con la fecha de
      // "la vez pasada" (ver `suggestedSet`).
      const todayItems = periodRoutines.flatMap((r) =>
        (r.exercises || [])
          .filter((item) => !item.date || item.date === today)
          .map((item) => ({ ...item, routineCreatedAt: r.createdAt ?? null }))
      );

      const allOtherDays = Array.from(
        new Set(periodRoutines.flatMap((r) => r.days || []))
      )
        .filter((day) => day !== today)
        .sort();

      const otherDays = allOtherDays
        .map((day) => ({
          day,
          items: periodRoutines.flatMap((r) =>
            (r.exercises || []).filter((item) => item.date === day)
          ),
        }))
        .filter((group) => group.items.length > 0);

      const consolidatedRoutine = {
        id: periodRoutines.map((r) => r.id).join("_"),
        name: uniqueNames.join(" · ") || first.name,
        startDate: first.startDate,
        endDate: first.endDate,
        trainerName: uniqueTrainers.join(" · ") || null,
        notes: uniqueNotes.join("\n\n") || null,
      };

      return {
        routine: consolidatedRoutine,
        todayItems,
        otherDays,
      };
    })
    .filter((group) => group.todayItems.length > 0 || group.otherDays.length > 0);
}

/** Una rutina vigente: lo de hoy abierto, y los otros dias que cubre plegados debajo. */
function RoutineCard({ routine, todayItems, otherDays, session, drafts, onDraftsChange, onSaveExercise, unit, injuredZones = [] }) {
  const [showOtherDays, setShowOtherDays] = useState(false);

  return (
    <section className="mt-5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm sm:p-6 dark:border-slate-800 dark:bg-slate-900">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <h2 className="text-lg font-bold sm:text-xl">{routine.name}</h2>
        <span className="rounded-full bg-emerald-100 px-3 py-1 text-xs font-bold text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
          Vigente hoy
        </span>
      </div>
      <p className="mt-1 text-sm text-slate-500 dark:text-slate-400">
        {formatDate(routine.startDate)}
        {routine.endDate !== routine.startDate ? ` → ${formatDate(routine.endDate)}` : ""}
        {routine.trainerName ? ` · ${routine.trainerName}` : ""}
      </p>

      {routine.notes ? (
        <p className="mt-3 whitespace-pre-line rounded-xl bg-slate-50 px-4 py-3 text-sm text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          {routine.notes}
        </p>
      ) : null}

      <ul className="mt-4 space-y-3">
        {todayItems.map((item, index) => (
          <ExerciseCard
            key={item.id}
            item={item}
            order={index + 1}
            done={completedSets(session, item)}
            isDone={isExerciseDone(session, item)}
            session={session}
            drafts={drafts[item.id]}
            onDraftsChange={onDraftsChange}
            onSaveExercise={onSaveExercise}
            unit={unit}
            injuredZones={injuredZones}
          />
        ))}
      </ul>

      {otherDays.length > 0 ? (
        <div className="mt-4 border-t border-slate-100 pt-3 dark:border-slate-800">
          <button
            type="button"
            onClick={() => setShowOtherDays((current) => !current)}
            aria-expanded={showOtherDays}
            className="flex w-full items-center justify-between gap-2 rounded-lg px-1 py-2 text-sm font-semibold text-slate-600 transition hover:bg-slate-50 dark:text-slate-300 dark:hover:bg-slate-800/60"
          >
            <span>
              Otros dias de esta rutina
              <span className="ml-1.5 font-normal text-slate-400">({otherDays.length})</span>
            </span>
            <span aria-hidden="true" className={`transition-transform ${showOtherDays ? "rotate-180" : ""}`}>
              ▾
            </span>
          </button>

          {/* Plegados por defecto: lo unico que el socio puede hacer hoy es lo de hoy, y en un
              telefono la rutina del mes empuja el entrenamiento de hoy fuera de la pantalla. */}
          {showOtherDays ? (
            <div className="mt-2 space-y-4">
              {otherDays.map((group) => (
                <div key={group.day}>
                  <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
                    {formatDayLabel(group.day)}
                  </p>
                  <ul className="mt-2 space-y-2">
                    {group.items.map((item) => (
                      <li
                        key={item.id}
                        className="flex items-center gap-3 rounded-xl border border-slate-100 p-2.5 opacity-70 dark:border-slate-800"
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
                          </p>
                        </div>
                      </li>
                    ))}
                  </ul>
                </div>
              ))}
            </div>
          ) : null}
        </div>
      ) : null}
    </section>
  );
}

/**
 * Un ejercicio de hoy. Es la pieza con la que el socio interactua: cada serie es un boton y el
 * ejercicio se da por hecho cuando estan todas.
 */
function ExerciseCard({ item, order, done, isDone, session, drafts, onDraftsChange, onSaveExercise, unit, injuredZones = [] }) {
  // La animacion se pide al tocarla, no al pintar la tarjeta. ExerciseMedia descarga el archivo
  // entero con el token para poder pintarlo (el endpoint esta autenticado y un <video src> no manda
  // la cabecera), asi que reproducirlas todas de golpe serian ocho descargas de hasta 3 MB nada mas
  // abrir el entrenamiento, con el socio en los datos del movil o en el wifi del gimnasio.
  const [showDetail, setShowDetail] = useState(false);
  // Un ejercicio terminado se minimiza; esto lo vuelve a abrir para repasar sus series (en solo
  // lectura, el ejercicio sigue cerrado) o avisar dolor despues de terminar.
  const [showFinishedSets, setShowFinishedSets] = useState(false);
  const hasAnimation = Boolean(item.animationUrl);
  const adaptedZones = item.isModifiable
    ? matchingZones(item.contraindications || [], injuredZones)
    : [];

  return (
    <li
      id={`exercise-${item.id}`}
      // El encabezado de la app va fijo arriba: sin este margen, el avance automatico dejaria el nombre
      // del ejercicio debajo de el.
      className={`scroll-mt-32 overflow-hidden rounded-2xl border transition-colors ${
        isDone
          ? "border-emerald-300 bg-emerald-50/60 dark:border-emerald-800/70 dark:bg-emerald-950/25"
          : "border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900"
      }`}
    >
      <div className="flex gap-3 p-3">
        <div className="relative shrink-0">
          {/* Con animacion la miniatura es el disparador, que es donde el socio va a tocar: la foto
              del ejercicio con un triangulo encima se lee como "esto se reproduce" sin una etiqueta
              que explique nada. Sin animacion se queda como estaba, sin nada que tocar. */}
          <ExerciseMedia
            url={item.imageUrl}
            alt={item.exerciseName}
            emptyLabel="—"
            className={`h-16 w-16 rounded-xl object-cover transition sm:h-20 sm:w-20 ${
              isDone ? "opacity-60" : ""
            }`}
          />
          {/* Terminado, la tarjeta queda minimizada: la miniatura ya no reproduce nada. */}
          {hasAnimation && !isDone ? (
            <button
              type="button"
              onClick={() => setShowDetail((current) => !current)}
              aria-expanded={showDetail}
              aria-label={
                showDetail
                  ? `Ocultar como se hace ${item.exerciseName}`
                  : `Ver como se hace ${item.exerciseName}`
              }
              className="absolute inset-0 flex items-center justify-center rounded-xl bg-slate-900/35 text-white transition hover:bg-slate-900/50 active:scale-95"
            >
              <span
                aria-hidden="true"
                className="flex h-7 w-7 items-center justify-center rounded-full bg-white/90 text-slate-900 shadow-sm"
              >
                {showDetail ? <PauseIcon className="h-3.5 w-3.5" /> : <PlayIcon className="ml-0.5 h-3.5 w-3.5" />}
              </span>
            </button>
          ) : null}
          <span
            className={`absolute -left-1 -top-1 flex h-5 w-5 items-center justify-center rounded-full text-[10px] font-black ${
              isDone
                ? "bg-emerald-600 text-white"
                : "bg-slate-200 text-slate-600 dark:bg-slate-700 dark:text-slate-200"
            }`}
            aria-hidden="true"
          >
            {isDone ? <CheckIcon className="h-3 w-3" /> : order}
          </span>
        </div>

        <div className="min-w-0 flex-1">
          <p className={`font-semibold leading-tight ${isDone ? "text-slate-500 dark:text-slate-400" : ""}`}>
            {item.exerciseName}
          </p>

          <div className="mt-1.5 flex flex-wrap items-center gap-1.5">
            <Chip>{item.sets} x {item.reps}</Chip>
            {item.targetWeightKg ? <Chip>{formatWeight(item.targetWeightKg, unit)} sugerido</Chip> : null}
            {item.primaryMuscleGroup ? <Chip>{item.primaryMuscleGroup}</Chip> : null}
            {item.restSeconds ? <Chip>descanso {item.restSeconds}s</Chip> : null}
            {adaptedZones.length > 0 ? (
              <span className="rounded-md border border-amber-200 bg-amber-50 px-2 py-0.5 text-xs font-semibold text-amber-800 dark:border-amber-800/70 dark:bg-amber-950/40 dark:text-amber-200">
                Adaptado para cuidar tu {formatCareZones(adaptedZones)}
              </span>
            ) : null}
          </div>

          {isDone ? (
            <button
              type="button"
              onClick={() => setShowFinishedSets((current) => !current)}
              aria-expanded={showFinishedSets}
              className="mt-2 inline-flex items-center gap-1 rounded-full px-1 py-1 text-xs font-semibold text-emerald-700 transition hover:text-emerald-800 dark:text-emerald-300 dark:hover:text-emerald-200"
            >
              {showFinishedSets ? "Ocultar series" : "Ver series"}
              <svg
                viewBox="0 0 20 20"
                aria-hidden="true"
                className={`h-3.5 w-3.5 transition-transform ${showFinishedSets ? "rotate-180" : ""}`}
                fill="none"
                stroke="currentColor"
                strokeWidth="2"
              >
                <path d="m5 8 5 5 5-5" strokeLinecap="round" strokeLinejoin="round" />
              </svg>
            </button>
          ) : null}

          {/* Un ejercicio terminado se minimiza a imagen, nombre y estos datos: lo que queda por hacer
              es lo que importa, y una lista larga de tarjetas ya hechas lo empujaba fuera de la pantalla.
              Lo de aqui abajo (maquina, notas, avisos, detalle y series) solo se ve mientras se hace. */}
          {!isDone ? (
            <>
              {/* Segundo disparador, solo cuando no hay animacion. Con animacion la miniatura ya abre el
                  mismo panel y un enlace mas al lado seria dos controles para lo mismo; sin ella la
                  miniatura no es pulsable y la foto grande no tendria por donde abrirse. Sin foto no hay
                  nada que abrir: el mapa de musculos se quito porque la foto ya los pinta. */}
              {!hasAnimation && item.imageUrl ? (
                <button
                  type="button"
                  onClick={() => setShowDetail((current) => !current)}
                  aria-expanded={showDetail}
                  className="mt-1.5 text-xs font-semibold text-emerald-700 underline-offset-2 hover:underline dark:text-emerald-300"
                >
                  {showDetail ? "Ocultar" : "Ver imagen del ejercicio"}
                </button>
              ) : null}

              {/* La maquina con su codigo y su zona: es lo que HU-13 pide para poder encontrarla. */}
              {item.machines.length > 0 ? (
                <p className="mt-1.5 truncate text-xs text-slate-500 dark:text-slate-400">
                  {item.machines[0].name}
                  {item.machines[0].internalCode ? ` · ${item.machines[0].internalCode}` : ""}
                  {item.machines[0].zone ? ` · ${item.machines[0].zone}` : ""}
                </p>
              ) : null}

              {item.notes ? (
                <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">{item.notes}</p>
              ) : null}

              {/* HU-14: la maquina esta en mantenimiento o fuera de servicio. Con alternativa se nombra;
                  sin ella, 9.2 pide que se le diga que consulte con su entrenador. */}
              {!item.machineAvailable ? (
                <p className="mt-1.5 rounded-lg bg-rose-50 px-2 py-1 text-xs font-semibold text-rose-600 dark:bg-rose-950/40 dark:text-rose-300">
                  Maquina no disponible ·{" "}
                  {item.alternativeExerciseName
                    ? `haz ${item.alternativeExerciseName}`
                    : "consulta con tu entrenador"}
                </p>
              ) : null}
            </>
          ) : null}
        </div>
      </div>

      {/* A lo ancho de la tarjeta y no dentro de la miniatura: a 64 pixeles no se distingue una
          sentadilla de un peso muerto, y el punto de la animacion es justamente que se vea. Va
          debajo de la ficha y encima de las series, que es el orden en que se usa — miro como se
          hace, veo que trabajo, lo hago, lo marco. */}
      {showDetail && !isDone ? (
        <div className="space-y-3 border-t border-slate-100 px-3 pb-3 pt-3 dark:border-slate-800">
          {hasAnimation ? (
            <ExerciseMedia
              url={item.animationUrl}
              kind="animation"
              alt={`Como se hace ${item.exerciseName}`}
              className="max-h-72 w-full rounded-xl bg-slate-900 object-contain"
            />
          ) : null}

          {!hasAnimation && item.imageUrl ? (
            <ExerciseMedia
              url={item.imageUrl}
              alt={item.exerciseName}
              className="max-h-72 w-full rounded-xl bg-slate-100 object-contain dark:bg-slate-800"
            />
          ) : null}

          <button
            type="button"
            onClick={() => setShowDetail(false)}
            className="text-xs font-semibold text-slate-500 underline-offset-2 hover:underline dark:text-slate-400"
          >
            Ocultar
          </button>
        </div>
      ) : null}

      {!isDone || showFinishedSets ? (
        <SetLog
          item={item}
          done={done}
          isDone={isDone}
          session={session}
          drafts={drafts}
          onDraftsChange={onDraftsChange}
          onSaveExercise={onSaveExercise}
          unit={unit}
        />
      ) : null}
    </li>
  );
}

/**
 * El control de una cifra de la serie (peso o repeticiones): un − redondo, el valor en una pildora y un
 * + redondo, cada uno su propia pieza. Entre serie y serie, con el telefono en una mano, tocar + es
 * mucho mas facil que borrar y escribir; el valor del centro es un selector, asi que tocarlo abre la
 * lista entera (la rueda nativa en el telefono) para saltos grandes. "—" es "no lo apunto".
 */
// `lg` es la serie que toca, la que se usa con el pulgar.
const stepperSizes = {
  md: { step: "h-8 w-8 text-base", value: "h-[38px] text-sm" },
  lg: { step: "h-11 w-11 text-xl", value: "h-11 text-base" },
};
const stepperColors = {
  step: "border-slate-200 bg-white text-slate-600 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-300",
  value:
    "border-slate-200 bg-white disabled:bg-transparent disabled:text-slate-500 dark:border-slate-700 dark:bg-slate-950 dark:disabled:bg-transparent",
};

function Stepper({ options, value, onChange, disabled, label, format = formatNumber, size = "md", startAt = null }) {
  const list = value == null || options.some((option) => Math.abs(option - value) < 0.05)
    ? options
    : [...options, value].sort((a, b) => a - b);
  const selected = matchOption(list, value);
  const sizing = stepperSizes[size];

  const stepClass = `flex ${sizing.step} shrink-0 items-center justify-center rounded-full border font-bold transition active:scale-90 disabled:opacity-40 ${stepperColors.step}`;

  return (
    <div className="flex w-full min-w-0 max-w-xs items-center gap-1">
      <button
        type="button"
        onClick={() => onChange(stepOption(list, selected, -1))}
        disabled={disabled || selected == null}
        aria-label={`Bajar ${label}`}
        className={stepClass}
      >
        −
      </button>
      <select
        value={selected ?? ""}
        onChange={(event) => onChange(event.target.value === "" ? null : Number(event.target.value))}
        disabled={disabled}
        aria-label={label}
        className={`${sizing.value} min-w-0 flex-1 appearance-none rounded-full border px-1 text-center font-semibold tabular-nums ${stepperColors.value}`}
      >
        {/* Sin dato: en el peso, cualquier ejercicio con el propio cuerpo. */}
        <option value="">—</option>
        {list.map((option) => (
          <option key={option} value={option}>
            {format(option)}
          </option>
        ))}
      </select>
      <button
        type="button"
        // Sin valor, el primer "+" va a `startAt` (la barra vacia, por ejemplo) y no al primero de la lista.
        onClick={() => onChange(selected == null && startAt != null ? matchOption(list, startAt) : stepOption(list, selected, 1))}
        disabled={disabled}
        aria-label={`Subir ${label}`}
        className={stepClass}
      >
        +
      </button>
    </div>
  );
}

/** El peso: siempre recibe y devuelve kilos; la unidad solo cambia lo que se ve y los saltos. */
function WeightPicker({ valueKg, unit, disabled, label, onChange, size, equipment }) {
  return (
    <Stepper
      options={weightOptions(unit)}
      value={toDisplay(valueKg, unit)}
      onChange={(value) => onChange(fromDisplay(value, unit))}
      disabled={disabled}
      label={label}
      size={size}
      startAt={startingWeight(equipment, unit)}
    />
  );
}

// Repeticiones de 1 a 50: de a una, que es como se cuentan.
const repOptions = Array.from({ length: 50 }, (unused, index) => index + 1);

// Segundos para los ejercicios por tiempo (plancha, isometricos): de 5 en 5 hasta 5 minutos. Con las
// repeticiones de 1 a 50 una plancha de 60s no se podia apuntar.
const secondOptions = Array.from({ length: 60 }, (unused, index) => (index + 1) * 5);

/**
 * Si el ejercicio se mide en tiempo y no en repeticiones: el entrenador escribe "45s" o "30-45 seg" en
 * Repeticiones. La serie se guarda igual (el numero va en `reps`); solo cambia como se lee.
 */
function isTimed(item) {
  return /^\s*\d+(\s*-\s*\d+)?\s*(s|seg|segs|segundos?)\s*$/i.test(String(item?.reps ?? ""));
}

/** kg / lb para todo el entrenamiento. Se recuerda en el telefono (ver weightUnits.js). */
function UnitToggle({ unit, onChange }) {
  return (
    <div className="flex rounded-lg border border-slate-200 p-0.5 dark:border-slate-700" role="group" aria-label="Unidad de peso">
      {["kg", "lb"].map((option) => (
        <button
          key={option}
          type="button"
          onClick={() => onChange(option)}
          aria-pressed={unit === option}
          className={`h-7 rounded-md px-2.5 text-xs font-bold transition ${
            unit === option
              ? "bg-slate-900 text-white dark:bg-white dark:text-slate-900"
              : "text-slate-500 hover:text-slate-700 dark:text-slate-400 dark:hover:text-slate-200"
          }`}
        >
          {option}
        </button>
      ))}
    </div>
  );
}


/** "45 kg × 8", "12 reps", "45 s" o "45 kg": lo que dice una serie, en la unidad de la pantalla. */
function describeSet(row, unit, item) {
  const weight = row.weightKg != null ? formatWeight(row.weightKg, unit) : null;
  const timed = isTimed(item);
  if (weight && row.reps != null) return timed ? `${weight} · ${row.reps} s` : `${weight} × ${row.reps}`;
  if (row.reps != null) return timed ? `${row.reps} s` : `${row.reps} reps`;
  return weight || "Sin datos";
}

/**
 * Si en este ejercicio se apunta peso. En los de peso corporal, cardio o banda no: el selector se quedaba
 * en "—" y solo estorbaba. Salvo que haya peso en juego igual (dominadas con lastre): sugerido por el
 * entrenador, apuntado hoy o la vez pasada, o elegido ahora.
 */
function tracksWeight(session, item, drafts = {}) {
  if (!unloadedEquipment.has(item.equipmentCategory)) return true;
  const hasWeight = (set) => set?.weightKg != null;
  return (
    item.targetWeightKg != null ||
    (session.details?.[item.id] || []).some(hasWeight) ||
    (session.previous?.[item.exerciseId]?.sets || []).some(hasWeight) ||
    Object.values(drafts).some(hasWeight)
  );
}

/**
 * El peso al que conviene subir, o null: si la vez pasada hizo todas las series que hoy le tocan, cada
 * una con el tope de repeticiones (el 10 de "8-10"), el siguiente peso del selector sobre el mejor de ese
 * dia. Es la sobrecarga progresiva que el entrenador haria a mano; aqui solo se propone, no se aplica.
 */
function progressionWeight(previous, item, unit) {
  const sets = previous?.sets || [];
  const top = Math.max(...(String(item.reps || "").match(/\d+/g) || []).map(Number));
  if (!Number.isFinite(top) || sets.length < item.sets) return null;
  if (!sets.every((set) => set.reps != null && set.reps >= top && set.weightKg != null)) return null;

  const best = toDisplay(Math.max(...sets.map((set) => set.weightKg)), unit);
  const up = stepOption(weightOptions(unit), best, 1);
  return up > best ? fromDisplay(up, unit) : null;
}

/** Peso y repeticiones de una serie, uno debajo del otro: asi cada selector tiene ancho para el pulgar. */
function SetFields({ row, item, unit, size, showWeight = true, onChange }) {
  const labelClass = "text-xs font-semibold text-slate-500 dark:text-slate-400";
  const timed = isTimed(item);
  return (
    <div className="grid grid-cols-[5.5rem_minmax(0,1fr)] items-center gap-x-3 gap-y-2">
      {showWeight ? (
        <>
          <span className={labelClass}>Peso ({unit})</span>
          <WeightPicker
            valueKg={row.weightKg}
            unit={unit}
            size={size}
            equipment={item.equipmentCategory}
            label={`peso de la serie ${row.setNumber} de ${item.exerciseName}`}
            onChange={(weightKg) => onChange("weightKg", weightKg)}
          />
        </>
      ) : null}
      <span className={labelClass}>{timed ? "Segundos" : "Repeticiones"}</span>
      <Stepper
        options={timed ? secondOptions : repOptions}
        value={row.reps}
        size={size}
        label={`${timed ? "segundos" : "repeticiones"} de la serie ${row.setNumber} de ${item.exerciseName}`}
        onChange={(reps) => onChange("reps", reps)}
      />
    </div>
  );
}

/**
 * Las series de un ejercicio, con su peso y sus repeticiones.
 *
 * Solo la serie que toca va abierta, con los selectores grandes y un boton ancho "Hecha": entre serie y
 * serie el socio mira una cosa, no una tabla. Antes todas las filas llevaban sus dos selectores y su
 * boton, y en un ejercicio de cuatro series eran 28 controles juntos para encontrar el de ahora. Las
 * hechas y las que faltan quedan en una linea con su valor; tocarla la abre para corregirla (una hecha
 * se guarda en el acto) o para ajustar de antemano una que falta.
 *
 * Cada serie trae propuesto lo mas probable (lo de la anterior, el peso que sugirio el entrenador o lo
 * de la vez pasada), asi que lo normal es tocar "Hecha" y nada mas. La ultima hecha se puede desmarcar
 * desde su linea. Un ejercicio terminado queda cerrado (ver la nota del 1 de noviembre); el aviso de
 * dolor se puede dar despues de terminar.
 */
function SetLog({ item, done, isDone, session, drafts = {}, onDraftsChange, onSaveExercise, unit }) {
  // Una serie que no es la que toca, abierta a mano para corregirla o ajustarla.
  const [openRow, setOpenRow] = useState(null);
  const setDrafts = (change) => onDraftsChange(item.id, change);
  const saved = session.details?.[item.id] || [];
  const effort = session.effort?.[item.id] || {};
  const previous = session.previous?.[item.exerciseId];
  const rows = resolveSetRows(session, item, drafts);
  const active = isDone ? null : done + 1;
  // "Agregar peso" en un ejercicio de peso corporal: dominadas con lastre, flexiones con chaleco.
  const [addWeight, setAddWeight] = useState(false);
  const showWeight = addWeight || tracksWeight(session, item, drafts);
  // Lo que cambio en la serie que toca y arrastro a las siguientes, para ofrecer "Solo en esta":
  // { number, field, restore: { 3: 40, 4: 40 } } con el valor que tenia cada una antes.
  const [follow, setFollow] = useState(null);

  const toEntry = (row) => ({ setNumber: row.setNumber, weightKg: row.weightKg, reps: row.reps });

  // Las series ya hechas, tal como las muestra la pantalla. Una cache vieja puede traer el contador sin
  // el detalle: esas filas van sin peso.
  const doneEntries = () =>
    Array.from({ length: done }, (unused, index) => {
      const number = index + 1;
      const own = saved.find((set) => set.setNumber === number);
      return drafts[number] ? toEntry(rows[index]) : own || { setNumber: number, weightKg: null, reps: null };
    });

  const clearDrafts = (upTo) =>
    setDrafts((current) => Object.fromEntries(Object.entries(current).filter(([key]) => Number(key) > upTo)));

  const markUpTo = (number) => {
    onSaveExercise(item, rows.slice(0, number).map(toEntry));
    clearDrafts(number);
    setOpenRow(null);
    setFollow(null);
  };

  const unmarkLast = () => {
    onSaveExercise(item, doneEntries().slice(0, done - 1));
    setOpenRow(null);
    setFollow(null);
  };

  // "Repetir": las series que faltan con lo de la vez pasada, serie por serie (si hoy hay mas series que
  // entonces, las de mas repiten la ultima). Las ya hechas no se tocan.
  const repeatLastTime = () => {
    const last = previous.sets;
    setDrafts((current) => {
      const next = { ...current };
      for (let number = done + 1; number <= item.sets; number += 1) {
        const set = last.find((entry) => entry.setNumber === number) || last[last.length - 1];
        next[number] = { weightKg: set.weightKg ?? null, reps: set.reps ?? null };
      }
      return next;
    });
    setFollow(null);
  };

  // "Subir": todas las series que faltan al peso nuevo; las repeticiones quedan como estaban.
  const suggestedUp = !isDone && done === 0 ? progressionWeight(previous, item, unit) : null;
  const showSuggestedUp = suggestedUp != null && (rows[0]?.weightKg ?? 0) < suggestedUp - 0.01;
  const applySuggestedUp = () => {
    setDrafts((current) => {
      const next = { ...current };
      for (let number = 1; number <= item.sets; number += 1) {
        next[number] = { ...(next[number] || {}), weightKg: suggestedUp };
      }
      return next;
    });
    setFollow(null);
  };

  // "Solo en esta": las siguientes vuelven al valor que tenian antes del cambio y se quedan fijas ahi.
  const keepOnlyThis = () => {
    const { field, restore } = follow;
    setDrafts((current) => {
      const next = { ...current };
      for (const [number, value] of Object.entries(restore)) {
        next[number] = { ...(next[number] || {}), [field]: value };
      }
      return next;
    });
    setFollow(null);
  };

  // En una serie ya marcada, cambiar el peso o las repeticiones se guarda en el acto (corregir un error
  // de tecleo); en una por hacer queda como propuesta hasta que se marque.
  const changeField = (number, field, value) => {
    if (number <= done && !isDone) {
      onSaveExercise(
        item,
        doneEntries().map((entry) => (entry.setNumber === number ? { ...entry, [field]: value } : entry)),
        null,
        { debounce: true },
      );
      setDrafts((current) => {
        const { [number]: draft, ...rest } = current;
        if (!draft) return current;
        const { [field]: _ignored, ...others } = draft;
        return Object.keys(others).length ? { ...rest, [number]: others } : rest;
      });
      return;
    }

    // Las siguientes sin valor propio copian a la anterior, asi que cambiar la que toca las mueve a
    // todas. Es lo que se quiere casi siempre ("subo a 45 desde aqui"); el aviso lo dice y ofrece
    // dejarlo solo en esta. En una serie tocada varias veces seguidas se conserva el valor de antes del
    // primer toque.
    if (number === active) {
      const followers = rows.filter(
        (row) => row.setNumber > number && !(drafts[row.setNumber] && field in drafts[row.setNumber]),
      );
      setFollow((current) =>
        followers.length === 0
          ? null
          : current?.number === number && current.field === field
            ? current
            : { number, field, restore: Object.fromEntries(followers.map((row) => [row.setNumber, row[field]])) },
      );
    }

    setDrafts((current) => ({ ...current, [number]: { ...(current[number] || {}), [field]: value } }));
  };

  // Si las siguientes no tenian nada antes del primer toque (el primer peso del dia), no hay a que
  // volver: sin aviso.
  const followNumbers =
    follow && follow.number === active && Object.values(follow.restore).some((value) => value != null)
      ? Object.keys(follow.restore).map(Number)
      : [];
  const followValue =
    followNumbers.length > 0
      ? follow.field === "weightKg"
        ? rows[active - 1].weightKg == null
          ? "sin peso"
          : formatWeight(rows[active - 1].weightKg, unit)
        : `${rows[active - 1].reps ?? "—"} repeticiones`
      : null;

  const panelTitle = "text-[11px] font-bold uppercase tracking-[0.12em]";

  return (
    <div
      className={`border-t px-3 py-2.5 ${
        isDone
          ? "border-emerald-200/70 bg-emerald-50 dark:border-emerald-900/60 dark:bg-emerald-950/30"
          : "border-slate-100 bg-slate-50/70 dark:border-slate-800 dark:bg-slate-800/30"
      }`}
    >
      <div className="flex flex-wrap items-center justify-between gap-x-2 gap-y-1">
        <span className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
          Series
        </span>
        {previous?.sets?.length ? (
          <div className="flex w-full items-start justify-between gap-2">
            <span className="min-w-0 text-xs text-slate-500 dark:text-slate-400">
              La vez pasada ({formatDate(previous.date)}):{" "}
              {previous.sets.map((set) => describeSet(set, unit, item)).join(" · ")}
            </span>
            {!isDone ? (
              <button
                type="button"
                onClick={repeatLastTime}
                aria-label={`Repetir lo de la vez pasada en ${item.exerciseName}`}
                className="shrink-0 rounded-lg border border-emerald-300 px-2.5 py-1 text-xs font-semibold text-emerald-700 transition hover:bg-emerald-50 dark:border-emerald-800 dark:text-emerald-300 dark:hover:bg-emerald-950/40"
              >
                Repetir
              </button>
            ) : null}
          </div>
        ) : null}
        {showSuggestedUp ? (
          <div className="flex w-full items-center justify-between gap-2 rounded-lg bg-emerald-50 px-2.5 py-1.5 dark:bg-emerald-950/40">
            <span className="min-w-0 text-xs text-emerald-800 dark:text-emerald-200">
              La vez pasada completaste todas las repeticiones. ¿Subir a {formatWeight(suggestedUp, unit)}?
            </span>
            <button
              type="button"
              onClick={applySuggestedUp}
              aria-label={`Subir ${item.exerciseName} a ${formatWeight(suggestedUp, unit)}`}
              className="shrink-0 rounded-lg bg-emerald-600 px-2.5 py-1 text-xs font-bold text-white transition hover:bg-emerald-700"
            >
              Subir
            </button>
          </div>
        ) : null}
      </div>

      <ol className="mt-2 space-y-1.5">
        {rows.map((row) => {
          const number = row.setNumber;
          const isChecked = number <= done;
          const onChange = (field, value) => changeField(number, field, value);

          if (number === active) {
            return (
              <li
                key={number}
                className="rounded-xl border border-emerald-300 bg-white p-3 shadow-sm dark:border-emerald-800 dark:bg-slate-900"
              >
                <p className={`${panelTitle} text-emerald-700 dark:text-emerald-300`}>
                  Serie {number} de {item.sets}
                </p>
                <div className="mt-2.5">
                  <SetFields row={row} item={item} unit={unit} size="lg" showWeight={showWeight} onChange={onChange} />
                </div>
                {!showWeight ? (
                  <button
                    type="button"
                    onClick={() => setAddWeight(true)}
                    className="mt-2 text-xs font-semibold text-slate-500 underline-offset-2 hover:underline dark:text-slate-400"
                  >
                    + Agregar peso
                  </button>
                ) : null}
                {followValue ? (
                  <p className="mt-2.5 flex flex-wrap items-center gap-x-2 gap-y-1 rounded-lg bg-slate-50 px-2.5 py-1.5 text-xs text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
                    <span>
                      {followNumbers.length === 1
                        ? `La serie ${followNumbers[0]} tambien pasa a ${followValue}.`
                        : `Las series ${followNumbers.slice(0, -1).join(", ")} y ${followNumbers[followNumbers.length - 1]} tambien pasan a ${followValue}.`}
                    </span>
                    <button
                      type="button"
                      onClick={keepOnlyThis}
                      className="font-semibold text-emerald-700 underline-offset-2 hover:underline dark:text-emerald-300"
                    >
                      Solo en esta
                    </button>
                  </p>
                ) : null}
                <button
                  type="button"
                  onClick={() => markUpTo(number)}
                  aria-label={`Marcar serie ${number} de ${item.sets} de ${item.exerciseName}: ${describeSet(row, unit, item)}`}
                  className="mt-3 flex h-12 w-full items-center justify-center gap-2 rounded-xl bg-emerald-600 px-3 text-base font-bold text-white shadow-sm shadow-emerald-600/30 transition hover:bg-emerald-700 active:scale-[0.98]"
                >
                  <CheckIcon className="h-5 w-5 shrink-0" />
                  <span className="truncate">Hecha · {describeSet(row, unit, item)}</span>
                </button>
              </li>
            );
          }

          if (number === openRow && !isDone) {
            return (
              <li
                key={number}
                className="rounded-xl border border-slate-200 bg-white p-3 dark:border-slate-700 dark:bg-slate-900"
              >
                <div className="flex items-center justify-between gap-2">
                  <p className={`${panelTitle} text-slate-500 dark:text-slate-400`}>
                    Serie {number} · {isChecked ? "hecha" : "por hacer"}
                  </p>
                  <button
                    type="button"
                    onClick={() => setOpenRow(null)}
                    className="rounded-lg px-2 py-1 text-xs font-semibold text-emerald-700 hover:bg-emerald-50 dark:text-emerald-300 dark:hover:bg-emerald-950/40"
                  >
                    Listo
                  </button>
                </div>
                <div className="mt-2.5">
                  <SetFields row={row} item={item} unit={unit} size="md" showWeight={showWeight} onChange={onChange} />
                </div>
                {/* Solo la ultima hecha se desmarca: las series se hacen en orden ("me pase, iba por la 2"). */}
                {number === done ? (
                  <button
                    type="button"
                    onClick={unmarkLast}
                    className="mt-2.5 text-xs font-semibold text-slate-500 underline-offset-2 hover:underline dark:text-slate-400"
                  >
                    Desmarcar esta serie
                  </button>
                ) : null}
              </li>
            );
          }

          const line = (
            <>
              <span
                aria-hidden="true"
                className={`flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-xs font-bold ${
                  isChecked
                    ? "bg-emerald-600 text-white"
                    : "border border-slate-300 text-slate-400 dark:border-slate-600 dark:text-slate-500"
                }`}
              >
                {isChecked ? <CheckIcon className="h-3.5 w-3.5" /> : number}
              </span>
              <span className="w-14 shrink-0 text-xs text-slate-500 dark:text-slate-400">Serie {number}</span>
              <span
                className={`min-w-0 flex-1 truncate text-sm tabular-nums ${
                  isChecked ? "font-semibold text-slate-700 dark:text-slate-200" : "text-slate-400 dark:text-slate-500"
                }`}
              >
                {describeSet(row, unit, item)}
              </span>
            </>
          );

          if (isDone) {
            return (
              <li key={number} className="flex items-center gap-2.5 px-1 py-1">
                {line}
              </li>
            );
          }

          return (
            <li key={number}>
              <button
                type="button"
                onClick={() => setOpenRow(number)}
                aria-label={`${isChecked ? "Corregir" : "Ajustar"} serie ${number} de ${item.exerciseName}: ${describeSet(row, unit, item)}`}
                className="flex w-full items-center gap-2.5 rounded-lg px-1 py-1.5 text-left transition hover:bg-white dark:hover:bg-slate-800/60"
              >
                {line}
                <span aria-hidden="true" className="shrink-0 text-xs font-semibold text-slate-400 dark:text-slate-500">
                  Cambiar
                </span>
              </button>
            </li>
          );
        })}
      </ol>

      <div className="mt-3 flex flex-wrap items-center gap-2">
        {done > 0 ? (
          <button
            type="button"
            onClick={() => onSaveExercise(item, doneEntries(), { pain: !effort.pain })}
            aria-pressed={Boolean(effort.pain)}
            className={`inline-flex h-9 items-center gap-1 rounded-lg border px-2.5 text-xs font-semibold transition ${
              effort.pain
                ? "border-rose-300 bg-rose-50 text-rose-700 dark:border-rose-800 dark:bg-rose-950/40 dark:text-rose-300"
                : "border-slate-200 text-slate-500 hover:bg-white dark:border-slate-700 dark:text-slate-400"
            }`}
          >
            Senti dolor
            {effort.pain ? <CheckIcon className="h-3.5 w-3.5" /> : null}
          </button>
        ) : null}

        {/* Terminado no ofrece deshacer: un ejercicio hecho queda cerrado (1 de noviembre de 2026). */}
        {isDone ? (
          <span className="ml-auto rounded-xl px-3 py-2 text-sm font-bold text-emerald-700 dark:text-emerald-300">
            Hecho
          </span>
        ) : (
          // Secundario: lo principal es "Hecha" serie a serie. Esto marca las que faltan con lo que muestra
          // cada linea, para quien apunta al final.
          <button
            type="button"
            onClick={() => markUpTo(item.sets)}
            // El nombre accesible lleva el ejercicio: hay un "Terminar" por tarjeta.
            aria-label={`Terminar ${item.exerciseName}`}
            className="ml-auto h-9 rounded-lg border border-slate-300 px-3 text-xs font-semibold text-slate-600 transition hover:bg-white dark:border-slate-600 dark:text-slate-300 dark:hover:bg-slate-800"
          >
            Terminar ejercicio
          </button>
        )}
      </div>
    </div>
  );
}

function Chip({ children }) {
  return (
    <span className="rounded-md bg-slate-100 px-1.5 py-0.5 text-xs font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">
      {children}
    </span>
  );
}

/**
 * El descanso entre series, fijo abajo de la pantalla.
 *
 * Fijo y no dentro de la tarjeta del ejercicio porque el socio deja el telefono, hace otra cosa y
 * vuelve: si la cuenta atras estuviera en la tarjeta, al desplazarse un poco desapareceria.
 */
function RestBar({ rest, onDismiss }) {
  const secondsLeft = useCountdown(rest);

  useEffect(() => {
    if (!rest || secondsLeft > 0) {
      return undefined;
    }

    // Se queda unos segundos en "¡Vamos!" y se va sola: el socio ya esta con la barra en las manos y
    // no va a buscar el boton de cerrar.
    const id = setTimeout(onDismiss, 5000);
    return () => clearTimeout(id);
  }, [rest, secondsLeft, onDismiss]);

  if (!rest) {
    return null;
  }

  const isOver = secondsLeft <= 0;
  const percent = rest.total === 0 ? 0 : Math.round((secondsLeft / rest.total) * 100);

  return (
    <div className="fixed inset-x-0 bottom-0 z-30 px-3 pb-[max(0.75rem,env(safe-area-inset-bottom))]">
      <div
        className={`mx-auto max-w-3xl overflow-hidden rounded-2xl border shadow-lg backdrop-blur transition-colors ${
          isOver
            ? "border-emerald-500 bg-emerald-600/95 text-white"
            : "border-slate-700 bg-slate-900/95 text-white dark:border-slate-700"
        }`}
      >
        <div className="flex items-center gap-3 px-4 py-3">
          <div className="min-w-0 flex-1">
            <p className="text-[11px] font-bold uppercase tracking-[0.12em] opacity-70">
              {isOver ? "Descanso terminado" : "Descansa"}
            </p>
            <p className="truncate text-sm opacity-80">{rest.name}</p>
          </div>

          {/* El numero cambia cada segundo; anunciarlo seria un goteo constante en un lector de
              pantalla, asi que se oculta y el aviso util ("¡Vamos!") va en la region live de abajo. */}
          <p className="text-3xl font-black tabular-nums" aria-hidden="true">
            {isOver ? "¡Vamos!" : formatClock(secondsLeft)}
          </p>

          {/* El descanso no se puede alargar a proposito: el tiempo lo prescribe el entrenador, y un
              boton para estirarlo convierte una pauta en una sugerencia. Saltarlo si se puede — un
              descanso mas corto es decision del socio y no rompe la progresion. */}
          <button
            type="button"
            onClick={onDismiss}
            className="shrink-0 rounded-xl bg-white/15 px-3 py-2 text-sm font-bold transition hover:bg-white/25"
          >
            {isOver ? "Listo" : "Saltar"}
          </button>
        </div>

        <div className="h-1 w-full bg-white/15">
          <div
            className="h-full bg-white/80 transition-[width] duration-500 ease-linear"
            style={{ width: `${isOver ? 100 : percent}%` }}
          />
        </div>

        <p className="sr-only" aria-live="polite">
          {isOver ? `Descanso terminado, sigue con ${rest.name}` : ""}
        </p>
      </div>
    </div>
  );
}

/** Los segundos que quedan de descanso, recalculados desde la hora de fin y no restando de uno en uno. */
function useCountdown(rest) {
  const [, setTick] = useState(0);

  useEffect(() => {
    if (!rest) {
      return undefined;
    }

    // Mismo motivo que en el cronometro de la sesion: con la pantalla apagada el navegador frena los
    // temporizadores, y un contador que resta de uno en uno mentiria al volver. Cada 250 ms para que
    // el segundo cambie a tiempo y no medio segundo tarde.
    const id = setInterval(() => setTick((tick) => tick + 1), 250);
    return () => clearInterval(id);
  }, [rest]);

  // Calculado al pintar y no guardado en el estado: guardado, el primer pintado de un descanso nuevo
  // traia el 0 del anterior, y la barra salia un instante en verde con "¡Vamos!" antes de contar.
  return rest ? Math.max(0, Math.ceil((rest.endsAt - Date.now()) / 1000)) : 0;
}
