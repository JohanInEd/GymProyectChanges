import { useMemo, useState } from "react";
import AdherencePanel from "./AdherencePanel.jsx";
import { AssessmentSummary, useMemberAssessments } from "./MemberAssessment.jsx";
import ExerciseMedia from "./ExerciseMedia.jsx";
import MemberAvatar from "./MemberAvatar.jsx";
import RoutineDaysCalendar from "./RoutineDaysCalendar.jsx";
import { classifyExerciseForInjuries, zoneLabel } from "../contraindications.js";
import { getMembershipStatusStyle, withoutExpiredMemberships } from "../membershipStatus.js";
import { todayIso as gymTodayIso } from "../dates.js";

// Cuantos socios se pintan de golpe en el buscador de la izquierda. Es el mismo numero y el mismo
// motivo que en la tabla de Clientes (`MembersTable`): la lista no es para recorrerla entera sino
// para llegar a uno, y el campo de busqueda de arriba es como se llega al que no sale. Se queda como
// constante local a proposito y no compartida con aquella: son dos listas distintas y que una crezca
// no tiene por que arrastrar a la otra.
const MAX_VISIBLE_MEMBERS = 10;

const muscleGroupLabels = {
  Pecho: "Pecho",
  Espalda: "Espalda",
  Pierna: "Pierna",
  Hombro: "Hombro",
  Biceps: "Biceps",
  Triceps: "Triceps",
  Core: "Core",
  Gluteo: "Gluteo",
  FullBody: "Cuerpo completo",
};

/**
 * El marco del calendario que comparten los tres iconos de alcance.
 *
 * Los dibujos van en linea aqui, como los de `Tabs.jsx`, para no traer una libreria de iconos por
 * cinco figuras. Y los tres del alcance son **el mismo calendario con distinto relleno** — un cuadro,
 * una franja, dos franjas — porque eso es literalmente lo que hace cada boton: premarcar un dia, una
 * fila de siete o el mes entero. Tres dibujos distintos se verian igual de pequenos y no dirian nada;
 * la cantidad de relleno si se lee de un vistazo. Relleno solido y no dias punteados: a 20 pixeles un
 * punto mide medio pixel y se empasta.
 */
function CalendarIcon({ children }) {
  return (
    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
      <path d="M8 2.5v3M16 2.5v3" strokeLinecap="round" />
      <rect x="3.5" y="4.5" width="17" height="16" rx="2.5" />
      <path d="M3.5 9.5h17" />
      {children}
    </svg>
  );
}

const dayIcon = (
  <CalendarIcon>
    <rect x="10" y="13" width="4" height="4" rx="1" fill="currentColor" stroke="none" />
  </CalendarIcon>
);

const weekIcon = (
  <CalendarIcon>
    <rect x="6.5" y="13" width="11" height="4" rx="1.5" fill="currentColor" stroke="none" />
  </CalendarIcon>
);

const monthIcon = (
  <CalendarIcon>
    <rect x="6.5" y="11.4" width="11" height="2.8" rx="1.4" fill="currentColor" stroke="none" />
    <rect x="6.5" y="15.8" width="11" height="2.8" rx="1.4" fill="currentColor" stroke="none" />
  </CalendarIcon>
);

// La mancuerna es exactamente la de la pestana Ejercicios (`Tabs.jsx`). En esta aplicacion una
// mancuerna significa "ejercicio" en todas partes, y dos dibujos distintos para la misma idea es
// como se acaba sin reconocer ninguno.
const dumbbellIcon = (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
    <path d="m6.5 6.5 11 11M21 21l-1-1M3 3l1 1M18 22l4-4M2 6l4-4M3 10l7-7M14 21l7-7" strokeLinecap="round" strokeLinejoin="round" />
  </svg>
);

// Manzana y no cubiertos: un tenedor a este tamano son tres pinchos de medio pixel que se funden en
// una mancha, y la manzana es una sola silueta cerrada que aguanta. Ademas hace pareja con la
// mancuerna — entrenar y comer — que es justo lo que eligen estos dos cuadros.
const appleIcon = (
  <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" aria-hidden="true">
    <path
      d="M12 8.6c-1.1-1.2-2.4-1.6-3.6-1.3C6.3 7.9 4.9 10 4.9 12.7c0 3.7 2.3 7.5 4.5 7.5.8 0 1.5-.4 2.6-.4s1.8.4 2.6.4c2.2 0 4.5-3.8 4.5-7.5 0-2.7-1.4-4.8-3.5-5.4-1.2-.3-2.5.1-3.6 1.3Z"
      strokeLinejoin="round"
    />
    <path d="M12 8.6V5.3" strokeLinecap="round" />
    <path d="M12.4 5.4c.2-1.5 1.4-2.5 3-2.5.1 1.5-1.2 2.6-2.7 2.7Z" fill="currentColor" stroke="none" />
  </svg>
);

// Hoy / Semana / Mes: **premarcan dias** en el calendario, no deciden el periodo. Desde que se pueden
// marcar dias sueltos, el que manda es el calendario; estos botones estan para no tener que tocar 30
// dias a mano cuando la rutina es la de siempre. El servidor deduce el alcance de los dias que queden
// marcados (RoutineRules.ScopeOf), asi que la etiqueta describe la rutina aunque se quiten dias.
const scopes = [
  { value: "Dia", label: "Hoy", hint: "Marca solo la sesion de hoy", icon: dayIcon },
  { value: "Semana", label: "Una semana", hint: "Marca 7 dias seguidos", icon: weekIcon },
  { value: "Mes", label: "Un mes", hint: "Marca un mes de calendario", icon: monthIcon },
];

/**
 * El emblema del flanco derecho de cada cuadro.
 *
 * No es el logo del titulo repetido en grande: ese dice *que es* (mancuerna, manzana) y este es
 * decoracion de la tarjeta. Los dos estan construidos igual — la silueta del objeto, derecha y
 * centrada — para que la pareja rime; lo unico que cambia es el objeto y el tono.
 *
 * **Silueta plana y derecha, no un halo con la figura ladeada encima.** Antes cada emblema era un
 * cuadrado redondeado y girado con dos degradados, y sobre el fondo oscuro ese halo no se leia como
 * respaldo sino como un azulejo de color pegado al borde: la tarjeta parecia llevar un boton dentro.
 * Sin el, lo que queda es la marca de agua — el objeto, un solo tono, y aire alrededor.
 *
 * De ahi salen las tres decisiones del dibujo. **`currentColor`** en vez de colores escritos: el tono
 * lo pone la tarjeta con la misma clase que ya tinta su logo (`iconTone`), asi que los dos no pueden
 * separarse. **Sin rotacion**, que es lo que ademas permite agrandar las figuras — giradas crecian de
 * alto y se salian del cuadro.
 *
 * Y **relleno, no trazo**. Es lo ultimo que cambio y la diferencia se ve sobre todo en el tenedor: con
 * trazos el cuenco era una U, o sea un contorno con el hueco a la vista, y a 144px eso no parece un
 * cubierto sino el dibujo de uno. Macizas, las figuras aguantan estar al 30% de opacidad, que es lo
 * que se les pide aqui — un contorno tenue se deshace y una mancha tenue sigue siendo una mancha.
 * El precio es que ya no hay un `strokeWidth` que tocar para engordarlas: cada pieza es una caja con
 * su ancho, asi que crecer una es mover dos numeros y no uno.
 *
 * (Si alguna vez vuelve un degradado aqui: necesita `gradientUnits="userSpaceOnUse"`. Por defecto se
 * mide contra la caja de cada elemento, y la de un trazo recto tiene un lado de cero — el navegador
 * entonces no pinta ese elemento. Con figuras rellenas ya no aplica, pero volveria a aplicar en cuanto
 * alguien reintroduzca un trazo.)
 */
function Emblem({ children }) {
  return (
    <svg viewBox="0 0 64 64" fill="currentColor" stroke="none" aria-hidden="true" className="h-full w-full">
      {children}
    </svg>
  );
}

// Barra olimpica: disco grande dentro y disco pequeno fuera a cada lado, que es como se carga de
// verdad, y por eso se lee como barra y no como una mancuerna estirada.
//
// Cinco piezas rellenas y no cinco trazos, pero la silueta es la misma de antes al milimetro: los
// numeros son las cajas que pintaban aquellos trazos con su grosor incluido. Se hizo asi para que
// pasar a relleno no moviera ni el tamano del dibujo ni su margen contra el borde de la tarjeta, que
// ya estaban ajustados.
//
// Las piezas se solapan a proposito (los discos grandes con la barra): al ir todas del mismo color se
// funden en una figura, y solaparlas evita que quede una costura clara entre dos rectangulos que
// deberian tocarse.
const barbellArt = (
  <Emblem>
    <rect x="7.5" y="21.5" width="5" height="21" rx="2.5" />
    <rect x="51.5" y="21.5" width="5" height="21" rx="2.5" />
    <rect x="15" y="12" width="10" height="40" rx="5" />
    <rect x="39" y="12" width="10" height="40" rx="5" />
    <rect x="22" y="29.5" width="20" height="5" rx="2.5" />
  </Emblem>
);

// Cubiertos, no otra fruta: la manzana ya es el logo del titulo. A este tamano el tenedor si aguanta
// los pinchos, que a 20px eran la mancha que obligo a la manzana.
//
// **Tres puas sobre un cuenco macizo.** Antes el cuenco era el arco de una U: un contorno, con el
// hueco a la vista, que es justo lo que no se parecia a un cubierto. Ahora es una pieza llena — un
// bloque recto que se cierra abajo con un medio arco achatado (`a12.75 9`, elipse y no circulo: con
// circulo el cuenco baja hasta 40 y el tenedor sale con papada) — y las puas son tres cajas apoyadas
// encima. El mango arranca dentro del cuenco para que no se vea la junta.
//
// Las puas miden 5.5 de ancho con 4.5 de hueco: son unos 12px de pua y 10px de aire a 144px, que es
// lo que hace que se cuenten tres y no se lea una mancha. Estrecharlas o juntar mas el cuenco vuelve
// a empastarlas.
//
// 🔴 **Van corridos a la derecha del `viewBox` a proposito, no centrados.** El emblema se ancla al
// borde derecho de la tarjeta, asi que lo unico que se ve es ese margen: unos cubiertos centrados en
// su cuadro quedarian 7px mas adentro que la pesa, que es ancha y lo llena. Corridos, las dos figuras
// terminan a la misma altura del borde y el aire que sobra cae por la izquierda, donde no se nota.
const cutleryArt = (
  <Emblem>
    <rect x="17.25" y="9.25" width="5.5" height="21" rx="2.75" />
    <rect x="27.25" y="9.25" width="5.5" height="21" rx="2.75" />
    <rect x="37.25" y="9.25" width="5.5" height="21" rx="2.75" />
    <path d="M17.25 24h25.5v3a12.75 9 0 0 1-25.5 0z" />
    <rect x="27.25" y="33" width="5.5" height="21.75" rx="2.75" />
    <path d="M55.75 9.25c-6.5 6.5-8 14-6.4 17.5h6.4z" />
    <rect x="50.25" y="24.5" width="5.5" height="30.25" rx="2.75" />
  </Emblem>
);

/**
 * Que se le asigna a los dias marcados.
 *
 * Cada uno lleva su color y no el verde de la seleccion, que es el que gastan los tres atajos de
 * arriba: aqui la pregunta no es "cual esta activo" sino "cual de los dos es", y con los dos en verde
 * habia que leer el titulo para saberlo. **Celeste para la rutina** porque es el color con el que esta
 * misma pantalla ya cuenta "Ejercicios en biblioteca" cuatro tarjetas mas arriba. **Naranja para la
 * dieta** y no ambar, que en esta pantalla ya significa otra cosa dos veces (socios sin rutina, y el
 * aviso de biblioteca vacia); el naranja no se usa aqui.
 *
 * Lo elegido se distingue igual: borde saturado, fondo mas cargado, titulo en color y sombra, frente
 * al borde palido y el texto gris del que esta en reposo.
 */
const assignables = [
  {
    value: "rutina",
    label: "Rutina",
    hint: "Ejercicios de la biblioteca",
    icon: dumbbellIcon,
    art: barbellArt,
    iconTone: "text-sky-500 dark:text-sky-300",
    on: "border-sky-500 bg-sky-100 text-sky-900 shadow-sm dark:border-sky-400 dark:bg-sky-950/60 dark:text-sky-100",
    // slate-700 y no el slate-600 de los atajos de arriba: sobre el tinte de reposo la pista, que va
    // al 80% de opacidad, se quedaba en 4.46:1 — por debajo de AA por muy poco. Con slate-700 sube a
    // 5.6:1 y a simple vista no se distingue del otro gris.
    off: "border-sky-200 bg-sky-50/40 text-slate-700 hover:border-sky-300 hover:bg-sky-50 dark:border-sky-900/60 dark:bg-sky-950/20 dark:text-slate-300",
  },
  {
    value: "dieta",
    label: "Dieta",
    hint: "Desayuno, almuerzo y cena",
    icon: appleIcon,
    art: cutleryArt,
    iconTone: "text-orange-500 dark:text-orange-300",
    on: "border-orange-500 bg-orange-100 text-orange-900 shadow-sm dark:border-orange-400 dark:bg-orange-950/60 dark:text-orange-100",
    off: "border-orange-200 bg-orange-50/40 text-slate-700 hover:border-orange-300 hover:bg-orange-50 dark:border-orange-900/60 dark:bg-orange-950/20 dark:text-slate-300",
  },
];

const scopeLabels = { Dia: "Hoy", Semana: "Semana", Mes: "Mes" };

/**
 * El dia de hoy en el calendario del gimnasio, el mismo con el que el servidor decide si una rutina
 * esta vigente (`IGymClock`).
 *
 * Hasta el 31 de octubre de 2026 era la fecha UTC, a proposito: el servidor tambien la usaba, y con la
 * fecha local una rutina asignada "para hoy" despues de las 7 de la tarde nacia con el periodo de ayer
 * y el socio no la veia nunca. El precio era que en esa franja el campo Inicio proponia manana. Ahora
 * los dos usan la hora de Colombia y esa franja ya no existe.
 */
function today() {
  return gymTodayIso();
}

function formatDate(value) {
  if (!value) return "-";
  // Se parte a mano en lugar de pasarla por new Date(), que la lee como UTC y muestra el dia anterior.
  const [year, month, day] = value.split("-");
  return `${day}/${month}/${year}`;
}

/**
 * Si una rutina se entrena un dia concreto.
 *
 * Es la misma regla que aplica el servidor (`RoutineReadService`, y con ella se calcula
 * `currentToday`): el dia tiene que ser uno de los **marcados**, no basta con caer entre el primero y
 * el ultimo — una rutina del 2, el 5 y el 10 no se entrena el 7. Asi el filtro de fecha puesto en hoy
 * deja exactamente las tarjetas que llevan la etiqueta verde "Vigente hoy", sin una segunda idea de
 * que significa que una rutina este vigente.
 *
 * `days` nunca llega vacia del backend (ver `Routine.Days`), pero si lo hiciera se cae al rango en vez
 * de esconder la rutina entera.
 */
function coversDay(routine, day) {
  const days = routine.days || [];

  if (days.length > 0) {
    return days.includes(day);
  }

  return routine.startDate <= day && day <= routine.endDate;
}

/**
 * En cual de los tres cajones cae una rutina hoy: `curso`, `proximas` o `historial`.
 *
 * 🔴 Va por el **periodo** y no por `currentToday`, y la diferencia importa: una rutina de lunes,
 * jueves y sabado sigue siendo el plan del socio un miercoles. Clasificarla por "se entrena hoy" la
 * mandaria al historial a mitad de semana y el entrenador la buscaria donde ya no esta. La etiqueta
 * verde "Vigente hoy" se queda como la senal fina dentro de "En curso".
 *
 * Los tres cajones son excluyentes y cubren todas las rutinas, asi que la suma cuadra con el total.
 */
function routineState(routine, todayIso) {
  if (routine.endDate < todayIso) {
    return "historial";
  }

  if (routine.startDate > todayIso) {
    return "proximas";
  }

  return "curso";
}

/** "lun 10 ago", para titular el grupo de ejercicios de un dia y para el selector de cada linea. */
function formatDayLabel(value) {
  if (!value) return "-";
  const [year, month, day] = value.split("-").map(Number);
  return new Intl.DateTimeFormat("es-CO", { weekday: "short", day: "numeric", month: "short" })
    .format(new Date(year, month - 1, day))
    .replace(",", "");
}

function toIsoDate(date) {
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${date.getFullYear()}-${month}-${day}`;
}

/**
 * El ultimo dia que premarca cada atajo. Tiene que dar lo mismo que RoutineRules.Period, incluido el
 * mes: setMonth de JavaScript **desborda** donde DateOnly.AddMonths de C# **recorta** (del 31 de
 * enero, uno da el 3 de marzo y el otro el 28 de febrero), asi que el dia se recorta a mano.
 */
function endDateFor(scope, start) {
  if (!start) return "";
  const [year, month, day] = start.split("-").map(Number);

  if (scope === "Dia") {
    return start;
  }

  if (scope === "Semana") {
    return toIsoDate(new Date(year, month - 1, day + 6));
  }

  // `month` viene en base 1, asi que ese mismo numero es el indice del mes siguiente. Dia 0 del mes
  // de despues devuelve el ultimo dia del mes destino, que es con lo que se recorta.
  const lastDayOfTarget = new Date(year, month + 1, 0).getDate();
  const clampedDay = Math.min(day, lastDayOfTarget);
  const anniversary = new Date(year, month, clampedDay);

  // Con recorte el periodo termina en esa fecha; sin el, el dia anterior al mismo dia del mes que
  // viene. Restar un dia tras recortar dejaria al socio sin rutina el ultimo dia del mes.
  if (clampedDay !== day) {
    return toIsoDate(anniversary);
  }

  anniversary.setDate(anniversary.getDate() - 1);
  return toIsoDate(anniversary);
}

/**
 * Los dias que premarca cada atajo, a partir de un dia ancla: uno solo, siete seguidos, o el mes
 * entero. Es exactamente el periodo que estos alcances significaban antes de que se pudieran marcar
 * dias sueltos, dia a dia, asi que pulsar un boton y guardar da la rutina de siempre.
 */
function daysForScope(scope, anchor) {
  const [year, month, day] = anchor.split("-").map(Number);
  const last = endDateFor(scope, anchor);
  const days = [];

  for (let cursor = new Date(year, month - 1, day); toIsoDate(cursor) <= last; cursor.setDate(cursor.getDate() + 1)) {
    days.push(toIsoDate(cursor));
  }

  return days;
}

// targetWeightKg vacio = sin peso sugerido (ejercicios con el propio cuerpo, o que el socio elija).
const emptyLine = { sets: "3", reps: "10", restSeconds: "60", targetWeightKg: "", date: "", notes: "" };

/**
 * La identidad de una linea del formulario.
 *
 * No puede ser el `exerciseId`, y ese era el error: mientras lo fue, un ejercicio ya agregado no se
 * podia volver a agregar, porque editar o borrar "el de la sentadilla" habria tocado las dos lineas a
 * la vez. Esa limitacion era **solo de esta pantalla** — el servidor guarda una fila por item con su
 * propia fecha, sus series y su posicion (`RoutinesController.Create`), y el indice de
 * `RoutineExercises` es `(RoutineId, Position)` y no es unico — asi que prohibirlo aqui dejaba sin
 * construir cualquier rutina donde un ejercicio se repite: sentadilla el lunes 5x8 y el viernes 3x12,
 * o cualquier division torso/pierna.
 *
 * Un contador y no un uuid porque solo vive mientras el formulario esta abierto: nunca viaja al
 * servidor ni se guarda en ningun sitio.
 */
let lineSequence = 0;
const nextLineId = () => `l${(lineSequence += 1)}`;

/**
 * Asignar rutinas a los socios (especificacion 4.4, modulos 6 y 8.2).
 *
 * El entrenador elige un socio, para cuanto tiempo (hoy, una semana o un mes) y que ejercicios de la
 * biblioteca del gimnasio, con sus series, repeticiones y descanso. La fecha de fin no se escribe: la
 * calcula el servidor a partir del alcance, y lo que se muestra aqui es una vista previa de eso.
 *
 * Un entrenador ve por defecto solo sus clientes (los que administracion le asigno en Clases →
 * Asignacion de entrenadores). Puede quitar el filtro: en un gimnasio pequeno se cubren bajas, y el
 * backend tampoco lo impide.
 */
export default function RoutineBuilder({
  members,
  exercises,
  routines,
  mealPlans = [],
  trainers = [],
  currentUser,
  canAssignRoutines,
  onSaveRoutine,
  onDeleteRoutine,
  onSaveMealPlan,
  onDeleteMealPlan,
}) {
  const [selectedMemberId, setSelectedMemberId] = useState("");
  const [memberQuery, setMemberQuery] = useState("");
  const [onlyMine, setOnlyMine] = useState(currentUser.role === "trainer");
  const [scope, setScope] = useState("Semana");
  // Los dias marcados en el calendario, en orden. Arranca con la semana que empieza hoy, que es lo
  // que este formulario proponia cuando el periodo se elegia con una sola fecha.
  const [days, setDays] = useState(() => daysForScope("Semana", today()));
  const [notes, setNotes] = useState("");
  const [lines, setLines] = useState([]);
  // Que se le asigna a los dias marcados: los ejercicios o la comida. Los dos comparten el calendario
  // y las notas — lo que cambia es el bloque de abajo y donde se guarda.
  const [mode, setMode] = useState("rutina");
  const [meals, setMeals] = useState({ breakfast: "", lunch: "", dinner: "" });
  const [exerciseQuery, setExerciseQuery] = useState("");
  const [groupFilter, setGroupFilter] = useState("Todos");
  const [feedback, setFeedback] = useState(null);
  const [saving, setSaving] = useState(false);
  const [pendingDelete, setPendingDelete] = useState(null);
  // Que parte del historial se esta mirando: "curso" | "proximas" | "historial" | "todas" | "dia".
  //
  // Arranca en "curso" y esa es la decision de fondo de esta lista: un entrenador que asigna una
  // rutina al dia acumula treinta al mes y unas trescientas al ano, y de todas ellas solo sirven hoy
  // las que estan en curso. Con "todas" por defecto la pantalla empeora sola con el uso.
  const [routineFilter, setRoutineFilter] = useState("curso");
  // El dia concreto cuando el filtro es "dia"; "" el resto del tiempo. Es estado aparte del calendario
  // del formulario a proposito: mirar que le toca al socio el jueves no puede cambiar los dias que se
  // le van a asignar.
  const [routineDate, setRoutineDate] = useState("");
  // Que fichas de rutina ha abierto o cerrado el entrenador a mano, por id. Solo las que toco: las
  // demas siguen la regla de abajo, asi que filtrar por otro dia vuelve a abrir lo que toca sin
  // pelearse con lo que el haya decidido.
  const [openRoutines, setOpenRoutines] = useState({});

  const myTrainerId = trainers.find((trainer) => trainer.id === currentUser.id)?.id || "";

  // A quien se le puede asignar hoy: los que no tienen la mensualidad vencida. Es la lista sobre la
  // que va todo en esta pantalla — el buscador de socios y los dos cuadros de arriba —, para que el
  // "3 / 10" cuente lo mismo que se ve debajo.
  const assignableMembers = useMemo(() => withoutExpiredMemberships(members), [members]);

  const visibleMembers = useMemo(() => {
    const query = memberQuery.trim().toLowerCase();

    return assignableMembers.filter((member) => {
      const matchesQuery = !query || member.fullName.toLowerCase().includes(query);
      const matchesMine =
        currentUser.role === "trainer"
          ? !myTrainerId || member.trainerId === myTrainerId
          : !onlyMine || !myTrainerId || member.trainerId === myTrainerId;

      return matchesQuery && matchesMine;
    });
  }, [assignableMembers, memberQuery, onlyMine, myTrainerId, currentUser.role]);

  // Solo se recorta lo que se pinta. Los contadores de arriba y el pie ("X de Y") siguen leyendo
  // `visibleMembers` entera, que si no el total mentiria y siempre diria diez.
  const shownMembers = visibleMembers.slice(0, MAX_VISIBLE_MEMBERS);

  // Se busca en la lista asignable y no en `members`: si al socio elegido se le vence la mensualidad
  // con la pantalla abierta, deja de estar en la lista de la izquierda, y seguir teniendolo cargado a
  // la derecha permitiria asignarle una rutina que ya no le toca.
  const selectedMember =
    assignableMembers.find((member) => member.memberId === selectedMemberId) || null;

  const [assessmentState] = useMemberAssessments(selectedMember?.memberId);

  const memberInjuredZones = useMemo(
    () =>
      assessmentState?.data?.consentAt
        ? assessmentState?.data?.assessments?.[0]?.injuredZones || []
        : [],
    [assessmentState?.data],
  );

  const memberRoutines = useMemo(
    () =>
      routines
        .filter((routine) => routine.memberId === selectedMemberId)
        .slice()
        .sort((a, b) => b.startDate.localeCompare(a.startDate)),
    [routines, selectedMemberId],
  );

  // Los tres cajones, ya contados: el numero va en cada pestana para que se vea donde esta lo que se
  // busca sin tener que entrar a mirar.
  const routineBuckets = useMemo(() => {
    const todayIso = today();
    const buckets = { curso: [], proximas: [], historial: [] };

    memberRoutines.forEach((routine) => buckets[routineState(routine, todayIso)].push(routine));

    return buckets;
  }, [memberRoutines]);

  const visibleRoutines = useMemo(() => {
    if (routineFilter === "dia") {
      // Sin fecha escrita el filtro por dia no puede contestar nada; se ensena todo antes que una
      // lista vacia que parece un error.
      return routineDate
        ? memberRoutines.filter((routine) => coversDay(routine, routineDate))
        : memberRoutines;
    }

    return routineFilter === "todas" ? memberRoutines : routineBuckets[routineFilter];
  }, [memberRoutines, routineBuckets, routineFilter, routineDate]);

  /**
   * Cuales se abren solas: las que el socio entrena hoy, que es a lo que se entra a mirar. Si no hay
   * ninguna vigente se abre la ultima que se le asigno — `memberRoutines` va de mas nueva a mas
   * vieja —, porque una pila de cabeceras cerradas no contesta nada.
   *
   * Se calcula sobre las **visibles** y no sobre todas: con el filtro puesto en un dia suelto, lo que
   * queda es justo lo que se fue a buscar, y encontrarlo cerrado obligaria a un clic de mas.
   */
  const defaultOpenRoutineIds = useMemo(() => {
    const current = visibleRoutines.filter((routine) => routine.currentToday);
    const opened = current.length > 0 ? current : visibleRoutines.slice(0, 1);

    return new Set(opened.map((routine) => routine.id));
  }, [visibleRoutines]);

  /**
   * Las rutinas visibles juntadas por periodo: mismas fechas de inicio y fin y mismos dias marcados.
   *
   * Asignar ejercicios sueltos para el mismo dia deja varias rutinas con la misma cabecera ("Rutina
   * del dia · Hoy · Vigente hoy") repetida una debajo de otra. Para el entrenador es un solo plan, asi
   * que se pintan en una sola tarjeta con todos los ejercicios seguidos. Se agrupa por periodo y no
   * por nombre: dos rutinas que cubren los mismos dias son lo que el socio entrena esos dias.
   * Conserva el orden de `visibleRoutines` (la primera rutina de cada grupo decide donde va).
   */
  const visibleRoutineGroups = useMemo(() => {
    const groups = new Map();

    visibleRoutines.forEach((routine) => {
      const key = `${routine.startDate}|${routine.endDate}|${(routine.days || []).join(",")}`;

      if (!groups.has(key)) {
        groups.set(key, { key, routines: [] });
      }

      groups.get(key).routines.push(routine);
    });

    return Array.from(groups.values());
  }, [visibleRoutines]);

  const memberMealPlans = useMemo(
    () =>
      mealPlans
        .filter((plan) => plan.memberId === selectedMemberId)
        .slice()
        .sort((a, b) => b.startDate.localeCompare(a.startDate)),
    [mealPlans, selectedMemberId],
  );

  const activeExercises = useMemo(() => exercises.filter((exercise) => exercise.active), [exercises]);

  const exerciseById = useMemo(
    () => new Map(exercises.map((exercise) => [exercise.id, exercise])),
    [exercises],
  );

  const { pickableExercises, hiddenByInjuryCount } = useMemo(() => {
    const query = exerciseQuery.trim().toLowerCase();
    const allowed = [];
    let hiddenCount = 0;

    for (const exercise of activeExercises) {
      const matchesQuery = !query || exercise.name.toLowerCase().includes(query);
      const matchesGroup = groupFilter === "Todos" || exercise.primaryMuscleGroup === groupFilter;

      if (!matchesQuery || !matchesGroup) {
        continue;
      }

      const classification = classifyExerciseForInjuries(exercise, memberInjuredZones);
      if (classification.status === "blocked") {
        hiddenCount += 1;
        continue;
      }

      allowed.push({ exercise, classification });
    }

    return { pickableExercises: allowed, hiddenByInjuryCount: hiddenCount };
  }, [activeExercises, exerciseQuery, groupFilter, memberInjuredZones]);

  const blockedLines = useMemo(
    () =>
      lines.filter((line) => {
        const exercise = exerciseById.get(line.exerciseId);
        return (
          exercise && classifyExerciseForInjuries(exercise, memberInjuredZones).status === "blocked"
        );
      }),
    [lines, exerciseById, memberInjuredZones],
  );

  const totals = useMemo(() => {
    const withRoutine = new Set(
      routines.filter((routine) => routine.currentToday).map((routine) => routine.memberId),
    );

    // Los tres se cuentan sobre la misma lista que se ve en el buscador: una rutina vigente de un
    // socio dado de baja o vencido sigue en `routines`, y contarla daria un "4 de 3" imposible ahora
    // que se muestra el total.
    return {
      current: routines.filter((routine) => routine.currentToday).length,
      covered: assignableMembers.filter((member) => withRoutine.has(member.memberId)).length,
      uncovered: assignableMembers.filter((member) => !withRoutine.has(member.memberId)).length,
      members: assignableMembers.length,
      library: activeExercises.length,
    };
  }, [routines, assignableMembers, activeExercises]);

  // Un solo dia marcado no se reparte: el selector de dia de cada ejercicio sobra y el servidor lo
  // descarta igual (RoutinesController.ParseLine).
  const allowsDays = days.length > 1;

  const hasAnyMeal = Boolean(meals.breakfast.trim() || meals.lunch.trim() || meals.dinner.trim());

  /**
   * Marcar o desmarcar un dia. Al quitarlo se limpia de las lineas que lo tenian: un ejercicio puesto
   * en un dia que ya no esta marcado lo rechazaria el servidor, y peor que el error es que el
   * entrenador no vea por que.
   */
  function toggleDay(day) {
    setFeedback(null);
    setDays((current) => {
      if (current.includes(day)) {
        setLines((lines) => lines.map((line) => (line.date === day ? { ...line, date: "" } : line)));
        return current.filter((item) => item !== day);
      }

      return [...current, day].sort();
    });
  }

  /** Los atajos premarcan dias sobre el primero ya marcado; si no hay ninguno, sobre hoy. */
  function applyScope(nextScope) {
    setScope(nextScope);
    const premarked = daysForScope(nextScope, days[0] || today());
    setDays(premarked);
    setLines((current) =>
      current.map((line) => (premarked.includes(line.date) ? line : { ...line, date: "" })),
    );
  }

  /**
   * Agregar no deduplica: repetir un ejercicio en dias distintos es una rutina normal, no un error.
   * Ver `nextLineId` para por que la identidad de la linea dejo de ser el ejercicio.
   */
  function addExercise(exercise) {
    setFeedback(null);
    setLines((current) => [
      ...current,
      { ...emptyLine, lineId: nextLineId(), exerciseId: exercise.id, exerciseName: exercise.name },
    ]);
  }

  function updateLine(lineId, field, value) {
    setLines((current) =>
      current.map((line) => (line.lineId === lineId ? { ...line, [field]: value } : line)),
    );
  }

  function removeLine(lineId) {
    setLines((current) => current.filter((line) => line.lineId !== lineId));
  }

  function moveLine(index, delta) {
    const target = index + delta;
    if (target < 0 || target >= lines.length) {
      return;
    }

    setLines((current) => {
      const next = [...current];
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  /**
   * Limpia lo asignado (ejercicios, comidas, notas) y deja los dias marcados donde estaban. Volver a
   * "hoy" tras cada guardado obligaba a buscar de nuevo el dia y el mes que se estaban planificando;
   * para volver a hoy estan los botones "Hoy / Una semana / Un mes".
   */
  function resetForm() {
    setLines([]);
    setMeals({ breakfast: "", lunch: "", dinner: "" });
    setNotes("");
  }

  async function submit(event) {
    event.preventDefault();

    if (!selectedMemberId) {
      setFeedback({ ok: false, message: "Elige un socio de la lista." });
      return;
    }

    if (days.length === 0) {
      setFeedback({ ok: false, message: "Marca en el calendario al menos un dia." });
      return;
    }

    if (mode === "dieta") {
      await submitMealPlan();
      return;
    }

    if (lines.length === 0) {
      setFeedback({ ok: false, message: "Agrega al menos un ejercicio a la rutina." });
      return;
    }

    if (blockedLines.length > 0) {
      const blockedNames = Array.from(new Set(blockedLines.map((line) => line.exerciseName))).join(
        ", ",
      );
      setFeedback({
        ok: false,
        message: `Quita los ejercicios contraindicados para las lesiones de este socio antes de asignar: ${blockedNames}.`,
      });
      return;
    }

    setSaving(true);
    // Ni nombre ni entrenador viajan: los dos los pone el servidor. El nombre sale del alcance que
    // quede marcado (RoutineRules.DefaultName, las mismas etiquetas que proponia el campo que habia
    // aqui) y el entrenador es el del socio, o el que asigna cuando es entrenador y el socio no tiene
    // — exactamente lo que este formulario preseleccionaba (RoutinesController.ResolveTrainerAsync).
    const result = await onSaveRoutine({
      memberId: selectedMemberId,
      scope,
      days,
      notes: notes.trim() || null,
      exercises: lines.map((line) => ({
        exerciseId: line.exerciseId,
        // El orden en pantalla es el orden de la sesion; el servidor lo guarda en Position.
        date: allowsDays && line.date ? line.date : null,
        sets: Number(line.sets) || 0,
        reps: line.reps,
        restSeconds: line.restSeconds === "" ? null : Number(line.restSeconds),
        targetWeightKg: line.targetWeightKg === "" || line.targetWeightKg == null ? null : Number(line.targetWeightKg),
        notes: line.notes.trim() || null,
      })),
    });
    setSaving(false);

    setFeedback(result);
    if (result.ok) {
      resetForm();
    }
  }

  /**
   * La dieta de los dias marcados. Las tres comidas se guardan tal y como se escriben: un plan de
   * alimentacion de verdad es un dominio entero, y ninguna estructura inventada aqui sin un
   * nutricionista mejoraria lo que el entrenador escribe hoy en un papel.
   */
  async function submitMealPlan() {
    const breakfast = meals.breakfast.trim();
    const lunch = meals.lunch.trim();
    const dinner = meals.dinner.trim();

    // Las tres vacias no son una dieta: seria una tarjeta en blanco en el telefono del socio, con la
    // apariencia de que alguien le mando algo. El servidor lo rechaza igual; esto solo evita el viaje.
    if (!breakfast && !lunch && !dinner) {
      setFeedback({ ok: false, message: "Escribe al menos una de las tres comidas." });
      return;
    }

    setSaving(true);
    // Mismo criterio que la rutina: el nombre por defecto ("Plan de alimentacion") y el entrenador
    // los resuelve MealPlansController.
    const result = await onSaveMealPlan({
      memberId: selectedMemberId,
      days,
      breakfast: breakfast || null,
      lunch: lunch || null,
      dinner: dinner || null,
      notes: notes.trim() || null,
    });
    setSaving(false);

    setFeedback(result);
    if (result.ok) {
      resetForm();
    }
  }

  /**
   * Las pestanas y el campo de fecha son **un solo mando**, no dos filtros que se acumulan.
   *
   * Cruzarlos deja combinaciones que no contestan nada — "En curso" mas una fecha del mes pasado da
   * cero — y el entrenador no tendria por que adivinar cual de los dos le vacio la lista. Asi elegir
   * uno suelta el otro, y en la pantalla siempre hay exactamente una cosa marcada.
   */
  function showRoutineBucket(value) {
    setRoutineFilter(value);
    setRoutineDate("");
  }

  function showRoutineDay(value) {
    setRoutineDate(value);
    // Borrar la fecha a mano devuelve al cajon por defecto en vez de dejar la lista entera abierta.
    setRoutineFilter(value ? "dia" : "curso");
  }

  // Lo abierto se guarda por grupo: una tarjeta junta varias rutinas y se pliega entera.
  function isRoutineGroupOpen(group) {
    return (
      openRoutines[group.key] ?? group.routines.some((routine) => defaultOpenRoutineIds.has(routine.id))
    );
  }

  function toggleRoutineGroup(group) {
    setOpenRoutines((current) => ({ ...current, [group.key]: !isRoutineGroupOpen(group) }));
  }

  async function confirmDelete() {
    const result =
      pendingDelete.kind === "dieta"
        ? await onDeleteMealPlan(pendingDelete.id)
        : await onDeleteRoutine(pendingDelete.id);

    setPendingDelete(null);
    setFeedback(result);
  }

  return (
    <section className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {/* Los dos cuadros de socios llevan el total detras ("3 / 10"): un 3 suelto no dice si el
            gimnasio va bien o mal, y el mismo 3 puede ser casi todos o casi ninguno. Los otros dos no
            lo llevan porque no cuentan socios — son rutinas y ejercicios, y no hay sobre cuantos. */}
        {[
          ["Rutinas vigentes hoy", totals.current, null, "text-emerald-600 dark:text-emerald-400"],
          ["Socios con rutina", totals.covered, totals.members, "text-slate-900 dark:text-white"],
          ["Socios sin rutina", totals.uncovered, totals.members, "text-amber-600 dark:text-amber-400"],
          ["Ejercicios en biblioteca", totals.library, null, "text-sky-600 dark:text-sky-400"],
        ].map(([label, value, outOf, tone]) => (
          <article
            key={label}
            className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
          >
            <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">{label}</p>
            <p className={`mt-2 text-2xl font-bold ${tone}`}>
              {value}
              {outOf === null ? null : (
                <span className="ml-1 text-base font-semibold text-slate-400 dark:text-slate-500">
                  / {outOf}
                </span>
              )}
            </p>
          </article>
        ))}
      </div>

      {/* Encima del formulario a proposito: lo primero que un entrenador quiere saber al abrir esta
          pantalla no es a quien le asigna hoy, sino quien no esta cumpliendo lo de la semana pasada. */}
      <AdherencePanel trainerId={myTrainerId} onlyMine={onlyMine} />

      {activeExercises.length === 0 ? (
        <div className="rounded-2xl border border-amber-200 bg-amber-50 px-5 py-4 text-sm text-amber-900 dark:border-amber-900 dark:bg-amber-950/30 dark:text-amber-100">
          La biblioteca de ejercicios esta vacia, asi que todavia no hay nada que asignar. Ve a{" "}
          <span className="font-semibold">Ejercicios</span> y crea los primeros, o importa el catalogo
          sugerido con un clic.
        </div>
      ) : null}

      <div className="grid gap-6 xl:grid-cols-[300px_minmax(0,1fr)]">
        {/* La misma forma que la tabla de Clientes (`MembersTable`), y no una lista de tarjetas
            sueltas: el contenedor no lleva padding, cada fila pone el suyo, y asi la franja de color
            del estado queda **pegada al borde** del cuadro en lugar de flotar a 16px de el. Las filas
            se separan con una linea de ancho completo (`divide-y`) en vez de con un hueco, que es lo
            que hace que se lean como un listado y no como fichas.
            `overflow-hidden` es lo que recorta esas franjas contra la esquina redondeada; sin el
            sobresalen por las cuatro puntas. */}
        <div className="overflow-hidden rounded-2xl border border-slate-200/80 bg-white dark:border-slate-800 dark:bg-slate-900">
          {/* La cabecera lleva franja tambien, y verde fija: no es el estado de nadie, es el mismo
              rail de la tabla de Clientes, que ahi arranca en la celda "Miembro" y baja hasta el pie.
              Continuo de arriba abajo, el borde izquierdo se lee como uno solo. */}
          <div className="border-l-4 border-l-emerald-500 px-4 py-3 dark:border-l-emerald-400">
            <h2 className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
              Socio
            </h2>
            <input
              value={memberQuery}
              onChange={(event) => setMemberQuery(event.target.value)}
              placeholder="Buscar por nombre..."
              className="mt-2 h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
            />

            {currentUser.role === "trainer" ? (
              <p className="mt-2 text-xs font-medium text-emerald-600 dark:text-emerald-400">
                Mostrando únicamente tus miembros asignados
              </p>
            ) : myTrainerId ? (
              <label className="mt-3 flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={onlyMine}
                  onChange={(event) => setOnlyMine(event.target.checked)}
                  className="h-4 w-4 rounded border-slate-300 text-emerald-600 focus:ring-emerald-500 dark:border-slate-600"
                />
                <span className="font-semibold text-slate-700 dark:text-slate-300">Solo mis miembros</span>
              </label>
            ) : null}
          </div>

          {/* 🔴 La linea entre filas la pone cada fila con `border-b`, **no** un `divide-y` en este
              contenedor, aunque sea lo que hace la tabla de Clientes. Alli funciona porque el
              `divide-y` esta en el `tbody` y la franja de color en el `td`; aqui las dos irian sobre
              el mismo elemento y `divide-{color}` pierde el color de la franja: emite `border-color`
              — las cuatro caras — en un selector de hermanos que gana por especificidad a
              `border-l-amber-500`. Se vio en el navegador: la primera fila conservaba su color y
              todas las demas salian grises.
              Por lo mismo el color va siempre por cara (`border-b-*`, `border-t-*`) y nunca con el
              `border-{color}` global, que ademas `index.css` reescribe para `border-gray-200`. */}
          <div className="max-h-96 overflow-y-auto border-t border-t-slate-200/80 dark:border-t-slate-800">
            {visibleMembers.length === 0 ? (
              <p className="px-4 py-6 text-sm text-slate-500 dark:text-slate-400">
                {members.length === 0
                  ? "No hay socios registrados."
                  : assignableMembers.length === 0
                    ? "Ningun socio tiene la mensualidad al dia. Registra el pago en Finanzas y volveran a aparecer aqui."
                    : onlyMine
                      ? "Ningun socio te esta asignado todavia. Administracion los reparte en Clases → Asignacion de entrenadores."
                      : "Ningun socio coincide con ese nombre."}
              </p>
            ) : (
              shownMembers.map((member) => {
                const isSelected = selectedMemberId === member.memberId;
                const hasCurrent = routines.some(
                  (routine) => routine.memberId === member.memberId && routine.currentToday,
                );
                // La misma franja de color que la tabla de Clientes, del mismo sitio
                // (`membershipStatus.js`) y no de un mapa copiado: verde al dia, ambar por vencer,
                // gris suspendida o cancelada. Roja no se vera aqui — un socio vencido no entra en
                // esta lista (ver `withoutExpiredMemberships`) — y eso es correcto: la franja dice lo
                // mismo en las dos pantallas, solo que aqui esa fila no existe.
                const style = getMembershipStatusStyle(member.status, member.tailwindClass);

                return (
                  <button
                    key={member.memberId}
                    type="button"
                    onClick={() => {
                      setSelectedMemberId(member.memberId);
                      setFeedback(null);
                    }}
                    className={`flex w-full items-center gap-3 border-b border-l-4 border-b-slate-200/80 px-4 py-3 text-left transition last:border-b-0 dark:border-b-slate-800 ${
                      style.accent
                    } ${
                      // El elegido se marca solo con relleno, sin el anillo que llevaba antes: un
                      // recuadro dentro de una fila que va de borde a borde contradice el listado
                      // entero. Gris y no un tono de color, que aqui los colores ya significan el
                      // estado de la mensualidad. `slate-200` y no `slate-100`: sobre el blanco de la
                      // tarjeta el 100 casi no se ve, y esta fila decide todo lo de la derecha.
                      isSelected ? "bg-slate-200 dark:bg-slate-800" : style.hover
                    }`}
                  >
                    {/* El cuadro redondeado de siempre, no un circulo: es el que usa
                        `MemberAvatar` por defecto y con el que se ve la misma persona en Miembros y
                        en Check-in. El `rounded-full` que habia aqui era la unica excepcion. */}
                    <MemberAvatar member={member} />
                    <span className="min-w-0 flex-1">
                      <span className="block truncate text-sm font-semibold text-slate-950 dark:text-white">
                        {member.fullName}
                      </span>
                      <span className="block truncate text-xs text-slate-500 dark:text-slate-400">
                        {member.trainerName || "Sin entrenador"}
                      </span>
                    </span>
                    <span
                      title={hasCurrent ? "Tiene rutina vigente" : "Sin rutina vigente"}
                      className={`h-2 w-2 shrink-0 rounded-full ${
                        hasCurrent ? "bg-emerald-500" : "bg-slate-300 dark:bg-slate-600"
                      }`}
                    />
                  </button>
                );
              })
            )}
          </div>

          {/* Fuera del contenedor que hace scroll, para que el recuento no se vaya hacia arriba al
              bajar por la lista. Se dicen los dos numeros siempre: con tres socios pone "3 de 3", y
              es la unica senal de que faltan los demas cuando el gimnasio tiene mas de diez. */}
          {visibleMembers.length > 0 ? (
            <p className="border-t border-l-4 border-t-slate-200/80 border-l-emerald-500 px-4 py-3 text-center text-xs text-slate-500 dark:border-t-slate-800 dark:border-l-emerald-400 dark:text-slate-400">
              Mostrando {shownMembers.length} de {visibleMembers.length}{" "}
              {visibleMembers.length === 1 ? "socio" : "socios"}.
            </p>
          ) : null}
        </div>

        <div className="space-y-6">
          {!selectedMember ? (
            <div className="rounded-2xl border border-dashed border-slate-300 bg-white px-5 py-12 text-center text-sm text-slate-500 dark:border-slate-700 dark:bg-slate-900 dark:text-slate-400">
              Elige un socio en la lista para ver su rutina y asignarle una nueva.
            </div>
          ) : (
            <>
              {canAssignRoutines ? (
                <form
                  onSubmit={submit}
                  className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
                >
                  <div className="flex flex-wrap items-baseline justify-between gap-2">
                    <h2 className="text-lg font-bold">Asignar rutina a {selectedMember.fullName}</h2>
                    <p className="text-sm text-slate-500">
                      {days.length === 0
                        ? "Sin dias marcados"
                        : `${days.length} ${days.length === 1 ? "dia" : "dias"} · ${formatDate(days[0])}${
                            days.length > 1 ? ` → ${formatDate(days[days.length - 1])}` : ""
                          }`}
                    </p>
                  </div>

                  {/* Lo que hay que tener a la vista antes de recetar: lesiones, condiciones, objetivo
                      y disponibilidad, o el aviso de que el socio aun no tiene evaluacion. */}
                  <div className="mt-3">
                    <AssessmentSummary memberId={selectedMember.memberId} state={assessmentState} />
                  </div>

                  {/* Los dias se marcan en el calendario, no en un campo de fecha, asi que es lo que
                      se mira: se lleva la columna ancha. Los atajos Hoy / Semana / Mes se apilan a su
                      derecha en vez de ir en fila encima — en fila gastaban el ancho entero para tres
                      botones y dejaban al calendario apretado debajo, y ahi al lado se ve en el acto
                      que dias premarco el que se pulso. */}
                  <div className="mt-4 grid gap-4 lg:grid-cols-[minmax(0,420px)_minmax(0,220px)]">
                    <RoutineDaysCalendar days={days} todayIso={today()} onToggleDay={toggleDay} />

                    {/* min-w-0: un fieldset no encoge por debajo de su contenido y sin esto desborda
                        la columna de la rejilla. */}
                    <fieldset className="min-w-0">
                      <legend className="text-xs font-semibold uppercase tracking-wide">Para cuando</legend>
                      <div className="mt-2 grid gap-2">
                        {scopes.map((item) => (
                          <button
                            key={item.value}
                            type="button"
                            onClick={() => applyScope(item.value)}
                            className={`rounded-xl border px-3 py-2.5 text-left transition ${
                              scope === item.value
                                ? "border-emerald-400 bg-emerald-50 text-emerald-800 shadow-sm dark:border-emerald-500 dark:bg-emerald-950/40 dark:text-emerald-100"
                                : "border-slate-200 bg-white text-slate-600 hover:border-emerald-200 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-300"
                            }`}
                          >
                            {/* El icono ocupa exactamente la altura de la linea del titulo (20px),
                                asi que `items-start` los alinea sin correcciones, y la pista queda
                                debajo del titulo y no debajo del dibujo. `min-w-0` para que en la
                                columna estrecha la pista parta linea en vez de desbordar. */}
                            <span className="flex items-start gap-2">
                              <span className="h-5 w-5 shrink-0">{item.icon}</span>
                              <span className="min-w-0">
                                <span className="block text-sm font-bold">{item.label}</span>
                                <span className="block text-xs opacity-80">{item.hint}</span>
                              </span>
                            </span>
                          </button>
                        ))}
                      </div>
                    </fieldset>
                  </div>

                  {/* Que se le asigna a los dias marcados: lo unico que cambia es si lo que se llena es
                      la biblioteca de ejercicios o las tres comidas.
                      Los dos en fila y a lo ancho, no dentro de la columna de los atajos: ahi caben a
                      110px cada uno, que no da ni para la pista ni para el dibujo de la esquina, y la
                      pista partiria en cuatro renglones. Asi la pareja mide lo mismo que el calendario
                      y la columna juntos y queda justo debajo de ellos. */}
                  <fieldset className="mt-5">
                    <legend className="text-xs font-semibold uppercase tracking-wide">
                      Que se asigna a esos dias
                    </legend>
                    <div className="mt-2 grid gap-4 sm:grid-cols-2">
                      {assignables.map((item) => (
                        <button
                          key={item.value}
                          type="button"
                          onClick={() => {
                            setMode(item.value);
                            setFeedback(null);
                          }}
                          aria-pressed={mode === item.value}
                          className={`relative overflow-hidden rounded-xl border px-3 py-3 text-left transition ${
                            mode === item.value ? item.on : item.off
                          }`}
                        >
                          {/* El emblema es marca de agua: ocupa el flanco derecho entero y **se sale
                              por arriba y por abajo**, que es lo que lo recorta el `overflow-hidden`
                              del boton. El recorte es la gracia — un dibujo que cabe entero flota, y
                              uno que se sale llena. La caja mide 144px contra los ~62px de alto del
                              cuadro: la pesa se pinta a 110x90 y pierde 14px por arriba y por abajo,
                              y los cubiertos a 87x102 pierden 20, o sea que del tenedor se ve la
                              mitad de abajo de las puas, el cuenco entero y casi todo el mango.
                              Lo que **no** vuelve es lo de antes: ni el halo girado ni el degradado.
                              Grande no quiere decir un azulejo de color pegado al borde — sigue
                              siendo la silueta plana, derecha y tenue.
                              Solo se corta arriba y abajo. La caja se sale 16px por la derecha
                              (`-right-4`) para que al crecer no se aleje del borde, y al dibujo le
                              quedan 2-4px de aire por ese lado: roza el borde sin llegar a cortarse,
                              que es lo que hace que se lea como fondo y no como un fallo.
                              Por la izquierda sobra sitio en la tarjeta ancha. El sitio mas justo
                              **no** es el movil sino la franja de ~660px, donde el par ya va en dos
                              columnas pero la pantalla aun no dio la suya al calendario: ahi la
                              tarjeta baja a 277px y la pesa entra 8.6px por debajo del final de la
                              pista. Se deja asi: el dibujo va al 30% y detras del texto, que es para
                              lo que sirve una marca de agua. Si alguna vez estorba, lo que se toca es
                              `-right-4`, no el tamano.
                              🔴 **Para medir esto no vale `getBoundingClientRect` sobre un `path`
                              recto**: no cuenta el grosor del trazo, asi que devuelve la geometria y
                              no lo pintado — por ahi salieron unas medidas cortas que dieron por
                              bueno un margen que no era. Con las figuras rellenas de ahora ya coincide,
                              pero si vuelve un trazo hay que sumarle la mitad del grosor a mano.
                              El tono es `iconTone`, el mismo con el que ya se tinta el logo del
                              titulo, de modo que celeste y naranja siguen siendo los de siempre; lo
                              unico que cambia es la opacidad, que es lo que lo vuelve fondo.
                              Es decoracion: `aria-hidden` para que el lector de pantalla no lo anuncie
                              y sin eventos para que no se coma el clic. Va antes que el texto en el
                              DOM y el texto lleva `relative`, asi que queda debajo sin pelear por un
                              z-index. */}
                          <span
                            aria-hidden="true"
                            className={`pointer-events-none absolute -right-4 top-1/2 h-36 w-36 -translate-y-1/2 opacity-30 dark:opacity-40 ${item.iconTone}`}
                          >
                            {item.art}
                          </span>
                          <span className="relative flex items-start gap-2">
                            {/* El logo lleva el color del cuadro tambien en reposo: si solo se tinera
                                al elegirlo, los dos serian iguales hasta pulsar uno, que es justo lo
                                que hay que evitar. */}
                            <span className={`h-5 w-5 shrink-0 ${item.iconTone}`}>{item.icon}</span>
                            <span className="min-w-0">
                              <span className="block text-sm font-bold">{item.label}</span>
                              <span className="block text-xs opacity-80">{item.hint}</span>
                            </span>
                          </span>
                        </button>
                      ))}
                    </div>
                  </fieldset>

                  {mode === "dieta" ? (
                    <div className="mt-5 grid gap-4 lg:grid-cols-3">
                      {[
                        ["breakfast", "Desayuno", "Ej: 3 huevos, avena con fruta, cafe sin azucar."],
                        ["lunch", "Almuerzo", "Ej: 150 g de pollo, arroz integral, ensalada."],
                        ["dinner", "Cena", "Ej: pescado al horno, verduras al vapor."],
                      ].map(([key, label, placeholder]) => (
                        <label
                          key={key}
                          className="flex flex-col rounded-2xl border border-slate-200/80 p-3 dark:border-slate-800"
                        >
                          <span className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                            {label}
                          </span>
                          {/* Texto libre: lo que el entrenador escribiria en un papel. Estructurarlo
                              (alimentos, cantidades, calorias) es un dominio entero y se decide con un
                              nutricionista, no aqui. */}
                          <textarea
                            value={meals[key]}
                            onChange={(event) =>
                              setMeals((current) => ({ ...current, [key]: event.target.value }))
                            }
                            maxLength={1000}
                            rows={6}
                            placeholder={placeholder}
                            className="mt-2 w-full flex-1 rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                          />
                        </label>
                      ))}
                    </div>
                  ) : null}

                  <div
                    className={`mt-5 gap-5 lg:grid-cols-[minmax(0,260px)_minmax(0,1fr)] ${
                      mode === "rutina" ? "grid" : "hidden"
                    }`}
                  >
                    <div className="rounded-2xl border border-slate-200/80 p-3 dark:border-slate-800">
                      <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                        Biblioteca
                      </p>
                      <input
                        value={exerciseQuery}
                        onChange={(event) => setExerciseQuery(event.target.value)}
                        placeholder="Buscar ejercicio"
                        className="mt-2 h-9 w-full rounded-lg border border-slate-200 bg-white px-2.5 text-sm dark:border-slate-700 dark:bg-slate-950"
                      />
                      <select
                        value={groupFilter}
                        onChange={(event) => setGroupFilter(event.target.value)}
                        className="mt-2 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
                      >
                        <option value="Todos">Todos los grupos</option>
                        {Object.entries(muscleGroupLabels).map(([value, label]) => (
                          <option key={value} value={value}>
                            {label}
                          </option>
                        ))}
                      </select>

                      {memberInjuredZones.length > 0 ? (
                        <div className="mt-2 rounded-xl border border-amber-200 bg-amber-50/80 px-2.5 py-2 text-xs text-amber-900 dark:border-amber-900/60 dark:bg-amber-950/40 dark:text-amber-200">
                          <span className="font-bold">
                            Filtro de seguridad activo ({memberInjuredZones.map(zoneLabel).join(", ")}):
                          </span>{" "}
                          {hiddenByInjuryCount > 0
                            ? `se ${
                                hiddenByInjuryCount === 1
                                  ? "ocultó 1 ejercicio contraindicado"
                                  : `ocultaron ${hiddenByInjuryCount} ejercicios contraindicados`
                              }.`
                            : "sin ejercicios contraindicados en esta vista."}
                        </div>
                      ) : null}

                      <div className="mt-2 max-h-72 space-y-1 overflow-y-auto">
                        {pickableExercises.length === 0 ? (
                          <p className="px-1 py-3 text-xs text-slate-500 dark:text-slate-400">
                            {hiddenByInjuryCount > 0
                              ? "Ningún ejercicio disponible (se ocultaron los contraindicados por lesión)."
                              : "Ningun ejercicio coincide."}
                          </p>
                        ) : (
                          pickableExercises.map(({ exercise, classification }) => {
                            // Cuantas veces ya esta en la rutina. Antes esto deshabilitaba el boton;
                            // ahora solo informa, porque repetir un ejercicio en otro dia es legitimo
                            // (ver `nextLineId`). Se sigue diciendo, porque agregarlo dos veces sin
                            // querer tambien pasa.
                            const added = lines.filter((line) => line.exerciseId === exercise.id).length;

                            return (
                              <button
                                key={exercise.id}
                                type="button"
                                onClick={() => addExercise(exercise)}
                                className="w-full rounded-lg px-2 py-1.5 text-left text-sm transition hover:bg-slate-50 dark:hover:bg-slate-800/60"
                              >
                                <span className="block truncate font-semibold">{exercise.name}</span>
                                <span className="block truncate text-xs text-slate-500 dark:text-slate-400">
                                  {muscleGroupLabels[exercise.primaryMuscleGroup] ||
                                    exercise.primaryMuscleGroup}
                                  {exercise.machineAvailable ? "" : " · maquina no disponible"}
                                  {added > 0 ? ` · ya agregado${added > 1 ? ` ×${added}` : ""}` : ""}
                                </span>
                                {classification.status === "modifiable" ? (
                                  <span className="mt-1 inline-flex max-w-full items-center truncate rounded-full border border-amber-300 bg-amber-50 px-2 py-0.5 text-[11px] font-semibold text-amber-800 dark:border-amber-700 dark:bg-amber-950/60 dark:text-amber-200">
                                    Ajustable · Adaptar peso/técnica (
                                    {classification.matchedZones.map(zoneLabel).join(", ")})
                                  </span>
                                ) : null}
                              </button>
                            );
                          })
                        )}
                      </div>
                    </div>

                    <div>
                      <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                        Ejercicios de la rutina ({lines.length})
                      </p>

                      {lines.length === 0 ? (
                        <p className="mt-2 rounded-xl border border-dashed border-slate-300 px-4 py-8 text-center text-sm text-slate-500 dark:border-slate-700 dark:text-slate-400">
                          Elige ejercicios de la biblioteca. El orden en que los agregues es el orden en
                          que el socio los hara.
                        </p>
                      ) : (
                        <ul className="mt-2 space-y-2">
                          {lines.map((line, index) => {
                            const lineExercise = exerciseById.get(line.exerciseId);
                            const lineInjury = lineExercise
                              ? classifyExerciseForInjuries(lineExercise, memberInjuredZones)
                              : { status: "safe", matchedZones: [] };

                            return (
                            <li
                              key={line.lineId}
                              className={`rounded-xl border p-3 ${
                                lineInjury.status === "blocked"
                                  ? "border-rose-300 bg-rose-50/40 dark:border-rose-800 dark:bg-rose-950/20"
                                  : lineInjury.status === "modifiable"
                                    ? "border-amber-200 dark:border-amber-900/60"
                                    : "border-slate-200 dark:border-slate-800"
                              }`}
                            >
                              <div className="flex items-start justify-between gap-2">
                                <p className="text-sm font-bold">
                                  <span className="text-slate-400">{index + 1}.</span> {line.exerciseName}
                                </p>
                                <div className="flex shrink-0 items-center gap-1">
                                  <button
                                    type="button"
                                    onClick={() => moveLine(index, -1)}
                                    disabled={index === 0}
                                    aria-label="Subir"
                                    className="rounded px-1.5 text-slate-400 hover:text-slate-700 disabled:opacity-30 dark:hover:text-slate-200"
                                  >
                                    ↑
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => moveLine(index, 1)}
                                    disabled={index === lines.length - 1}
                                    aria-label="Bajar"
                                    className="rounded px-1.5 text-slate-400 hover:text-slate-700 disabled:opacity-30 dark:hover:text-slate-200"
                                  >
                                    ↓
                                  </button>
                                  <button
                                    type="button"
                                    onClick={() => removeLine(line.lineId)}
                                    className="rounded px-1.5 text-xs font-semibold text-rose-600 hover:text-rose-700"
                                  >
                                    Quitar
                                  </button>
                                </div>
                              </div>

                              {lineInjury.status === "blocked" ? (
                                <p className="mt-1.5 rounded-lg border border-rose-200 bg-rose-50 px-2.5 py-1.5 text-xs font-semibold text-rose-700 dark:border-rose-900/60 dark:bg-rose-950/40 dark:text-rose-200">
                                  Contraindicado para {lineInjury.matchedZones.map(zoneLabel).join(", ")}: quita este ejercicio antes de asignar la rutina.
                                </p>
                              ) : lineInjury.status === "modifiable" ? (
                                <p className="mt-1.5 rounded-lg border border-amber-200 bg-amber-50 px-2.5 py-1.5 text-xs font-medium text-amber-800 dark:border-amber-900/60 dark:bg-amber-950/40 dark:text-amber-200">
                                  Ajustable para {lineInjury.matchedZones.map(zoneLabel).join(", ")}: puedes indicar peso o técnica adaptada en Notas (opcional).
                                </p>
                              ) : null}

                              <div className="mt-2 grid gap-2 sm:grid-cols-2 lg:grid-cols-5">
                                <label className="block">
                                  <span className="text-[11px] font-semibold uppercase text-slate-500">
                                    Series
                                  </span>
                                  <input
                                    type="number"
                                    min="1"
                                    max="20"
                                    value={line.sets}
                                    onChange={(event) => updateLine(line.lineId, "sets", event.target.value)}
                                    required
                                    className="mt-1 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                                  />
                                </label>
                                <label className="block">
                                  <span className="text-[11px] font-semibold uppercase text-slate-500">
                                    Repeticiones
                                  </span>
                                  <input
                                    value={line.reps}
                                    onChange={(event) => updateLine(line.lineId, "reps", event.target.value)}
                                    maxLength={40}
                                    required
                                    placeholder="8-10 / 30 seg"
                                    className="mt-1 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                                  />
                                </label>
                                <label className="block">
                                  <span className="text-[11px] font-semibold uppercase text-slate-500">
                                    Descanso (seg)
                                  </span>
                                  <input
                                    type="number"
                                    min="0"
                                    max="900"
                                    value={line.restSeconds}
                                    onChange={(event) =>
                                      updateLine(line.lineId, "restSeconds", event.target.value)
                                    }
                                    className="mt-1 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                                  />
                                </label>
                                <label className="block">
                                  <span className="text-[11px] font-semibold uppercase text-slate-500">
                                    Peso sugerido (kg)
                                  </span>
                                  {/* Opcional: con que empezar. El socio apunta en cada serie el peso
                                      que de verdad movio, y puede subirlo de una serie a otra. */}
                                  <input
                                    type="number"
                                    min="0"
                                    max="500"
                                    step="0.5"
                                    value={line.targetWeightKg ?? ""}
                                    onChange={(event) =>
                                      updateLine(line.lineId, "targetWeightKg", event.target.value)
                                    }
                                    placeholder="Opcional"
                                    className="mt-1 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                                  />
                                </label>
                                {allowsDays ? (
                                  <label className="block">
                                    <span className="text-[11px] font-semibold uppercase text-slate-500">
                                      Dia
                                    </span>
                                    {/* Las opciones son los dias marcados, no los siete de la semana:
                                        elegir un martes que no esta marcado dejaria el ejercicio en un
                                        dia que el socio no entrena, y no lo veria nunca. */}
                                    <select
                                      value={line.date}
                                      onChange={(event) =>
                                        updateLine(line.lineId, "date", event.target.value)
                                      }
                                      className="mt-1 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                                    >
                                      <option value="">Todos los dias</option>
                                      {days.map((day) => (
                                        <option key={day} value={day}>
                                          {formatDayLabel(day)}
                                        </option>
                                      ))}
                                    </select>
                                  </label>
                                ) : null}
                              </div>

                              <input
                                value={line.notes}
                                onChange={(event) => updateLine(line.lineId, "notes", event.target.value)}
                                maxLength={500}
                                placeholder="Nota para este ejercicio (opcional)"
                                className="mt-2 h-9 w-full rounded-lg border border-slate-200 bg-white px-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                              />
                            </li>
                            );
                          })}
                        </ul>
                      )}
                    </div>
                  </div>

                  {/* Las notas son de los dos modos por igual — valen para la rutina y para la dieta, y
                      el marcador de arriba es lo unico que decide a cual se le estan escribiendo — asi
                      que van aqui abajo, detras del bloque que cambia con el modo: debajo de las tres
                      comidas en dieta y debajo de la biblioteca en rutina, sin cambiar de sitio.
                      Es el ultimo recado antes de guardar, y ese es el momento en que se escribe: antes
                      de llenar la rutina todavia no se sabe que advertirle. Son opcionales: sin ellas
                      la tarjeta del socio simplemente no lleva nota. */}
                  <label className="mt-5 block rounded-2xl border border-slate-200/80 p-3 sm:max-w-md dark:border-slate-800">
                    <span className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                      Notas para el socio (opcional)
                    </span>
                    <textarea
                      value={notes}
                      onChange={(event) => setNotes(event.target.value)}
                      maxLength={500}
                      rows={3}
                      placeholder={
                        mode === "dieta"
                          ? "Toma agua entre comidas."
                          : "Calienta 10 minutos antes de empezar."
                      }
                      className="mt-2 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
                    />
                  </label>

                  {feedback ? (
                    <p
                      className={`mt-4 rounded-xl px-4 py-3 text-sm font-medium ${
                        feedback.ok
                          ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-200"
                          : "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-200"
                      }`}
                      aria-live="polite"
                    >
                      {feedback.message}
                    </p>
                  ) : null}

                  <div className="mt-5 flex flex-wrap gap-3">
                    <button
                      type="submit"
                      disabled={
                        saving ||
                        (mode === "dieta" ? !hasAnyMeal : lines.length === 0 || blockedLines.length > 0)
                      }
                      className="h-11 rounded-xl bg-emerald-500 px-6 text-sm font-bold text-white shadow-md shadow-emerald-500/20 transition hover:bg-emerald-600 disabled:opacity-40"
                    >
                      {saving ? "Asignando..." : mode === "dieta" ? "Asignar dieta" : "Asignar rutina"}
                    </button>
                    {lines.length > 0 || hasAnyMeal ? (
                      <button
                        type="button"
                        onClick={resetForm}
                        className="h-11 rounded-xl border border-slate-200 px-5 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                      >
                        Limpiar
                      </button>
                    ) : null}
                  </div>
                </form>
              ) : null}

              <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <h2 className="text-lg font-bold">Rutinas de {selectedMember.fullName}</h2>
                  <p className="text-sm text-slate-500">
                    {visibleRoutines.length === memberRoutines.length
                      ? `${memberRoutines.length} en total`
                      : `${visibleRoutines.length} de ${memberRoutines.length}`}
                  </p>
                </div>

                {memberRoutines.length > 0 ? (
                  <div className="mt-3 space-y-2">
                    {/* Los tres cajones con su cuenta. Es lo que impide que esta lista empeore con el
                        uso: lo que se mira a diario cabe en "En curso" y no crece, y el monton se
                        queda en "Historial", que solo se abre cuando se va a buscar algo viejo. */}
                    <div className="flex flex-wrap gap-2" role="group" aria-label="Filtrar rutinas">
                      {[
                        ["curso", "En curso", routineBuckets.curso.length],
                        ["proximas", "Proximas", routineBuckets.proximas.length],
                        ["historial", "Historial", routineBuckets.historial.length],
                        ["todas", "Todas", memberRoutines.length],
                      ].map(([value, label, count]) => (
                        <button
                          key={value}
                          type="button"
                          onClick={() => showRoutineBucket(value)}
                          aria-pressed={routineFilter === value}
                          className={`h-9 rounded-xl border px-3 text-sm font-semibold transition ${
                            routineFilter === value
                              ? "border-emerald-400 bg-emerald-50 text-emerald-800 dark:border-emerald-500 dark:bg-emerald-950/40 dark:text-emerald-100"
                              : "border-slate-200 text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                          }`}
                        >
                          {label} <span className="opacity-60">({count})</span>
                        </button>
                      ))}
                    </div>

                    {/* Y para la pregunta exacta, un dia. Por dia y no por rango: con dias sueltos
                        marcados, un rango diria que si a rutinas que ese dia no se entrenan. */}
                    <div className="flex flex-wrap items-center gap-2">
                      <label className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wide text-slate-500 dark:text-slate-400">
                        Ver las de un dia
                        <input
                          type="date"
                          value={routineDate}
                          onChange={(event) => showRoutineDay(event.target.value)}
                          className="h-9 rounded-xl border border-slate-200 bg-white px-3 text-sm font-normal normal-case tracking-normal text-slate-700 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-200"
                        />
                      </label>
                      {/* today() es el de UTC, el mismo con el que el servidor decide "Vigente hoy".
                          Con el dia local, en Colombia despues de las 7 de la tarde este boton
                          escondaria justo las rutinas que llevan la etiqueta verde. */}
                      <button
                        type="button"
                        onClick={() => showRoutineDay(today())}
                        aria-pressed={routineFilter === "dia" && routineDate === today()}
                        className={`h-9 rounded-xl border px-3 text-sm font-semibold transition ${
                          routineFilter === "dia" && routineDate === today()
                            ? "border-emerald-400 bg-emerald-50 text-emerald-800 dark:border-emerald-500 dark:bg-emerald-950/40 dark:text-emerald-100"
                            : "border-slate-200 text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                        }`}
                      >
                        Hoy
                      </button>
                    </div>
                  </div>
                ) : null}

                {memberRoutines.length === 0 ? (
                  <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
                    Este socio no tiene ninguna rutina asignada todavia.
                  </p>
                ) : visibleRoutines.length === 0 ? (
                  /* Cada cajon vacio dice algo distinto, y el de "En curso" ademas dice donde esta lo
                     que el entrenador venia a ver: un "no hay nada" a secas delante de un socio con
                     treinta rutinas guardadas se lee como que se perdieron. */
                  <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
                    {routineFilter === "dia"
                      ? `Ninguna de sus ${memberRoutines.length} ${
                          memberRoutines.length === 1 ? "rutina cubre" : "rutinas cubre"
                        } el ${formatDate(routineDate)}.`
                      : routineFilter === "proximas"
                        ? "No tiene ninguna rutina programada para mas adelante."
                        : routineFilter === "historial"
                          ? "Todavia no ha terminado ninguna rutina."
                          : `No tiene ninguna rutina en curso. Las ${routineBuckets.historial.length} que ya terminaron estan en Historial.`}
                  </p>
                ) : (
                  <div className="mt-4 space-y-4">
                    {visibleRoutineGroups.map((group) => (
                      <RoutineCard
                        key={group.key}
                        groupKey={group.key}
                        routines={group.routines}
                        isOpen={isRoutineGroupOpen(group)}
                        onToggle={() => toggleRoutineGroup(group)}
                        canDelete={canAssignRoutines}
                        onDelete={(routine) =>
                          setPendingDelete({ kind: "rutina", id: routine.id, name: routine.name })
                        }
                      />
                    ))}
                  </div>
                )}
              </div>

              {/* Las dietas van en su propia tarjeta y no mezcladas con las rutinas: son cosas
                  distintas con dias distintos, y se quitan por separado. */}
              <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <h2 className="text-lg font-bold">Dietas de {selectedMember.fullName}</h2>
                  <p className="text-sm text-slate-500">{memberMealPlans.length} en total</p>
                </div>

                {memberMealPlans.length === 0 ? (
                  <p className="py-8 text-center text-sm text-slate-500 dark:text-slate-400">
                    Este socio no tiene ninguna dieta asignada todavia.
                  </p>
                ) : (
                  <div className="mt-4 space-y-4">
                    {memberMealPlans.map((plan) => (
                      <MealPlanCard
                        key={plan.id}
                        plan={plan}
                        canDelete={canAssignRoutines}
                        onDelete={() =>
                          setPendingDelete({ kind: "dieta", id: plan.id, name: plan.name })
                        }
                      />
                    ))}
                  </div>
                )}
              </div>
            </>
          )}
        </div>
      </div>

      {pendingDelete ? (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-6 dark:border-slate-700 dark:bg-slate-900">
            <h3 className="text-lg font-bold">
              {pendingDelete.kind === "dieta" ? "Quitar dieta" : "Quitar rutina"}
            </h3>
            <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">
              "{pendingDelete.name}" dejara de verse en la app del socio. No se borra el registro de que
              se le asigno, asi que puedes volver a crearla cuando quieras.
            </p>
            <div className="mt-5 flex justify-end gap-3">
              <button
                type="button"
                onClick={() => setPendingDelete(null)}
                className="h-10 rounded-xl border border-slate-200 px-4 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={confirmDelete}
                className="h-10 rounded-xl bg-rose-500 px-4 text-sm font-bold text-white hover:bg-rose-600"
              >
                Quitar
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </section>
  );
}

/** Una dieta ya asignada: las tres comidas tal y como las escribio el entrenador. */
function MealPlanCard({ plan, canDelete, onDelete }) {
  const meals = [
    ["Desayuno", plan.breakfast],
    ["Almuerzo", plan.lunch],
    ["Cena", plan.dinner],
  ].filter(([, text]) => Boolean(text));

  return (
    <article className="rounded-2xl border border-slate-200 p-4 dark:border-slate-800">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          <div className="flex flex-wrap items-center gap-2">
            <h3 className="font-bold">{plan.name}</h3>
            <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-xs font-semibold text-amber-700 dark:bg-amber-950/50 dark:text-amber-300">
              Dieta
            </span>
            {plan.currentToday ? (
              <span className="rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-bold text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
                Vigente hoy
              </span>
            ) : (
              <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-semibold text-slate-500 dark:bg-slate-800 dark:text-slate-400">
                Fuera de fecha
              </span>
            )}
          </div>
          <p className="mt-1 text-xs text-slate-500 dark:text-slate-400">
            {formatDate(plan.startDate)}
            {plan.endDate !== plan.startDate ? ` → ${formatDate(plan.endDate)}` : ""}
            {plan.days && plan.days.length > 1 ? ` · ${plan.days.length} dias marcados` : ""}
            {plan.trainerName ? ` · ${plan.trainerName}` : ""}
            {plan.createdBy && plan.createdBy !== plan.trainerName ? ` · creada por ${plan.createdBy}` : ""}
          </p>
        </div>
        {canDelete ? (
          <button
            type="button"
            onClick={onDelete}
            className="shrink-0 rounded-lg border border-rose-200 px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/40 dark:text-rose-300 dark:hover:bg-rose-500/10"
          >
            Quitar
          </button>
        ) : null}
      </div>

      {plan.notes ? (
        <p className="mt-2 rounded-lg bg-slate-50 px-3 py-2 text-sm text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          {plan.notes}
        </p>
      ) : null}

      <div className="mt-3 grid gap-3 sm:grid-cols-3">
        {meals.map(([label, text]) => (
          <div key={label} className="rounded-xl border border-slate-100 p-3 dark:border-slate-800">
            <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
              {label}
            </p>
            {/* whitespace-pre-line: el entrenador escribe la comida en varias lineas y asi se lee
                igual que la escribio. */}
            <p className="mt-1.5 whitespace-pre-line text-sm text-slate-700 dark:text-slate-200">{text}</p>
          </div>
        ))}
      </div>
    </article>
  );
}

/**
 * Una rutina ya asignada, plegable, con sus ejercicios agrupados por dia.
 *
 * Se pliega porque la lista es historica y crece sola: siete rutinas de tres ejercicios son
 * veintiun renglones que hay que recorrer para llegar a la de abajo. La cabecera se queda con lo
 * que se mira de pasada — nombre, si esta vigente, las fechas y cuantos ejercicios lleva —, que es
 * bastante para reconocerla sin abrirla.
 *
 * Mismo patron que `ClientMachines`: el encabezado envuelve al boton y no al reves. Un <button>
 * solo admite contenido de frase, asi que un <h3> dentro es HTML invalido y, peor, saca a la ficha
 * del indice de encabezados por el que navega un lector de pantalla. De ahi que dentro del boton
 * todo sean <span>.
 */
/**
 * `routines` son todas las rutinas de un mismo periodo (ver `visibleRoutineGroups`): comparten fechas
 * y dias, asi que la cabecera se pinta una vez y los ejercicios de todas van seguidos debajo. Con una
 * sola rutina la tarjeta queda igual que siempre; con varias, "Quitar" baja a cada bloque de
 * ejercicios, porque lo que se borra en el servidor es una rutina, no la tarjeta entera.
 */
function RoutineCard({ groupKey, routines, isOpen, onToggle, canDelete, onDelete }) {
  const routine = routines[0];
  const isGroup = routines.length > 1;
  const names = unique(routines.map((item) => item.name));
  const trainers = unique(routines.map((item) => item.trainerName).filter(Boolean));
  const creators = unique(
    routines.map((item) => item.createdBy).filter((name) => name && !trainers.includes(name)),
  );
  const exerciseCount = routines.reduce((total, item) => total + item.exercises.length, 0);
  const currentToday = routines.some((item) => item.currentToday);

  const panelId = `rutina-${groupKey.replace(/[^a-zA-Z0-9-]/g, "-")}`;

  return (
    <article className="rounded-2xl border border-slate-200 dark:border-slate-800">
      <div className="flex flex-wrap items-start justify-between gap-3 p-4">
        <h3 className="min-w-0 flex-1">
          <button
            type="button"
            onClick={onToggle}
            aria-expanded={isOpen}
            aria-controls={panelId}
            className="-m-1 flex w-full items-start gap-3 rounded-xl p-1 text-left transition hover:bg-slate-50 dark:hover:bg-slate-800/60"
          >
            <span className="min-w-0 flex-1">
              <span className="flex flex-wrap items-center gap-2">
                <span className="font-bold">{names.join(" · ")}</span>
                <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                  {scopeLabels[routine.scope] || routine.scope}
                </span>
                {currentToday ? (
                  <span className="rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-bold text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300">
                    Vigente hoy
                  </span>
                ) : (
                  <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-semibold text-slate-500 dark:bg-slate-800 dark:text-slate-400">
                    Fuera de fecha
                  </span>
                )}
              </span>
              <span className="mt-1 block text-xs font-normal text-slate-500 dark:text-slate-400">
                {formatDate(routine.startDate)}
                {routine.endDate !== routine.startDate ? ` → ${formatDate(routine.endDate)}` : ""}
                {/* Cuantos dias se entrena de verdad dentro de ese rango: "del 2 al 30" no es lo
                    mismo que 29 dias seguidos si solo hay cinco marcados. */}
                {routine.days && routine.days.length > 1
                  ? ` · ${routine.days.length} dias marcados`
                  : ""}
                {/* Cerrada, esto es lo unico que dice si la ficha lleva algo dentro. */}
                {` · ${exerciseCount} ${exerciseCount === 1 ? "ejercicio" : "ejercicios"}`}
                {trainers.length > 0 ? ` · ${trainers.join(", ")}` : ""}
                {creators.length > 0 ? ` · creada por ${creators.join(", ")}` : ""}
              </span>
            </span>
            <span
              aria-hidden="true"
              className={`shrink-0 text-slate-400 transition-transform ${isOpen ? "rotate-180" : ""}`}
            >
              ▾
            </span>
          </button>
        </h3>
        {canDelete && !isGroup ? (
          <button
            type="button"
            onClick={() => onDelete(routine)}
            className="shrink-0 rounded-lg border border-rose-200 px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/40 dark:text-rose-300 dark:hover:bg-rose-500/10"
          >
            Quitar
          </button>
        ) : null}
      </div>

      {isOpen ? (
        <div id={panelId} className="space-y-3 border-t border-slate-100 p-4 dark:border-slate-800">
          {routines.map((item) => (
            <div key={item.id} className="flex items-center gap-3">
              <div className="min-w-0 flex-1">
                <RoutineExercises routine={item} />
              </div>
              {canDelete && isGroup ? (
                <button
                  type="button"
                  onClick={() => onDelete(item)}
                  aria-label={`Quitar ${item.exercises.map((exercise) => exercise.exerciseName).join(", ") || item.name}`}
                  className="shrink-0 rounded-lg border border-rose-200 px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/40 dark:text-rose-300 dark:hover:bg-rose-500/10"
                >
                  Quitar
                </button>
              ) : null}
            </div>
          ))}
        </div>
      ) : null}
    </article>
  );
}

function unique(values) {
  return Array.from(new Set(values));
}

/** Las notas y los ejercicios de una rutina, agrupados por dia. */
function RoutineExercises({ routine }) {
  // Los ejercicios sin dia valen para todos los dias de la rutina, asi que van primero y aparte.
  const everyDay = routine.exercises.filter((item) => !item.date);
  const byDay = (routine.days || [])
    .map((day) => ({
      day,
      items: routine.exercises.filter((item) => item.date === day),
    }))
    .filter((group) => group.items.length > 0);

  return (
    <div className="space-y-3">
      {routine.notes ? (
        <p className="rounded-lg bg-slate-50 px-3 py-2 text-sm text-slate-600 dark:bg-slate-800/60 dark:text-slate-300">
          {routine.notes}
        </p>
      ) : null}
      {everyDay.length > 0 ? (
        <RoutineDay title={byDay.length > 0 ? "Todos los dias" : null} items={everyDay} />
      ) : null}
      {byDay.map((group) => (
        <RoutineDay key={group.day} title={formatDayLabel(group.day)} items={group.items} />
      ))}
    </div>
  );
}

function RoutineDay({ title, items }) {
  return (
    <div>
      {title ? (
        <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
          {title}
        </p>
      ) : null}
      <ul className="mt-1.5 space-y-1.5">
        {items.map((item) => (
          <li
            key={item.id}
            className="flex items-center gap-3 rounded-xl border border-slate-100 p-2 dark:border-slate-800"
          >
            <ExerciseMedia
              url={item.imageUrl}
              alt={item.exerciseName}
              emptyLabel="—"
              className="h-12 w-12 shrink-0 rounded-lg object-cover"
            />
            <div className="min-w-0 flex-1">
              <p className="truncate text-sm font-semibold">
                {item.exerciseName}
                {item.exerciseActive ? null : (
                  <span className="ml-2 text-xs font-normal text-slate-400">
                    (ya no esta en la biblioteca)
                  </span>
                )}
              </p>
              <p className="truncate text-xs text-slate-500 dark:text-slate-400">
                {item.sets} x {item.reps}
                {item.targetWeightKg ? ` · ${item.targetWeightKg} kg` : ""}
                {item.restSeconds ? ` · ${item.restSeconds}s de descanso` : ""}
                {item.machines.length > 0 ? ` · ${item.machines[0].name}` : ""}
                {item.machines[0]?.zone ? ` (${item.machines[0].zone})` : ""}
              </p>
              {item.notes ? (
                <p className="truncate text-xs text-slate-500 dark:text-slate-400">{item.notes}</p>
              ) : null}
            </div>
            {!item.machineAvailable ? (
              <span
                title={
                  item.alternativeExerciseName
                    ? `Alternativa: ${item.alternativeExerciseName}`
                    : "Sin alternativa definida"
                }
                className="shrink-0 rounded-full bg-rose-100 px-2 py-0.5 text-[11px] font-bold text-rose-700 dark:bg-rose-950/50 dark:text-rose-300"
              >
                Maquina no disponible
              </span>
            ) : null}
          </li>
        ))}
      </ul>
    </div>
  );
}
