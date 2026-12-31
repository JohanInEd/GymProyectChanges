import { api } from "./apiClient.js";
import { machinesApi } from "./gymApi.js";

/**
 * Lo que el socio ve de si mismo: su mensualidad, su rutina y su plan de alimentacion.
 */
export async function fetchClientSummary() {
  const result = await api.get("/api/me/summary");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, summary: result.data };
}

/**
 * Las rutinas vigentes del socio. El backend resuelve de quien son a partir del token, asi que no hay
 * id que mandar; puede devolver mas de una (un plan semanal y el "hoy toca pierna" del entrenador
 * conviven).
 */
export async function fetchClientRoutines() {
  const result = await api.get("/api/me/routines");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, routines: result.data || [] };
}

/**
 * El historial: las rutinas que le asignaron en los ultimos dias, para la pantalla de historial de
 * ejercicios con su filtro por grupo muscular.
 *
 * La ventana la decide y la recorta el servidor (`RoutineRules.HistoryDefaultDays`); aqui no se manda
 * ningun parametro para no tener el numero escrito en dos sitios que se separan.
 */
export async function fetchClientRoutineHistory() {
  const result = await api.get("/api/me/routines/history");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, routines: result.data || [] };
}

/**
 * Lo que viene: las rutinas con algun dia en la proxima semana (`RoutineRules.UpcomingDays`), para la
 * tarjeta "Proximo entrenamiento". Va aparte de `fetchClientRoutines` a proposito: aquellas son las que
 * se marcan hoy, y estas solo se miran.
 */
export async function fetchClientUpcomingRoutines() {
  const result = await api.get("/api/me/routines/upcoming");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, routines: result.data || [] };
}

/**
 * El plan de alimentacion vigente del socio, con las mismas reglas que la rutina: el backend resuelve
 * de quien es por el token y solo devuelve lo que le toca hoy.
 */
export async function fetchClientMealPlans() {
  const result = await api.get("/api/me/meal-plans");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, mealPlans: result.data || [] };
}

/**
 * El catalogo de maquinas del gimnasio, para la pantalla del socio.
 *
 * Reutiliza `machinesApi` en lugar de escribir la ruta otra vez: es el mismo endpoint que usa el
 * personal y la politica `TrainingRead` ya incluye al socio, asi que el token de un socio lo lee sin
 * cambiar nada en el servidor. Sin parametros a proposito — el backend ya excluye las dadas de baja y
 * ya ordena por zona y nombre, que es justo como se agrupan en pantalla.
 */
export async function fetchGymMachines() {
  const result = await machinesApi.list();
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, machines: result.data || [] };
}

/**
 * El entrenamiento de hoy tal y como lo tiene el servidor: por que serie va en cada ejercicio y desde
 * cuando entrena. La fecha la decide el backend en UTC, igual que la vigencia de la rutina, asi que lo
 * que se marca y lo que se ve son siempre del mismo dia.
 */
export async function fetchWorkoutSession() {
  const result = await api.get("/api/me/workout");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, session: result.data };
}

/**
 * Marcar por que serie va el socio en un ejercicio.
 *
 * Se manda el total y no "una mas": asi la peticion se puede repetir sin sumar de mas, que es lo que
 * hace falta con la wifi de un gimnasio y con una pantalla que se toca entre serie y serie. Devuelve la
 * sesion entera para que, si el socio marco algo desde otro telefono, esta pantalla se entere.
 */
export async function pushWorkoutSets(routineExerciseId, completedSets, { weightKg, reps } = {}) {
  const result = await api.put(`/api/me/workout/${routineExerciseId}`, {
    completedSets,
    weightKg: weightKg ?? null,
    reps: reps ?? null,
  });

  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, session: result.data };
}

/**
 * Guardar el estado completo de un ejercicio hoy: todas las series hechas, cada una con su peso y sus
 * repeticiones (`[{ setNumber, weightKg, reps }]`), y opcionalmente el esfuerzo (1-10) y si dolio.
 * Igual que `pushWorkoutSets`, es un estado: repetirlo no suma, y una serie que no viene se desmarca.
 */
export async function saveWorkoutSets(routineExerciseId, { sets, rpe, pain } = {}) {
  const result = await api.put(`/api/me/workout/${routineExerciseId}/sets`, {
    sets: sets || [],
    rpe: rpe ?? null,
    pain: pain ?? null,
  });

  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, session: result.data };
}

// ---- evaluacion, consentimiento y comidas -------------------------------------------------------
// Datos de salud y habitos: el servidor no guarda ni muestra nada de esto sin el consentimiento del
// socio (Member.HealthDataConsentAt), que solo se da y se retira desde aqui.

function asResult(result) {
  return result.ok ? { ok: true, data: result.data } : { ok: false, message: result.message };
}

export async function fetchClientAssessment() {
  return asResult(await api.get("/api/me/assessment"));
}

export async function giveHealthConsent() {
  return asResult(await api.put("/api/me/consent"));
}

export async function revokeHealthConsent() {
  return asResult(await api.delete("/api/me/consent"));
}

export async function saveClientAssessment(payload) {
  return asResult(await api.post("/api/me/assessment", payload));
}

export async function fetchClientMeals(days = 1) {
  return asResult(await api.get(`/api/me/meals?days=${days}`));
}

/** Marcar una comida de hoy ("Breakfast" | "Lunch" | "Dinner"). status null la desmarca. */
export async function saveClientMeal(meal, status, note) {
  return asResult(await api.put(`/api/me/meals/${meal}`, { status: status ?? null, note: note ?? null }));
}

/** Borrar el entrenamiento de hoy (el boton "Reiniciar"). Solo el de hoy. */
export async function resetWorkoutSession() {
  const result = await api.delete("/api/me/workout");
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, session: result.data };
}

/**
 * Métricas consolidadas del socio: resumen de adherencia, evolución de peso y desglose
 * diario con duración en minutos, series completadas y estado de cada ejercicio.
 */
export async function fetchClientMetrics(days = 30) {
  const result = await api.get(`/api/me/metrics?days=${days}`);
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return { ok: true, metrics: result.data };
}

