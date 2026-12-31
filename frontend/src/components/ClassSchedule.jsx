import { useEffect, useMemo, useState } from "react";
import ClassCatalogManager from "./ClassCatalogManager.jsx";
import MemberAvatar from "./MemberAvatar.jsx";
import { withoutExpiredMemberships } from "../membershipStatus.js";
import { addDaysIso, todayIso } from "../dates.js";

const initialClassForm = {
  name: "",
  coach: "",
  date: addDaysIso(todayIso(), 1),
  time: "18:00",
  duration: "60",
  capacity: "12",
  room: "Salon principal",
};

function formatDate(date, time) {
  return new Intl.DateTimeFormat("es-CO", {
    weekday: "short",
    day: "2-digit",
    month: "short",
    hour: "2-digit",
    minute: "2-digit",
  }).format(new Date(`${date}T${time}:00`));
}

export default function ClassSchedule({
  classes,
  classCatalog = [],
  members,
  reservations,
  canManageClasses,
  currentUser,
  onCreateClassWithReservation,
  onReserve,
  onCancelReservation,
  onDeleteClass,
  onSaveClassTemplate,
  onDeleteClassTemplate,
}) {
  const [selectedClassId, setSelectedClassId] = useState(classes[0]?.id || "");
  const [selectedMemberId, setSelectedMemberId] = useState(
    () => withoutExpiredMemberships(members)[0]?.memberId || "",
  );
  const [classForm, setClassForm] = useState({ ...initialClassForm, coach: currentUser.name });
  const [notice, setNotice] = useState(null);
  const [memberQuery, setMemberQuery] = useState("");
  const [scheduleMemberId, setScheduleMemberId] = useState("");
  const [scheduleNotice, setScheduleNotice] = useState(null);
  const [classToDelete, setClassToDelete] = useState(null);
  const isTrainer = currentUser.role === "trainer";

  useEffect(() => {
    if (!classToDelete) {
      return;
    }

    function handleKeyDown(event) {
      if (event.key === "Escape") {
        setClassToDelete(null);
      }
    }

    window.addEventListener("keydown", handleKeyDown);
    return () => window.removeEventListener("keydown", handleKeyDown);
  }, [classToDelete]);

  // Los socios con la mensualidad vencida no se listan en esta pantalla: no se les reserva un cupo.
  // El nombre de cada asistente sale de la propia reserva y no de
  // `members`: al entrenador el servidor solo le manda sus miembros, y buscarlo ahi dejaria a los de
  // otros entrenadores como un "Miembro" anonimo.
  const activeMembers = useMemo(() => withoutExpiredMemberships(members), [members]);

  const scheduleMembers = useMemo(() => {
    const query = memberQuery.trim().toLowerCase();

    return activeMembers.filter((member) => !query || member.fullName.toLowerCase().includes(query));
  }, [activeMembers, memberQuery]);

  const selectedClass = classes.find((item) => item.id === selectedClassId) || classes[0];
  const selectedReservations = reservations.filter(
    (reservation) => reservation.classId === selectedClass?.id && reservation.status === "confirmed",
  );

  // El socio elegido para reservar, ya validado contra la lista que se esta mostrando. Se deriva en
  // vez de guardarse porque el que estaba elegido puede vencer mientras la pantalla esta abierta: el
  // <select> caeria en su primera opcion y el estado seguiria apuntando al vencido, asi que se
  // reservaria para uno distinto del que se ve.
  const reservationMemberId = activeMembers.some((member) => member.memberId === selectedMemberId)
    ? selectedMemberId
    : activeMembers[0]?.memberId || "";

  const classCards = useMemo(
    () =>
      [...classes].sort((a, b) =>
        `${a.date}T${a.time}`.localeCompare(`${b.date}T${b.time}`),
      ),
    [classes],
  );

  async function reserve(event) {
    event.preventDefault();
    const result = await onReserve(selectedClass.id, reservationMemberId);
    setNotice(result);
  }

  function applyClassTemplate(name) {
    const template = classCatalog.find((item) => item.name === name);

    setClassForm((current) => ({
      ...current,
      name,
      ...(template
        ? {
            coach: template.coach,
            duration: String(template.duration),
            capacity: String(template.capacity),
            room: template.room,
          }
        : {}),
    }));
  }

  async function createClass(event) {
    event.preventDefault();

    if (!classForm.name.trim() || !classForm.coach.trim()) {
      return;
    }

    if (!scheduleMemberId) {
      setScheduleNotice({ ok: false, message: "Selecciona un miembro de la lista para confirmar la reserva." });
      return;
    }

    const newClass = {
      id: crypto.randomUUID(),
      ...classForm,
      name: classForm.name.trim(),
      coach: classForm.coach.trim(),
      duration: Number(classForm.duration),
      capacity: Number(classForm.capacity),
    };
    const result = await onCreateClassWithReservation(newClass, scheduleMemberId);
    setScheduleNotice(result);

    if (result?.ok) {
      // The API assigns the real id; fall back to the local one for demo accounts.
      setSelectedClassId(result.id || newClass.id);
      setClassForm({ ...initialClassForm, coach: currentUser.name });
      setScheduleMemberId("");
      setMemberQuery("");
    }
  }

  return (
    <section className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <article className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-sm text-slate-500">Clases programadas</p>
          <p className="mt-2 text-3xl font-bold">{classes.length}</p>
        </article>
        <article className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-sm text-slate-500">Reservas activas</p>
          <p className="mt-2 text-3xl font-bold text-emerald-600">
            {reservations.filter((item) => item.status === "confirmed").length}
          </p>
        </article>
        <article className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-sm text-slate-500">Cupos disponibles</p>
          <p className="mt-2 text-3xl font-bold text-sky-600">
            {classes.reduce(
              (total, item) =>
                total +
                Math.max(
                  0,
                  item.capacity -
                    reservations.filter(
                      (reservation) => reservation.classId === item.id && reservation.status === "confirmed",
                    ).length,
                ),
              0,
            )}
          </p>
        </article>
        <article className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <p className="text-sm text-slate-500">Entrenadores</p>
          <p className="mt-2 text-3xl font-bold text-violet-600">{new Set(classes.map((item) => item.coach)).size}</p>
        </article>
      </div>

      <div className="grid gap-6 xl:grid-cols-[minmax(0,1fr)_390px]">
        <div className="space-y-6">
          <div className="grid gap-4 md:grid-cols-2">
            {classCards.map((gymClass) => {
              const booked = reservations.filter(
                (item) => item.classId === gymClass.id && item.status === "confirmed",
              ).length;
              const isSelected = selectedClass?.id === gymClass.id;
              const percentage = Math.min((booked / gymClass.capacity) * 100, 100);

              return (
                <button
                  key={gymClass.id}
                  type="button"
                  onClick={() => {
                    setSelectedClassId(gymClass.id);
                    setNotice(null);
                  }}
                  className={`rounded-2xl border p-5 text-left transition ${
                    isSelected
                      ? "border-emerald-400 bg-emerald-50/70 shadow-md shadow-emerald-500/10 dark:bg-emerald-950/20"
                      : "border-slate-200/80 bg-white hover:border-emerald-200 dark:border-slate-800 dark:bg-slate-900"
                  }`}
                >
                  <div className="flex items-start justify-between gap-3">
                    <div>
                      <p className="text-lg font-bold">{gymClass.name}</p>
                      <p className="mt-1 text-sm text-slate-500">{formatDate(gymClass.date, gymClass.time)}</p>
                    </div>
                    <span className="rounded-full bg-slate-100 px-2.5 py-1 text-xs font-semibold text-slate-600 dark:bg-slate-800 dark:text-slate-300">
                      {gymClass.duration} min
                    </span>
                  </div>
                  <div className="mt-4 flex items-center justify-between text-sm">
                    <span className="text-slate-500">{gymClass.coach} · {gymClass.room}</span>
                    <span className="font-bold">{booked}/{gymClass.capacity}</span>
                  </div>
                  <div className="mt-3 h-2 overflow-hidden rounded-full bg-slate-100 dark:bg-slate-800">
                    <div
                      className={`h-full rounded-full ${percentage >= 90 ? "bg-amber-500" : "bg-emerald-500"}`}
                      style={{ width: `${percentage}%` }}
                    />
                  </div>
                </button>
              );
            })}
          </div>

          {canManageClasses ? (
            <form onSubmit={createClass} className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
              <div>
                <h2 className="text-lg font-bold">Programar clase</h2>
                <p className="text-sm text-slate-500">Crea una sesion, elige un miembro y confirma su reserva.</p>
              </div>
              <div className="mt-5 grid gap-5 lg:grid-cols-[250px_minmax(0,1fr)]">
                <div className="lg:border-r lg:border-slate-200 lg:pr-5 dark:lg:border-slate-800">
                  <input
                    type="text"
                    value={memberQuery}
                    onChange={(event) => setMemberQuery(event.target.value)}
                    placeholder="Buscar por nombre..."
                    className="h-9 w-full rounded-lg border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                  <p className="mt-3 border-b border-slate-200 pb-2 text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:border-slate-800">
                    Miembro
                  </p>
                  <div className="mt-1 max-h-72 space-y-1 overflow-y-auto">
                    {scheduleMembers.length === 0 ? (
                      <p className="px-2 py-4 text-sm text-slate-500">
                        {activeMembers.length === 0
                          ? members.length === 0
                            ? "No hay miembros registrados."
                            : "Ningun miembro tiene la mensualidad al dia."
                          : "No se encontraron miembros con ese nombre."}
                      </p>
                    ) : (
                      scheduleMembers.map((member) => {
                        const isSelected = scheduleMemberId === member.memberId;

                        return (
                          <button
                            key={member.memberId}
                            type="button"
                            onClick={() => {
                              setScheduleMemberId(member.memberId);
                              setScheduleNotice(null);
                            }}
                            className={`flex w-full items-center gap-3 rounded-xl px-2 py-2 text-left transition ${
                              isSelected
                                ? "bg-slate-100 ring-1 ring-inset ring-slate-300 dark:bg-slate-800 dark:ring-slate-600"
                                : "hover:bg-slate-50 dark:hover:bg-slate-800/60"
                            }`}
                          >
                            <MemberAvatar member={member} className="h-9 w-9 rounded-full text-xs" />
                            <span className="min-w-0">
                              <span className="block truncate text-sm font-semibold text-slate-950 dark:text-white">{member.fullName}</span>
                              <span className="block truncate text-xs text-slate-500 dark:text-slate-400">{member.email}</span>
                            </span>
                          </button>
                        );
                      })
                    )}
                  </div>
                </div>

                <div>
                  <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
                    <label>
                      <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">Clase</span>
                      <select
                        value={classForm.name}
                        onChange={(event) => applyClassTemplate(event.target.value)}
                        className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                        required
                      >
                        <option value="" disabled>
                          {classCatalog.length === 0 ? "Sin clases registradas" : "Selecciona una clase"}
                        </option>
                        {classCatalog.map((template) => (
                          <option key={template.id} value={template.name}>
                            {template.name}
                          </option>
                        ))}
                      </select>
                    </label>
                    {[
                      ["coach", "Entrenador", "Nombre del entrenador", "text"],
                      ["date", "Fecha", "", "date"],
                      ["time", "Hora", "", "time"],
                      ["duration", "Duracion (min)", "60", "number"],
                      ["capacity", "Capacidad", "12", "number"],
                      ["room", "Espacio", "Salon principal", "text"],
                    ].map(([field, label, placeholder, type]) => (
                      <label key={field} className={field === "room" ? "sm:col-span-2" : ""}>
                        <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">{label}</span>
                        <input
                          type={type}
                          min={type === "number" ? "1" : undefined}
                          value={classForm[field]}
                          onChange={(event) => setClassForm((current) => ({ ...current, [field]: event.target.value }))}
                          className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                          placeholder={placeholder}
                          required
                        />
                      </label>
                    ))}
                  </div>

                  {classCatalog.length === 0 ? (
                    <p className="mt-3 text-xs text-slate-500 dark:text-slate-400">
                      Registra clases en "Registrar clase", mas abajo, para que aparezcan aqui automaticamente.
                    </p>
                  ) : null}

                  {scheduleNotice ? (
                    <p
                      className={`mt-4 rounded-xl px-4 py-3 text-sm font-medium ${
                        scheduleNotice.ok
                          ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-200"
                          : "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-200"
                      }`}
                      aria-live="polite"
                    >
                      {scheduleNotice.message}
                    </p>
                  ) : null}

                  <div className="mt-5 flex justify-end">
                    <button
                      type="submit"
                      className="h-11 rounded-xl bg-emerald-500 px-8 text-sm font-bold text-white shadow-md shadow-emerald-500/20 hover:bg-emerald-600"
                    >
                      Confirmar reserva
                    </button>
                  </div>
                </div>
              </div>
            </form>
          ) : null}
        </div>

        <aside className="space-y-6">
          <form onSubmit={reserve} className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
            <p className="text-xs font-bold uppercase tracking-[0.14em] text-emerald-600">Reservar cupo</p>
            <h2 className="mt-2 text-xl font-bold">{selectedClass?.name}</h2>
            <p className="mt-1 text-sm text-slate-500">
              {selectedClass ? formatDate(selectedClass.date, selectedClass.time) : "Selecciona una clase"}
            </p>

            <label className="mt-5 block">
              <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">Miembro</span>
              <select
                value={reservationMemberId}
                onChange={(event) => {
                  setSelectedMemberId(event.target.value);
                  setNotice(null);
                }}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                {activeMembers.map((member) => (
                  <option key={member.memberId} value={member.memberId}>
                    {member.fullName} · {member.planName}
                  </option>
                ))}
              </select>
            </label>

            {notice ? (
              <p className={`mt-4 rounded-xl px-4 py-3 text-sm font-medium ${
                notice.ok
                  ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-200"
                  : "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-200"
              }`}>
                {notice.message}
              </p>
            ) : null}

            <button type="submit" disabled={!selectedClass || !reservationMemberId} className="mt-5 h-11 w-full rounded-xl bg-emerald-500 text-sm font-bold text-white shadow-md shadow-emerald-500/20 hover:bg-emerald-600 disabled:opacity-40">
              Confirmar reserva
            </button>
          </form>

          <div className="overflow-hidden rounded-2xl border border-slate-200/80 bg-white shadow-lg shadow-emerald-500/10 dark:border-slate-800 dark:bg-slate-900 dark:shadow-emerald-900/30">
            <div className="flex items-start justify-between gap-3 border-b border-l-4 border-slate-200 border-l-emerald-500 px-5 py-4 dark:border-slate-800 dark:border-l-emerald-400">
              <div>
                <h2 className="font-bold">Lista de asistentes</h2>
                <p className="text-xs text-slate-500">
                  {selectedClass ? `${selectedClass.name} · ` : ""}
                  {selectedReservations.length} reservas confirmadas
                </p>
              </div>
              {canManageClasses && selectedClass && onDeleteClass ? (
                <button
                  type="button"
                  onClick={() => setClassToDelete(selectedClass)}
                  className="inline-flex shrink-0 items-center gap-1.5 rounded-lg border border-rose-200 px-2.5 py-1.5 text-xs font-semibold text-rose-600 transition hover:bg-rose-50 dark:border-rose-900 dark:text-rose-400 dark:hover:bg-rose-950/40"
                >
                  <TrashIcon className="h-3.5 w-3.5" />
                  Eliminar clase
                </button>
              ) : null}
            </div>
            <div className="divide-y divide-slate-100 dark:divide-slate-800">
              {selectedReservations.length === 0 ? (
                <p className="px-5 py-8 text-center text-sm text-slate-500">Aun no hay reservas.</p>
              ) : (
                selectedReservations.map((reservation) => {
                  const member = members.find((item) => item.memberId === reservation.memberId);
                  // El entrenador solo recibe sus miembros, asi que "lo encuentro en members" es lo
                  // mismo que "es mio": solo a esos les puede cancelar (el servidor lo exige igual).
                  const canCancel = !isTrainer || Boolean(member);
                  return (
                    <div key={reservation.id} className="flex items-center justify-between gap-3 px-5 py-3">
                      <div>
                        <p className="text-sm font-semibold">{reservation.memberName || member?.fullName || "Miembro"}</p>
                        {member?.planName ? <p className="text-xs text-slate-500">{member.planName}</p> : null}
                      </div>
                      {canCancel ? (
                        <button
                          type="button"
                          onClick={() => onCancelReservation(reservation.id)}
                          className="text-xs font-semibold text-rose-600 hover:text-rose-700"
                        >
                          Cancelar
                        </button>
                      ) : null}
                    </div>
                  );
                })
              )}
            </div>
          </div>
        </aside>
      </div>

      {canManageClasses ? (
        <ClassCatalogManager
          classCatalog={classCatalog}
          onSaveClassTemplate={onSaveClassTemplate}
          onDeleteClassTemplate={onDeleteClassTemplate}
        />
      ) : null}

      {classToDelete ? (
        <DeleteClassDialog
          gymClass={classToDelete}
          bookedCount={
            reservations.filter((item) => item.classId === classToDelete.id && item.status === "confirmed").length
          }
          onCancel={() => setClassToDelete(null)}
          onConfirm={async () => {
            const deleted = await onDeleteClass(classToDelete.id);
            if (deleted !== false) {
              setClassToDelete(null);
              setSelectedClassId("");
            }
          }}
        />
      ) : null}
    </section>
  );
}

function DeleteClassDialog({ gymClass, bookedCount, onCancel, onConfirm }) {
  const [deleting, setDeleting] = useState(false);

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-gray-950/50 p-4" onClick={onCancel}>
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="delete-scheduled-class-title"
        onClick={(event) => event.stopPropagation()}
        className="w-full max-w-sm rounded-lg border border-gray-200 bg-white p-5 shadow-xl dark:border-gray-700 dark:bg-gray-800"
      >
        <div className="flex items-center gap-3">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-rose-100 text-rose-600 dark:bg-rose-950/40 dark:text-rose-400">
            <TrashIcon className="h-5 w-5" />
          </div>
          <h2 id="delete-scheduled-class-title" className="text-base font-semibold text-gray-950 dark:text-white">
            Eliminar clase
          </h2>
        </div>

        <p className="mt-3 text-sm text-gray-600 dark:text-gray-300">
          Seguro que deseas eliminar{" "}
          <span className="font-semibold text-gray-950 dark:text-white">{gymClass.name}</span> del{" "}
          {formatDate(gymClass.date, gymClass.time)}?
        </p>
        {bookedCount > 0 ? (
          <p className="mt-2 rounded-lg bg-amber-50 px-3 py-2 text-sm font-medium text-amber-800 dark:bg-amber-950/40 dark:text-amber-300">
            {bookedCount === 1 ? "Tiene 1 reserva, que se cancelara." : `Tiene ${bookedCount} reservas, que se cancelaran.`}
          </p>
        ) : null}
        <p className="mt-2 text-sm text-gray-600 dark:text-gray-300">Esta accion no se puede deshacer.</p>

        <div className="mt-5 flex justify-end gap-2">
          <button
            type="button"
            onClick={onCancel}
            className="h-10 rounded-xl border border-gray-300 px-4 text-sm font-semibold text-gray-600 transition hover:bg-gray-50 dark:border-gray-600 dark:text-gray-300 dark:hover:bg-gray-700"
          >
            Cancelar
          </button>
          <button
            type="button"
            disabled={deleting}
            onClick={async () => {
              setDeleting(true);
              await onConfirm();
              setDeleting(false);
            }}
            className="h-10 rounded-xl bg-rose-600 px-4 text-sm font-semibold text-white shadow-md shadow-rose-600/20 transition hover:bg-rose-700 disabled:opacity-60"
          >
            {deleting ? "Eliminando..." : "Eliminar"}
          </button>
        </div>
      </div>
    </div>
  );
}

function TrashIcon({ className }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
      <path d="M3 6h18M8 6V4h8v2M19 6l-1 14H6L5 6M10 11v6M14 11v6" strokeLinecap="round" strokeLinejoin="round" />
    </svg>
  );
}
