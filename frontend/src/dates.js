// Las fechas que se pintan tal y como llegan del backend, sin pasar por la zona horaria del
// navegador.
//
// Estaban repetidas en cada pantalla que muestra un DateOnly. Un solo sitio porque el error que
// evitan es sutil y se reintroduce solo: `new Date("2026-08-19")` se interpreta como medianoche UTC,
// y en Colombia (UTC-5) eso es el 18 a las 19:00, asi que la fecha sale un dia antes.

/** "19/08/2026" a partir del "2026-08-19" que manda el backend. */
export function formatDate(value) {
  if (!value) {
    return "-";
  }

  // Se parte a mano justamente para no pasar por new Date(): ver la nota de arriba.
  const [year, month, day] = value.split("-");
  return `${day}/${month}/${year}`;
}

/** "lunes 10 ago", para titular el grupo de ejercicios de un dia concreto de la rutina. */
export function formatDayLabel(value) {
  if (!value) return "";
  const [year, month, day] = value.split("-").map(Number);
  // Aqui si se construye un Date, pero con los tres numeros por separado, que es el constructor que
  // usa la hora local y no reinterpreta nada.
  return new Intl.DateTimeFormat("es-CO", { weekday: "long", day: "numeric", month: "short" })
    .format(new Date(year, month - 1, day))
    .replace(",", "");
}

/**
 * La zona horaria del gimnasio. Tiene que ser la misma que `App:TimeZone` del servidor (`IGymClock`),
 * que es quien decide que rutina esta vigente, en que dia cae una serie y cuando vence una
 * membresia: si las dos no coinciden, la pantalla y el servidor tienen dos "hoy" distintos.
 */
export const GYM_TIME_ZONE = "America/Bogota";

const gymDateParts = new Intl.DateTimeFormat("en-US", {
  timeZone: GYM_TIME_ZONE,
  year: "numeric",
  month: "2-digit",
  day: "2-digit",
});

/**
 * Hoy en el calendario del gimnasio, como "2026-10-31".
 *
 * Antes era la fecha UTC (`toISOString`), igual que el servidor, y por eso en Colombia el dia
 * cambiaba a las 19:00: desde esa hora el socio veia la rutina de manana y una sesion de la tarde se
 * partia en dos dias. Se pide en la zona del gimnasio y no en la del navegador para que un telefono
 * con la hora mal configurada no vea un dia distinto del que usa el servidor.
 */
export function todayIso() {
  return gymDateOf(new Date());
}

/**
 * El dia del gimnasio en el que cae un instante del servidor ("2026-07-20T00:41:31Z" → "2026-07-19").
 * Es lo que hay que comparar con una fecha elegida en pantalla; `value.slice(0, 10)` da el dia UTC.
 */
export function gymDateOf(value) {
  const date = value instanceof Date ? value : new Date(value);
  if (Number.isNaN(date.getTime())) return "";
  const parts = Object.fromEntries(gymDateParts.formatToParts(date).map((p) => [p.type, p.value]));
  return `${parts.year}-${parts.month}-${parts.day}`;
}

/** "2026-10-31" + 1 = "2026-11-01". Aritmetica de calendario, sin pasar por ninguna zona horaria. */
export function addDaysIso(value, days) {
  const [year, month, day] = value.split("-").map(Number);
  return new Date(Date.UTC(year, month - 1, day + days)).toISOString().slice(0, 10);
}
