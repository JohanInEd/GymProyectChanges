import { useEffect, useState } from "react";
import { todayIso as gymTodayIso } from "../dates.js";

// Las mismas ayudas de fecha que MembershipCalendar. Las cadenas ISO se parten a mano en lugar de
// pasarlas por new Date("2026-04-08"), que las lee como UTC y en Colombia pinta el dia anterior.
function parseDate(value) {
  const [year, month, day] = String(value).split("-").map(Number);
  return new Date(year, month - 1, day);
}

function toDateKey(date) {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, "0");
  const day = String(date.getDate()).padStart(2, "0");
  return `${year}-${month}-${day}`;
}

// 42 celdas empezando en lunes, igual que el calendario de la mensualidad, para que la cabecera
// L M M J V S D caiga sobre el dia que le toca.
function getCalendarDays(monthDate) {
  const firstDay = new Date(monthDate.getFullYear(), monthDate.getMonth(), 1);
  const calendarStart = new Date(firstDay);
  calendarStart.setDate(firstDay.getDate() - ((firstDay.getDay() + 6) % 7));

  return Array.from({ length: 42 }, (_, index) => {
    const date = new Date(calendarStart);
    date.setDate(calendarStart.getDate() + index);
    return date;
  });
}

function addMonths(date, amount) {
  return new Date(date.getFullYear(), date.getMonth() + amount, 1);
}

function getMonthStart(value) {
  const date = parseDate(value);
  return new Date(date.getFullYear(), date.getMonth(), 1);
}

const navButtonClass =
  "h-9 rounded-md border border-slate-300 px-3 text-sm font-semibold text-slate-700 transition hover:bg-slate-100 dark:border-slate-600 dark:text-slate-200 dark:hover:bg-slate-800";

/**
 * El calendario de una rutina: el mismo que se ve en la ficha del socio (Miembros), sin la barra de
 * suscripcion, que ahi mide cuanto plan lleva gastado y aqui no significaria nada.
 *
 * Sustituye al campo `<input type="date">` de Inicio, y no elige una fecha sino **varias**: cada dia
 * es un interruptor, asi que el entrenador marca el 2, el 5, el 10, el 20 y el 30 y esos —  y solo
 * esos —  son los dias en los que el socio entrena. El servidor los guarda tal cual (`Routine.Days`);
 * la fecha de inicio y la de fin pasan a ser el primero y el ultimo, deducidos alli.
 *
 * `todayIso` lo manda el formulario con **su** idea de hoy, que es la del gimnasio y no la del
 * navegador: si el anillo de "Hoy" se pintara con otra, el entrenador veria dos "hoy" que no
 * coinciden. Ver el comentario de `today()` en RoutineBuilder.jsx.
 */
export default function RoutineDaysCalendar({
  days = [],
  todayIso = gymTodayIso(),
  onToggleDay,
}) {
  const [visibleMonth, setVisibleMonth] = useState(() => getMonthStart(days[0] || todayIso));

  // El calendario se va al mes del primer dia marcado cuando la seleccion cambia por fuera: al pulsar
  // "Hoy / Una semana / Un mes" o al elegir otro socio. Guardar o limpiar el formulario ya no toca los
  // dias, asi que tampoco mueve el mes.
  // Marcar y desmarcar dias del mes que se esta mirando no lo mueve, porque el primero no cambia.
  const firstDay = days[0];
  useEffect(() => {
    if (firstDay) {
      setVisibleMonth(getMonthStart(firstDay));
    }
  }, [firstDay]);

  const selected = new Set(days);
  const calendarDays = getCalendarDays(visibleMonth);
  const monthLabel = new Intl.DateTimeFormat("es-CO", {
    month: "long",
    year: "numeric",
  }).format(visibleMonth);

  return (
    <div className="rounded-2xl border border-slate-200/80 p-4 dark:border-slate-800">
      {/* Los campos Inicio / Fin que iban aqui arriba se quitaron: el periodo ya se lee en la
          cabecera del formulario, y repetirlo solo restaba sitio al calendario, que es lo que se
          mira. Tampoco hay leyenda: con un solo color —  marcado o no marcado —  no hay nada que
          descifrar. */}
      <div className="flex items-center justify-between gap-2">
        <button
          type="button"
          onClick={() => setVisibleMonth((current) => addMonths(current, -1))}
          className={navButtonClass}
        >
          Anterior
        </button>
        <span className="text-sm font-semibold capitalize text-slate-800 dark:text-slate-100">
          {monthLabel}
        </span>
        <button
          type="button"
          onClick={() => setVisibleMonth((current) => addMonths(current, 1))}
          className={navButtonClass}
        >
          Siguiente
        </button>
      </div>

      <div className="mt-4 grid grid-cols-7 gap-1 text-center text-xs font-semibold text-slate-500 dark:text-slate-400">
        {["L", "M", "M", "J", "V", "S", "D"].map((day, index) => (
          <div key={`${day}-${index}`} className="py-1">
            {day}
          </div>
        ))}
      </div>

      <div className="mt-1 grid grid-cols-7 gap-1">
        {calendarDays.map((date) => {
          const key = toDateKey(date);
          const isInMonth = date.getMonth() === visibleMonth.getMonth();
          const isSelected = selected.has(key);
          const isToday = key === todayIso;

          // Un solo tono por dia, en cascada, en vez de encadenar clases y confiar en que gane la
          // ultima escrita: el orden dentro del atributo no decide nada, decide el orden en que
          // Tailwind emite el CSS. Encadenadas, un dia que era marcado y fin a la vez salia rojo con
          // el texto blanco encima. Se vio en el navegador, no leyendo el codigo.
          const dayTone = isSelected
            ? "bg-emerald-500 text-white shadow-sm shadow-emerald-500/30"
            : "text-slate-500 hover:bg-emerald-50 dark:text-slate-400 dark:hover:bg-emerald-950/40";

          return (
            <button
              key={key}
              type="button"
              // type="button" no es decorativo: esto vive dentro del <form> de asignar rutina, y sin
              // el cada clic en un dia enviaria el formulario.
              onClick={() => onToggleDay(key)}
              aria-pressed={isSelected}
              title={isToday ? "Hoy" : undefined}
              className={`flex h-9 items-center justify-center rounded-md text-xs font-semibold transition ${dayTone} ${
                !isInMonth ? "opacity-50" : ""
              } ${isToday ? "ring-2 ring-slate-950 dark:ring-white" : ""}`}
            >
              {date.getDate()}
            </button>
          );
        })}
      </div>
    </div>
  );
}
