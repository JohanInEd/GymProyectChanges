import { useMemo, useState } from "react";
import MemberAvatar from "./MemberAvatar.jsx";
import { withoutExpiredMemberships } from "../membershipStatus.js";

/**
 * Reparte varios socios entre los entrenadores de una vez. Vivia en Clases, que no tiene nada que
 * ver con esto; desde el 31 de octubre de 2026 es la tercera seccion de Registro, despues de dar de
 * alta al socio y de consultarlo. Para un solo socio basta el selector de su perfil.
 *
 * Solo lo monta quien puede repartir (politica GymAdmin del backend: propietario y administrador).
 *
 * @param trainers Los entrenadores reales del gimnasio: usuarios con rol Entrenador creados en
 *   Usuarios. Si el gimnasio no ha registrado ninguno, el bloque lo dice y no ofrece asignar.
 */
export default function TrainerAssignment({ members, trainers = [], onAssignMembersToTrainer, onUnassignMemberTrainer }) {
  const [assignmentQuery, setAssignmentQuery] = useState("");
  const [selectedForAssignment, setSelectedForAssignment] = useState([]);
  const [activeTrainerId, setActiveTrainerId] = useState("");
  const [trainerFilter, setTrainerFilter] = useState("all");
  const [assignmentNotice, setAssignmentNotice] = useState(null);
  const [assigning, setAssigning] = useState(false);

  // Los socios con la mensualidad vencida no se listan: no se les reparte entrenador.
  const activeMembers = useMemo(() => withoutExpiredMemberships(members), [members]);

  const assignmentMembers = useMemo(() => {
    const query = assignmentQuery.trim().toLowerCase();

    return activeMembers.filter((member) => !query || member.fullName.toLowerCase().includes(query));
  }, [activeMembers, assignmentQuery]);

  // La seleccion se guarda por id, no por fila visible: al cambiar el filtro se conserva
  // lo ya marcado, que es lo que permite filtrar y seguir sumando miembros.
  const selectedIds = useMemo(() => new Set(selectedForAssignment), [selectedForAssignment]);
  const visibleIds = assignmentMembers.map((member) => member.memberId);
  const allVisibleSelected = visibleIds.length > 0 && visibleIds.every((id) => selectedIds.has(id));
  const someVisibleSelected = visibleIds.some((id) => selectedIds.has(id));
  const activeTrainer = trainers.find((item) => item.id === activeTrainerId);

  // El entrenador de cada socio sale de su propia ficha (member.trainerId), que es lo que el backend
  // guarda: no hay un mapa aparte que pueda quedar desincronizado con la lista de miembros.
  const trainersById = useMemo(
    () => new Map(trainers.map((trainer) => [trainer.id, trainer])),
    [trainers],
  );

  // Cuentas y lista salen de los mismos socios que la tabla. Con `members` entero, un entrenador con
  // dos clientes vencidos mostraria "Entrenador 2 (5)" sobre una lista de 3.
  const assignmentCounts = useMemo(() => {
    const counts = {};

    activeMembers.forEach((member) => {
      if (member.trainerId) {
        counts[member.trainerId] = (counts[member.trainerId] || 0) + 1;
      }
    });

    return counts;
  }, [activeMembers]);

  const assignedMembers = useMemo(
    () =>
      activeMembers.filter((member) =>
        trainerFilter === "all" ? Boolean(member.trainerId) : member.trainerId === trainerFilter,
      ),
    [activeMembers, trainerFilter],
  );

  function toggleMemberSelection(memberId) {
    setAssignmentNotice(null);
    setSelectedForAssignment((current) =>
      current.includes(memberId) ? current.filter((id) => id !== memberId) : [...current, memberId],
    );
  }

  function toggleVisibleSelection() {
    setAssignmentNotice(null);
    setSelectedForAssignment((current) =>
      allVisibleSelected
        ? current.filter((id) => !visibleIds.includes(id))
        : Array.from(new Set([...current, ...visibleIds])),
    );
  }

  async function assignSelectedMembers() {
    if (!activeTrainer || selectedForAssignment.length === 0) {
      return;
    }

    const total = selectedForAssignment.length;

    setAssigning(true);
    const result = await onAssignMembersToTrainer?.(activeTrainer.id, selectedForAssignment);
    setAssigning(false);

    // El mensaje del servidor se muestra tal cual cuando falla: aqui los errores son informativos
    // (un entrenador desactivado, un socio que ya no existe) y reescribirlos los volveria vagos.
    if (result && result.ok === false) {
      setAssignmentNotice({ ok: false, message: result.message });
      return;
    }

    setAssignmentNotice({
      ok: true,
      message: `${total} ${total === 1 ? "miembro asignado" : "miembros asignados"} a ${activeTrainer.name}.`,
    });
    setSelectedForAssignment([]);
    // Deja el filtro en el entrenador recien asignado para que el conteo se vea de una vez.
    setTrainerFilter(activeTrainer.id);
  }

  return (
    <div className="rounded-2xl border border-slate-200/80 bg-white p-5 shadow-lg shadow-emerald-500/10 dark:border-slate-800 dark:bg-slate-900 dark:shadow-emerald-900/30">
      <div>
        <h2 className="text-lg font-bold">Asignacion de entrenadores</h2>
        <p className="text-sm text-slate-500">
          Filtra y marca los miembros que quieras, elige un entrenador y confirma la asignacion.
        </p>
      </div>

      <div className="mt-5 grid gap-5 xl:grid-cols-[minmax(0,1fr)_minmax(320px,420px)]">
        <div className="overflow-hidden rounded-2xl border border-slate-200/80 dark:border-slate-800">
          {/* Alto para unos 10 socios (cada fila mide ~61 px): con 320 px solo se veian 4 y repartir
              una lista larga obligaba a desplazarse a cada rato. */}
          <div className="max-h-[42rem] overflow-auto">
            <table className="min-w-full divide-y divide-gray-200 text-sm dark:divide-gray-700">
              <thead className="sticky top-0 z-10 bg-white text-left text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:bg-slate-900 dark:text-slate-400">
                <tr>
                  <th className="w-12 border-l-4 border-l-emerald-500 px-4 py-3 dark:border-l-emerald-400">
                    <input
                      type="checkbox"
                      checked={allVisibleSelected}
                      ref={(node) => {
                        if (node) {
                          node.indeterminate = someVisibleSelected && !allVisibleSelected;
                        }
                      }}
                      onChange={toggleVisibleSelection}
                      disabled={visibleIds.length === 0}
                      aria-label="Seleccionar todos los miembros visibles"
                      className="h-4 w-4 rounded border-gray-300 text-emerald-600 focus:ring-emerald-500 dark:border-gray-600"
                    />
                  </th>
                  <th className="px-4 py-3">
                    <div className="flex min-w-44 flex-col gap-2">
                      <span>Miembro</span>
                      <input
                        type="text"
                        value={assignmentQuery}
                        onChange={(event) => setAssignmentQuery(event.target.value)}
                        placeholder="Buscar por nombre..."
                        className="h-8 rounded-md border border-gray-300 !bg-gray-50 px-2 text-xs font-medium normal-case text-gray-700 outline-none focus:border-gray-900 dark:border-gray-600 dark:!bg-slate-900 dark:text-gray-100 dark:focus:border-gray-200"
                      />
                    </div>
                  </th>
                  <th className="px-4 py-3 text-right">Entrenador</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-gray-100 dark:divide-gray-700">
                {assignmentMembers.length === 0 ? (
                  <tr>
                    <td colSpan={3} className="px-4 py-6 text-center text-gray-500 dark:text-gray-400">
                      {activeMembers.length === 0
                        ? members.length === 0
                          ? "No hay miembros registrados."
                          : "Ningun miembro tiene la mensualidad al dia. Registra el pago en Finanzas para volver a verlos aqui."
                        : "No se encontraron miembros con ese nombre."}
                    </td>
                  </tr>
                ) : null}
                {assignmentMembers.map((member) => {
                  const isChecked = selectedIds.has(member.memberId);
                  // El nombre lo trae la propia ficha del socio; el mapa de entrenadores solo se
                  // consulta como respaldo (cuentas demo, donde no hay backend que lo resuelva).
                  const trainerName =
                    member.trainerName || trainersById.get(member.trainerId)?.name || "";

                  return (
                    <tr
                      key={member.memberId}
                      onClick={() => toggleMemberSelection(member.memberId)}
                      className={`cursor-pointer transition-colors ${
                        isChecked
                          ? "bg-emerald-50/70 dark:bg-emerald-950/20"
                          : "hover:bg-slate-50 dark:hover:bg-slate-800/60"
                      }`}
                    >
                      <td
                        className={`border-l-4 px-4 py-3 ${
                          isChecked ? "border-l-emerald-500 dark:border-l-emerald-400" : "border-l-transparent"
                        }`}
                      >
                        <input
                          type="checkbox"
                          checked={isChecked}
                          onChange={() => toggleMemberSelection(member.memberId)}
                          onClick={(event) => event.stopPropagation()}
                          aria-label={`Seleccionar a ${member.fullName}`}
                          className="h-4 w-4 rounded border-gray-300 text-emerald-600 focus:ring-emerald-500 dark:border-gray-600"
                        />
                      </td>
                      <td className="px-4 py-3">
                        <div className="flex items-center gap-3">
                          <MemberAvatar member={member} />
                          <div className="min-w-0">
                            <div className="truncate font-semibold text-gray-950 dark:text-white">
                              {member.fullName}
                            </div>
                            <div className="truncate text-xs text-gray-500 dark:text-gray-400">{member.email}</div>
                          </div>
                        </div>
                      </td>
                      <td className="px-4 py-3 text-right">
                        {trainerName ? (
                          <span className="inline-flex rounded-full bg-violet-100 px-2.5 py-1 text-xs font-semibold text-violet-700 dark:bg-violet-950/40 dark:text-violet-300">
                            {trainerName}
                          </span>
                        ) : (
                          <span className="text-xs text-slate-400 dark:text-slate-500">Sin asignar</span>
                        )}
                      </td>
                    </tr>
                  );
                })}
              </tbody>
            </table>
          </div>
          <div className="flex flex-wrap items-center justify-between gap-2 border-t border-l-4 border-slate-200/80 border-l-emerald-500 px-4 py-3 text-xs text-gray-500 dark:border-slate-800 dark:border-l-emerald-400 dark:text-gray-400">
            <span>
              Mostrando {assignmentMembers.length} de {activeMembers.length} miembros
              {" · "}
              <span className="font-semibold text-emerald-600 dark:text-emerald-400">
                {selectedForAssignment.length} seleccionados
              </span>
            </span>
            {selectedForAssignment.length > 0 ? (
              <button
                type="button"
                onClick={() => setSelectedForAssignment([])}
                className="font-semibold text-rose-600 hover:text-rose-700"
              >
                Limpiar seleccion
              </button>
            ) : null}
          </div>
        </div>

        <div className="space-y-4">
          <div className="rounded-2xl border border-slate-200/80 p-4 dark:border-slate-800">
            <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
              Entrenadores
            </p>

            {trainers.length === 0 ? (
              // Los entrenadores son usuarios reales del gimnasio, no plazas fijas: si no hay
              // ninguno registrado no hay nada que ofrecer, y decir donde se crean es mas util que
              // una lista de botones que no corresponden a nadie.
              <p className="mt-3 rounded-xl border border-dashed border-slate-300 px-4 py-5 text-sm text-slate-500 dark:border-slate-700 dark:text-slate-400">
                Este gimnasio todavia no tiene entrenadores registrados. Creelos en{" "}
                <span className="font-semibold">Configuracion → Usuarios</span> con el rol
                Entrenador y apareceran aqui.
              </p>
            ) : (
              <>
                <div className="mt-3 grid gap-3 sm:grid-cols-[minmax(0,1fr)_auto]">
                  <div className="grid gap-2 sm:grid-cols-2">
                    {trainers.map((trainer) => {
                      const isActive = activeTrainerId === trainer.id;

                      return (
                        <button
                          key={trainer.id}
                          type="button"
                          onClick={() => {
                            setActiveTrainerId(trainer.id);
                            setAssignmentNotice(null);
                          }}
                          title={trainer.name}
                          className={`flex min-h-11 items-center justify-between gap-2 rounded-xl border px-3 py-2 text-left text-sm font-semibold transition ${
                            isActive
                              ? "border-violet-400 bg-violet-50 text-violet-700 shadow-sm dark:border-violet-500 dark:bg-violet-950/40 dark:text-violet-200"
                              : "border-slate-200 bg-white text-slate-600 hover:border-violet-200 dark:border-slate-700 dark:bg-slate-950 dark:text-slate-300"
                          }`}
                        >
                          <span className="min-w-0 truncate">{trainer.name}</span>
                          {assignmentCounts[trainer.id] ? (
                            <span className="inline-flex h-5 min-w-5 shrink-0 items-center justify-center rounded-full bg-violet-600 px-1.5 text-[11px] font-bold text-white dark:bg-violet-500">
                              {assignmentCounts[trainer.id]}
                            </span>
                          ) : null}
                        </button>
                      );
                    })}
                  </div>
                  <button
                    type="button"
                    onClick={assignSelectedMembers}
                    disabled={!activeTrainer || selectedForAssignment.length === 0 || assigning}
                    className="rounded-xl bg-emerald-500 px-6 py-3 text-sm font-bold text-white shadow-md shadow-emerald-500/20 transition hover:bg-emerald-600 disabled:opacity-40"
                  >
                    {assigning ? "Asignando..." : "Asignar"}
                  </button>
                </div>

                <p className="mt-3 text-xs text-slate-500 dark:text-slate-400">
                  {!activeTrainer
                    ? "Elige un entrenador para habilitar la asignacion."
                    : selectedForAssignment.length === 0
                      ? `Selecciona miembros en la tabla para asignarlos a ${activeTrainer.name}.`
                      : `Se ${
                          selectedForAssignment.length === 1
                            ? "asignara 1 miembro"
                            : `asignaran ${selectedForAssignment.length} miembros`
                        } a ${activeTrainer.name}.`}
                </p>
              </>
            )}

            {assignmentNotice ? (
              <p
                className={`mt-3 rounded-xl px-4 py-3 text-sm font-medium ${
                  assignmentNotice.ok === false
                    ? "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-200"
                    : "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-200"
                }`}
                aria-live="polite"
              >
                {assignmentNotice.message}
              </p>
            ) : null}
          </div>

          <div className="rounded-2xl border border-slate-200/80 p-4 dark:border-slate-800">
            <label className="block">
              <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">
                Filtrar por entrenador
              </span>
              <select
                value={trainerFilter}
                onChange={(event) => setTrainerFilter(event.target.value)}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                <option value="all">Todos los entrenadores</option>
                {trainers.map((trainer) => (
                  <option key={trainer.id} value={trainer.id}>
                    {trainer.name} ({assignmentCounts[trainer.id] || 0})
                  </option>
                ))}
              </select>
            </label>

            <p className="mt-3 text-sm text-slate-500 dark:text-slate-400">
              <span className="text-lg font-bold text-violet-600 dark:text-violet-400">{assignedMembers.length}</span>{" "}
              {assignedMembers.length === 1 ? "miembro asignado" : "miembros asignados"}
              {trainerFilter === "all" ? " en total" : ""}.
            </p>

            <div className="mt-2 max-h-44 space-y-1 overflow-y-auto">
              {assignedMembers.length === 0 ? (
                <p className="py-3 text-sm text-slate-500 dark:text-slate-400">Aun no hay miembros asignados.</p>
              ) : (
                assignedMembers.map((member) => (
                  <div
                    key={member.memberId}
                    className="flex items-center justify-between gap-3 rounded-lg px-2 py-1.5 hover:bg-slate-50 dark:hover:bg-slate-800/60"
                  >
                    <div className="min-w-0">
                      <p className="truncate text-sm font-semibold text-slate-950 dark:text-white">
                        {member.fullName}
                      </p>
                      {trainerFilter === "all" ? (
                        <p className="truncate text-xs text-slate-500 dark:text-slate-400">
                          {member.trainerName || trainersById.get(member.trainerId)?.name || ""}
                        </p>
                      ) : null}
                    </div>
                    <button
                      type="button"
                      onClick={async () => {
                        const result = await onUnassignMemberTrainer?.(member.memberId);
                        if (result && result.ok === false) {
                          setAssignmentNotice({ ok: false, message: result.message });
                        }
                      }}
                      className="shrink-0 text-xs font-semibold text-rose-600 hover:text-rose-700"
                    >
                      Quitar
                    </button>
                  </div>
                ))
              )}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
