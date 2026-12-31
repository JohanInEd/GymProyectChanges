/**
 * Las opciones de la evaluacion del socio con sus etiquetas. El servidor guarda la clave (sin tildes ni
 * espacios, ver AssessmentRules.cs); esto es lo que se lee en pantalla. Lo usan el cuestionario del
 * socio y la pestana "Evaluacion" del entrenador, para que los dos digan lo mismo.
 */

export const activityLevels = [
  ["Sedentario", "Sedentario (casi todo el dia sentado)"],
  ["Ligero", "Ligero (camina un poco, de pie a ratos)"],
  ["Moderado", "Moderado (de pie gran parte del dia)"],
  ["Activo", "Activo (trabajo fisico)"],
  ["MuyActivo", "Muy activo (trabajo fisico pesado o mucho deporte)"],
];

export const schedules = [
  ["Manana", "Manana"],
  ["Tarde", "Tarde"],
  ["Noche", "Noche"],
  ["Variable", "Variable"],
];

export const experiences = [
  ["Ninguna", "Nunca ha entrenado"],
  ["MenosDe6Meses", "Menos de 6 meses"],
  ["De6a24Meses", "Entre 6 meses y 2 anos"],
  ["MasDe2Anos", "Mas de 2 anos"],
];

export const goals = [
  ["PerderGrasa", "Perder grasa"],
  ["GanarMasa", "Ganar masa muscular"],
  ["Fuerza", "Ganar fuerza"],
  ["Salud", "Salud y bienestar"],
  ["Rendimiento", "Rendimiento deportivo"],
];

export const meals = [
  ["Breakfast", "Desayuno"],
  ["Lunch", "Almuerzo"],
  ["Dinner", "Cena"],
];

export const mealStatuses = [
  ["Done", "Lo cumpli"],
  ["Partial", "A medias"],
  ["Skipped", "No"],
];

export function labelOf(options, value) {
  return options.find(([key]) => key === value)?.[1] ?? value ?? "";
}

/** La evaluacion vacia, con todos los campos que conoce el formulario (como texto para los inputs). */
export const emptyAssessment = {
  occupation: "",
  activityLevel: "",
  sleepHours: "",
  daysPerWeek: "",
  preferredSchedule: "",
  sessionMinutes: "",
  otherActivities: "",
  trainingExperience: "",
  injuredZones: [],
  injuries: "",
  medicalConditions: "",
  medications: "",
  medicalClearance: "",
  goal: "",
  goalNotes: "",
  mealsPerDay: "",
  allergies: "",
  dietaryRestrictions: "",
  waterLiters: "",
  supplements: "",
  eatingNotes: "",
};

const numberFields = ["sleepHours", "daysPerWeek", "sessionMinutes", "mealsPerDay", "waterLiters"];

/** De lo que llega del servidor a los valores del formulario. */
export function toAssessmentForm(dto) {
  if (!dto) return { ...emptyAssessment, injuredZones: [] };
  const form = { ...emptyAssessment, injuredZones: [] };
  for (const key of Object.keys(emptyAssessment)) {
    const value = dto[key];
    if (key === "injuredZones") {
      form[key] = Array.isArray(value) ? [...value] : [];
    } else if (key === "medicalClearance") {
      form[key] = value === true ? "si" : value === false ? "no" : "";
    } else {
      form[key] = value == null ? "" : String(value);
    }
  }
  return form;
}

/** Del formulario a lo que espera el servidor: vacio = null, numeros como numeros. */
export function toAssessmentPayload(form) {
  const payload = {};
  for (const key of Object.keys(emptyAssessment)) {
    const value = form[key];
    if (key === "injuredZones") {
      payload[key] = Array.isArray(value) ? [...value] : [];
    } else if (key === "medicalClearance") {
      payload[key] = value === "si" ? true : value === "no" ? false : null;
    } else if (numberFields.includes(key)) {
      payload[key] = value === "" ? null : Number(String(value).replace(",", "."));
    } else {
      const text = value == null ? "" : String(value).trim();
      payload[key] = text === "" ? null : text;
    }
  }
  return payload;
}
