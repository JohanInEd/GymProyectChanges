import { gymDateOf, todayIso } from "./dates.js";

/**
 * Lo que el socio ya lleva hecho de su rutina de hoy: cuantas series marco en cada ejercicio y a que
 * hora empezo.
 *
 * **La fuente es el servidor** (`WorkoutSets`, via `/api/me/workout`). Hasta que existio esa tabla
 * esto vivia solo aqui, y eso significaba que el entrenador no veia nada, que cambiar de telefono
 * empezaba de cero y que borrar los datos del navegador lo borraba — es decir, que la adherencia, que
 * es la pregunta por la que un gimnasio paga, no se podia contestar.
 *
 * `localStorage` **sigue estando, ahora como cache**, y no es un resto del diseño anterior:
 *
 * - La pantalla pinta al instante lo ultimo conocido y no espera a la red. El socio abre el telefono
 *   entre serie y serie; medio segundo de spinner ahi se nota mucho mas que en cualquier otra pantalla.
 * - La wifi de un gimnasio se cae. Si el PUT falla, lo marcado se queda aqui y el socio termina de
 *   entrenar igual; se reintenta con el siguiente marcado, que manda el total y no un incremento.
 *
 * Lo que la cache **no** hace es decidir: en cuanto el servidor contesta, su version gana.
 */

const keyFor = (memberId) => `gymassist-workout-${memberId}`;

// `sets` es el contador por ejercicio (lo que pinta el anillo). `details` son las series de cada
// ejercicio con su peso y repeticiones, `effort` el esfuerzo y el dolor que aviso, y `previous` lo que
// hizo la ultima vez cada ejercicio (por id de ejercicio), para proponerle el mismo peso.
const emptySession = () => ({
  date: todayIso(),
  startedAt: null,
  lastSetAt: null,
  sets: {},
  details: {},
  effort: {},
  previous: {},
});

const asObject = (value) => (value && typeof value === "object" && !Array.isArray(value) ? value : {});

/**
 * Lo guardado de este socio, o una sesion vacia.
 *
 * Lo de ayer no se arrastra: si la fecha guardada no es la de hoy se devuelve vacia y la de ayer se
 * pierde. Es intencionado — nadie continua el entrenamiento del martes el miercoles, y guardar
 * historial sin backend seria inventar un registro que el gimnasio no puede consultar.
 */
export function loadWorkoutSession(memberId) {
  if (!memberId) {
    return emptySession();
  }

  try {
    const stored = JSON.parse(localStorage.getItem(keyFor(memberId)) || "null");

    if (!stored || stored.date !== todayIso()) {
      return emptySession();
    }

    return {
      date: stored.date,
      startedAt: typeof stored.startedAt === "number" ? stored.startedAt : null,
      lastSetAt: typeof stored.lastSetAt === "number" ? stored.lastSetAt : null,
      sets: asObject(stored.sets),
      // Una cache de antes de que se apuntara el peso no los trae: se arranca vacio y el servidor los
      // rellena al contestar.
      details: asObject(stored.details),
      effort: asObject(stored.effort),
      previous: asObject(stored.previous),
    };
  } catch {
    // JSON corrupto o localStorage bloqueado: se entrena igual, empezando en blanco.
    return emptySession();
  }
}

/**
 * La sesion del servidor en la forma que usa la pantalla.
 *
 * El backend devuelve una lista de ejercicios con su contador; aqui se quiere un mapa por id, que es
 * con lo que `completedSets` resuelve en O(1) mientras se pinta. `startedAt` y `lastSetAt` viajan como
 * fecha ISO y se pasan a milisegundos porque el cronometro compara contra `Date.now()`.
 */
export function sessionFromServer(payload) {
  const sets = {};
  const details = {};
  const effort = {};
  const previous = {};

  for (const item of payload?.exercises || []) {
    sets[item.routineExerciseId] = item.completedSets;
    details[item.routineExerciseId] = (item.sets || []).map(toSetEntry);
    effort[item.routineExerciseId] = { rpe: item.rpe ?? null, pain: Boolean(item.pain) };
  }

  for (const item of payload?.previous || []) {
    previous[item.exerciseId] = { date: item.date, sets: (item.sets || []).map(toSetEntry) };
  }

  return {
    date: payload?.date || todayIso(),
    startedAt: payload?.startedAt ? new Date(payload.startedAt).getTime() : null,
    lastSetAt: payload?.lastSetAt ? new Date(payload.lastSetAt).getTime() : null,
    sets,
    details,
    effort,
    previous,
  };
}

function toSetEntry(set) {
  return { setNumber: set.setNumber, weightKg: set.weightKg ?? null, reps: set.reps ?? null };
}

/**
 * Lo que se le propone al socio en la serie `number` de un ejercicio, en este orden: lo que ya apunto
 * en esa serie; lo de la serie anterior de hoy (si subio a 45 en la segunda, la tercera arranca en 45);
 * y despues, entre el peso que sugirio el entrenador y lo que hizo esa misma serie la vez pasada, el
 * mas nuevo. El sugerido es de cuando se asigno la rutina: si despues el socio ya entreno con esta
 * rutina y subio a 50, proponerle otra vez los 40 del principio lo hacia retroceder. Las repeticiones
 * caen al numero de la prescripcion ("8-10" propone 8) si no hay nada mejor.
 */
export function suggestedSet(session, item, number, earlierRow = null) {
  const today = session.details?.[item.id] || [];
  const own = today.find((set) => set.setNumber === number);
  if (own) {
    return { weightKg: own.weightKg, reps: own.reps };
  }

  // `earlierRow` es lo que la pantalla muestra en la serie anterior, aunque aun no este marcada: si el
  // socio escribio 45 en la segunda, la tercera le propone 45.
  const earlier =
    earlierRow || today.filter((set) => set.setNumber < number).sort((a, b) => b.setNumber - a.setNumber)[0];
  const previous = session.previous?.[item.exerciseId];
  const last = previous?.sets || [];
  const lastSame = last.find((set) => set.setNumber === number) || last[last.length - 1];
  const prescribedReps = Number.parseInt(String(item.reps || "").match(/\d+/)?.[0] ?? "", 10);
  // "La vez pasada" gana si es posterior al dia en que se asigno la rutina. Sin fecha de la rutina se
  // queda el orden de antes: primero el sugerido.
  const lastIsNewer =
    Boolean(previous?.date && item.routineCreatedAt) && previous.date > gymDateOf(item.routineCreatedAt);
  const fallbackWeight = lastIsNewer
    ? lastSame?.weightKg ?? item.targetWeightKg
    : item.targetWeightKg ?? lastSame?.weightKg;

  return {
    weightKg: earlier?.weightKg ?? fallbackWeight ?? null,
    reps: earlier?.reps ?? (Number.isNaN(prescribedReps) ? null : prescribedReps) ?? lastSame?.reps ?? null,
  };
}

/**
 * Las series de un ejercicio tal como se muestran: lo propuesto por `suggestedSet` con lo que el socio
 * ya cambio y aun no guardo (`drafts`, por numero de serie) encima. En orden, porque la propuesta de
 * cada una depende de lo que muestra la anterior. La usan la tarjeta del ejercicio y la barra de
 * descanso, que ajustan la misma serie siguiente.
 */
export function resolveSetRows(session, item, drafts = {}) {
  const rows = [];
  for (let number = 1; number <= item.sets; number += 1) {
    const base = suggestedSet(session, item, number, rows[number - 2] || null);
    const draft = drafts[number];
    rows.push({
      setNumber: number,
      weightKg: draft && "weightKg" in draft ? draft.weightKg : base.weightKg ?? null,
      reps: draft && "reps" in draft ? draft.reps : base.reps ?? null,
    });
  }
  return rows;
}

const draftsKeyFor = (memberId) => `gymassist-workout-drafts-${memberId}`;

/**
 * Lo que el socio eligio y aun no marco (`{ [itemId]: { [serie]: { weightKg, reps } } }`). Solo vive en
 * el telefono — no es un registro, es lo que tiene a medio poner — y solo vale hoy: lo de ayer se
 * descarta igual que la sesion.
 */
export function loadWorkoutDrafts(memberId) {
  if (!memberId) {
    return {};
  }

  try {
    const stored = JSON.parse(localStorage.getItem(draftsKeyFor(memberId)) || "null");
    return stored?.date === todayIso() ? asObject(stored.drafts) : {};
  } catch {
    return {};
  }
}

export function saveWorkoutDrafts(memberId, drafts) {
  if (!memberId) {
    return;
  }

  try {
    localStorage.setItem(draftsKeyFor(memberId), JSON.stringify({ date: todayIso(), drafts }));
  } catch {
    // Igual que la sesion: sin almacenamiento solo se pierde al recargar.
  }
}

export function saveWorkoutSession(memberId, session) {
  if (!memberId) {
    return;
  }

  try {
    localStorage.setItem(keyFor(memberId), JSON.stringify(session));
  } catch {
    // Cuota llena o navegacion privada. Se ignora a proposito: la sesion sigue en memoria y el socio
    // puede terminar su entrenamiento; lo unico que pierde es que sobreviva a una recarga.
  }
}

/**
 * Los ejercicios que le tocan hoy, de todas sus rutinas vigentes y en el orden en que el entrenador
 * los puso.
 *
 * Se cruzan varias rutinas en una sola sesion porque es lo que el socio tiene delante: un plan
 * semanal y el "hoy toca pierna" del entrenador conviven (ver ClientController.Routines), y contar
 * el progreso por separado le daria dos barras al 50% en lugar de una que dice cuanto le falta.
 *
 * Sin `date` significa "todos los dias de la rutina", asi que tambien cuentan para hoy.
 */
export function todayExercises(routines) {
  const today = todayIso();

  return routines.flatMap((routine) =>
    routine.exercises
      .filter((item) => !item.date || item.date === today)
      .map((item) => ({ ...item, routineId: routine.id, routineName: routine.name })),
  );
}

/** Cuantas series lleva marcadas un ejercicio, sin pasarse de las que le mando el entrenador. */
export function completedSets(session, item) {
  return Math.min(Math.max(session.sets[item.id] || 0, 0), item.sets);
}

export function isExerciseDone(session, item) {
  return item.sets > 0 && completedSets(session, item) >= item.sets;
}

/** El resumen que pinta el anillo de progreso: ejercicios y series, hechos y totales. */
export function summarizeSession(session, items) {
  const totals = items.reduce(
    (accumulator, item) => {
      const done = completedSets(session, item);
      return {
        exercises: accumulator.exercises + 1,
        doneExercises: accumulator.doneExercises + (isExerciseDone(session, item) ? 1 : 0),
        sets: accumulator.sets + item.sets,
        doneSets: accumulator.doneSets + done,
      };
    },
    { exercises: 0, doneExercises: 0, sets: 0, doneSets: 0 },
  );

  return {
    ...totals,
    // El porcentaje va por series y no por ejercicios: con 3 ejercicios, avanzar una serie moveria
    // el anillo de 0 a 0 y el socio no veria que su trabajo cuenta.
    percent: totals.sets === 0 ? 0 : Math.round((totals.doneSets / totals.sets) * 100),
    isComplete: totals.exercises > 0 && totals.doneExercises === totals.exercises,
  };
}

/** "05:31" — el cronometro de la sesion y la cuenta atras del descanso usan el mismo formato. */
export function formatClock(totalSeconds) {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const minutes = String(Math.floor(safe / 60)).padStart(2, "0");
  const seconds = String(safe % 60).padStart(2, "0");
  return `${minutes}:${seconds}`;
}
