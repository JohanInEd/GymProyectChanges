/**
 * Las 9 zonas corporales compartidas entre la biblioteca de ejercicios, la evaluacion de salud del
 * socio y el filtro de seguridad al armar rutinas. Las claves coinciden exactamente con las que valida
 * y guarda el backend.
 */

export const CONTRAINDICATION_GROUPS = [
  {
    label: "Tren superior y columna",
    options: [
      { key: "cuello", label: "Cuello" },
      { key: "hombro", label: "Hombro" },
      { key: "codo", label: "Codo" },
      { key: "muneca", label: "Muñeca" },
      { key: "espalda_baja", label: "Espalda baja" },
    ],
  },
  {
    label: "Tren inferior",
    options: [
      { key: "cadera", label: "Cadera" },
      { key: "rodilla", label: "Rodilla" },
      { key: "tobillo", label: "Tobillo" },
      { key: "pie", label: "Pie" },
    ],
  },
];

export const CONTRAINDICATION_OPTIONS = CONTRAINDICATION_GROUPS.flatMap((group) =>
  group.options.map((option) => ({ ...option, group: group.label })),
);

export const contraindicationLabels = {
  cuello: "Cuello",
  hombro: "Hombro",
  codo: "Codo",
  muneca: "Muñeca",
  espalda_baja: "Espalda baja",
  cadera: "Cadera",
  rodilla: "Rodilla",
  tobillo: "Tobillo",
  pie: "Pie",
};

export function zoneLabel(zone) {
  return contraindicationLabels[zone] || zone || "";
}

export function matchingZones(exerciseContraindications = [], memberInjuredZones = []) {
  if (!Array.isArray(exerciseContraindications) || !Array.isArray(memberInjuredZones)) {
    return [];
  }
  const injuredSet = new Set(memberInjuredZones);
  return exerciseContraindications.filter((zone) => injuredSet.has(zone));
}

export function classifyExerciseForInjuries(exercise, memberInjuredZones = []) {
  const matchedZones = matchingZones(exercise?.contraindications || [], memberInjuredZones);
  if (matchedZones.length === 0) {
    return { status: "safe", matchedZones };
  }
  if (exercise?.isModifiable) {
    return { status: "modifiable", matchedZones };
  }
  return { status: "blocked", matchedZones };
}
