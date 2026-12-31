/**
 * Kilos o libras en la pantalla del socio.
 *
 * El servidor guarda siempre kilos (`WorkoutSet.WeightKg`, `RoutineExercise.TargetWeightKg`): asi el
 * entrenador, la grafica de progresion y "la vez pasada" hablan todos de lo mismo aunque cada socio vea
 * su unidad. La conversion vive solo aqui, en el borde de la pantalla.
 *
 * La unidad elegida es del telefono (`localStorage`), no de la cuenta: es una preferencia de lectura,
 * como el modo oscuro, y un gimnasio con discos en libras y otro en kilos pueden usar la misma app.
 */

export const LB_PER_KG = 2.20462;

const storageKey = "gymassist-weight-unit";

export function loadWeightUnit() {
  try {
    return localStorage.getItem(storageKey) === "lb" ? "lb" : "kg";
  } catch {
    return "kg";
  }
}

const changeEvent = "gymassist-weight-unit-change";

export function saveWeightUnit(unit) {
  try {
    localStorage.setItem(storageKey, unit);
  } catch {
    // Almacenamiento bloqueado: la unidad vale mientras la pantalla siga abierta.
  }
  // Para que las otras tarjetas de la pantalla (el proximo entrenamiento) cambien a la vez.
  window.dispatchEvent(new CustomEvent(changeEvent, { detail: unit }));
}

/** Avisa cuando el socio cambia kg/lb en otra parte de la pantalla. Devuelve como dejar de escuchar. */
export function onWeightUnitChange(listener) {
  const handler = (event) => listener(event.detail);
  window.addEventListener(changeEvent, handler);
  return () => window.removeEventListener(changeEvent, handler);
}

/** Kilos guardados a la unidad de la pantalla. Libras a un decimal: 20,41 kg se lee 45 lb, no 44,996. */
export function toDisplay(kg, unit) {
  if (kg == null) return null;
  return unit === "lb" ? Math.round(kg * LB_PER_KG * 10) / 10 : Math.round(kg * 100) / 100;
}

/** Lo elegido en pantalla, a kilos para guardar (dos decimales, la precision de la columna). */
export function fromDisplay(value, unit) {
  if (value == null) return null;
  return unit === "lb" ? Math.round((value / LB_PER_KG) * 100) / 100 : Math.round(value * 100) / 100;
}

function range(from, to, step) {
  const values = [];
  for (let value = from; value <= to + 1e-9; value += step) {
    values.push(Math.round(value * 100) / 100);
  }
  return values;
}

/**
 * Los pesos que ofrece el selector, con saltos que se parecen a lo que hay en un gimnasio: de a poco en
 * las mancuernas livianas y de a disco en las barras cargadas.
 */
const optionsByUnit = {
  kg: [...range(0.5, 20, 0.5), ...range(22.5, 100, 2.5), ...range(105, 300, 5)],
  lb: [...range(1, 50, 1), ...range(52.5, 200, 2.5), ...range(205, 660, 5)],
};

/**
 * Las opciones del selector en esa unidad. Si el valor actual no es una de ellas (un peso guardado en la
 * otra unidad, o uno anterior a este selector), se agrega en su lugar para no perderlo al abrir la lista.
 */
export function weightOptions(unit, current = null) {
  const options = optionsByUnit[unit] || optionsByUnit.kg;
  if (current == null || options.some((option) => Math.abs(option - current) < 0.05)) {
    return options;
  }

  return [...options, current].sort((a, b) => a - b);
}

/** El valor de la lista que corresponde a `current` (tolerancia de redondeo), o el mismo `current`. */
export function matchOption(options, current) {
  if (current == null) return null;
  return options.find((option) => Math.abs(option - current) < 0.05) ?? current;
}

/**
 * Donde arranca el primer "+" cuando la serie no trae peso propuesto, segun el material del ejercicio
 * (`EquipmentCategory`): la barra vacia, la mancuerna mas liviana de una sala normal, la primera placa
 * de una maquina. Sin esto el "+" empezaba en medio kilo y llegar a 40 eran ochenta toques.
 */
const startByEquipment = {
  kg: { Barra: 20, Mancuerna: 5, Kettlebell: 8, Maquina: 10, Polea: 5, Balon: 3 },
  lb: { Barra: 45, Mancuerna: 10, Kettlebell: 18, Maquina: 20, Polea: 10, Balon: 6 },
};

export function startingWeight(equipment, unit) {
  return startByEquipment[unit]?.[equipment] ?? null;
}

/** Material con el que no se apunta peso: el propio cuerpo, el cardio y las bandas. */
export const unloadedEquipment = new Set(["PesoCorporal", "Cardio", "Banda"]);

/** El vecino de arriba o de abajo en la lista, para los botones − y +. */
export function stepOption(options, current, direction) {
  if (current == null) {
    return direction > 0 ? options[0] : null;
  }

  if (direction > 0) {
    return options.find((option) => option > current + 0.04) ?? current;
  }

  const lower = [...options].reverse().find((option) => option < current - 0.04);
  return lower ?? null;
}

export function formatNumber(value) {
  return Number(value).toLocaleString("es-CO", { maximumFractionDigits: 2 });
}

/** "45 lb", "20,5 kg", o "—" cuando no hay peso (ejercicio con el propio cuerpo). */
export function formatWeight(kg, unit) {
  const value = toDisplay(kg, unit);
  return value == null ? "—" : `${formatNumber(value)} ${unit}`;
}
