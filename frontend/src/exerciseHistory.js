import { todayIso } from "./dates.js";

/**
 * El historial de ejercicios del socio, armado a partir de las rutinas que le asignaron.
 *
 * 🔴 **Es lo asignado, no lo cumplido.** No existe ninguna tabla que registre que el socio completo
 * una serie — lo que marca en la pantalla de hoy vive en `localStorage` (ver `workoutSession.js`) —,
 * asi que esto responde "que me mandaron entrenar" y no "que hice". Es la unica de las dos preguntas
 * que hoy tiene datos detras, y sirve para la que el socio se hace de verdad: hace cuanto que no
 * toco pierna. Cuando exista el registro de lo cumplido, se cruza aqui sin cambiar la pantalla.
 */

/**
 * Aplana las rutinas en dias entrenados, del mas reciente al mas antiguo.
 *
 * Un mismo dia puede recibir ejercicios de varias rutinas (un plan semanal y el "hoy toca pierna"
 * conviven), por eso se acumulan en un mapa en vez de devolver una lista por rutina.
 *
 * Solo dias **anteriores** a hoy: lo de hoy ya esta arriba, en la tarjeta del entrenamiento, y
 * repetirlo aqui haria dudar de si son dos cosas distintas.
 */
export function historyDays(routines, today = todayIso()) {
  const byDay = new Map();

  routines.forEach((routine) => {
    (routine.days || [])
      // Las fechas ISO se comparan como texto sin problema: "2026-08-07" < "2026-08-10" es cierto
      // tanto alfabetica como cronologicamente, porque el formato es de ancho fijo y de mayor a
      // menor. Evita construir un Date por cada dia solo para ordenarlos.
      .filter((day) => day < today)
      .forEach((day) => {
        // Un ejercicio sin fecha vale para todos los dias de su rutina; con fecha, solo para el suyo.
        const items = routine.exercises.filter((item) => !item.date || item.date === day);

        if (items.length === 0) {
          return;
        }

        byDay.set(
          day,
          (byDay.get(day) || []).concat(
            items.map((item) => ({ ...item, routineName: routine.name, trainerName: routine.trainerName })),
          ),
        );
      });
  });

  return [...byDay.entries()]
    .sort(([a], [b]) => (a < b ? 1 : -1))
    .map(([day, items]) => ({ day, items }));
}

/** Los grupos musculares presentes, con cuantos ejercicios hay de cada uno, del mas trabajado al menos. */
export function muscleGroupCounts(days) {
  const counts = new Map();

  days.forEach(({ items }) => {
    items.forEach((item) => {
      const group = item.primaryMuscleGroup || "Sin grupo";
      counts.set(group, (counts.get(group) || 0) + 1);
    });
  });

  return [...counts.entries()]
    .sort(([groupA, countA], [groupB, countB]) => countB - countA || groupA.localeCompare(groupB))
    .map(([group, count]) => ({ group, count }));
}

/**
 * Los mismos dias, con solo los ejercicios del grupo pedido.
 *
 * Los dias que se quedan sin ejercicios desaparecen: dejarlos vacios contestaria "el 3 de agosto
 * entrenaste pierna: nada", que es justo lo contrario de lo que el filtro pregunta.
 */
export function filterByMuscleGroup(days, group) {
  if (!group) {
    return days;
  }

  return days
    .map(({ day, items }) => ({ day, items: items.filter((item) => item.primaryMuscleGroup === group) }))
    .filter((entry) => entry.items.length > 0);
}

export function totalExercises(days) {
  return days.reduce((total, entry) => total + entry.items.length, 0);
}
