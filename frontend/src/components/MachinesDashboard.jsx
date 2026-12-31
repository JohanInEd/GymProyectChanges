import { useMemo, useState } from "react";

const statuses = ["Operativo", "Mantenimiento", "Fuera de servicio"];
const categories = ["Fuerza", "Cardio", "Accesorios"];

const emptyMachine = {
  id: "",
  name: "",
  internalCode: "",
  category: "Fuerza",
  zone: "",
  units: "1",
  status: "Operativo",
  nextMaintenance: "",
};

// El nombre y la zona los escribe una persona y van a una ventana que se construye con innerHTML,
// asi que se escapan. No es un riesgo de terceros (solo el propio gimnasio escribe aqui), pero un
// nombre con un "<" romperia la ficha en silencio.
function escapeHtml(value) {
  return String(value)
    .replaceAll("&", "&amp;")
    .replaceAll("<", "&lt;")
    .replaceAll(">", "&gt;")
    .replaceAll('"', "&quot;");
}

const statusStyles = {
  Operativo: "bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300",
  Mantenimiento: "bg-amber-50 text-amber-700 dark:bg-amber-500/10 dark:text-amber-300",
  "Fuera de servicio": "bg-rose-50 text-rose-700 dark:bg-rose-500/10 dark:text-rose-300",
};

/**
 * El inventario de maquinas (modulo 5 de la especificacion).
 *
 * Es la misma tabla que el bloque de equipos de Operaciones: alli se lleva el mantenimiento, aqui la
 * ficha completa con codigo interno, zona y unidades. Un equipo dado de alta en Operaciones aparece
 * aqui sin codigo hasta que alguien lo completa.
 *
 * "Imprimir ficha" saca la etiqueta que se pega en la maquina: nombre, codigo en grande, zona y
 * unidades. HU-12 pide ademas un QR y **no esta**: un QR tiene que llevar a algun sitio, y la
 * pantalla del socio que mostraria la ficha de la maquina no existe todavia (depende del visor de
 * rutinas). Un codigo que se escanea y no resuelve a nada es peor que no ponerlo. Cuando exista esa
 * pantalla, el QR se genera aqui desde la URL — no se guarda un PNG, que quedaria obsoleto en cuanto
 * el codigo cambiara.
 */
export default function MachinesDashboard({
  machines,
  canManageMachines,
  onSaveMachine,
  onUpdateMachineStatus,
  onRetireMachine,
}) {
  const [form, setForm] = useState(emptyMachine);
  const [search, setSearch] = useState("");
  const [zoneFilter, setZoneFilter] = useState("Todas");
  const [statusFilter, setStatusFilter] = useState("Todos");
  const [feedback, setFeedback] = useState("");
  const [pendingRetire, setPendingRetire] = useState(null);

  const zones = useMemo(
    () => ["Todas", ...new Set(machines.map((machine) => machine.zone).filter(Boolean))],
    [machines],
  );

  const filtered = useMemo(() => {
    const query = search.trim().toLowerCase();

    return machines.filter((machine) => {
      const matchesZone = zoneFilter === "Todas" || machine.zone === zoneFilter;
      const matchesStatus = statusFilter === "Todos" || machine.status === statusFilter;
      const matchesSearch =
        !query ||
        machine.name.toLowerCase().includes(query) ||
        (machine.internalCode || "").toLowerCase().includes(query) ||
        (machine.zone || "").toLowerCase().includes(query);

      return matchesZone && matchesStatus && matchesSearch;
    });
  }, [machines, search, statusFilter, zoneFilter]);

  const totals = useMemo(
    () => ({
      machines: machines.length,
      units: machines.reduce((sum, machine) => sum + (machine.units || 0), 0),
      unavailable: machines.filter((machine) => !machine.available).length,
      withoutCode: machines.filter((machine) => !machine.internalCode).length,
    }),
    [machines],
  );

  function updateField(field, value) {
    setForm((current) => ({ ...current, [field]: value }));
  }

  async function submitMachine(event) {
    event.preventDefault();
    const result = await onSaveMachine({
      id: form.id || undefined,
      name: form.name.trim(),
      internalCode: form.internalCode.trim() || null,
      category: form.category,
      zone: form.zone.trim() || null,
      units: Math.max(1, Number(form.units) || 1),
      status: form.status,
      nextMaintenance: form.nextMaintenance || null,
    });

    setFeedback(result.message);
    if (result.ok) {
      setForm(emptyMachine);
    }
  }

  function editMachine(machine) {
    setForm({
      id: machine.id,
      name: machine.name,
      internalCode: machine.internalCode || "",
      category: machine.category || "Fuerza",
      zone: machine.zone || "",
      units: String(machine.units || 1),
      status: machine.status,
      nextMaintenance: machine.nextMaintenance || "",
    });
    setFeedback("");
  }

  async function confirmRetire() {
    const result = await onRetireMachine(pendingRetire.id);
    setPendingRetire(null);
    setFeedback(result.message);
  }

  /**
   * La etiqueta que se pega en la maquina. Se abre en una ventana aparte con su propio estilo en
   * lugar de usar una hoja @media print sobre esta pantalla: aqui hay filtros, formularios y modales
   * que habria que esconder uno por uno, y cualquier bloque nuevo volveria a aparecer en el papel.
   */
  function printCard(machine) {
    const card = window.open("", "_blank", "width=520,height=640");
    if (!card) {
      setFeedback("El navegador bloqueo la ventana de impresion. Permitela e intenta de nuevo.");
      return;
    }

    const rows = [
      ["Zona", machine.zone || "Sin asignar"],
      ["Categoria", machine.category || "Sin categoria"],
      ["Unidades", String(machine.units)],
      ["Estado", machine.status],
    ];

    card.document.write(`<!doctype html><html lang="es"><head><meta charset="utf-8">
      <title>Ficha ${escapeHtml(machine.name)}</title>
      <style>
        body { font-family: system-ui, sans-serif; margin: 0; padding: 32px; color: #0f172a; }
        h1 { font-size: 26px; margin: 0 0 4px; }
        .code { font-family: ui-monospace, monospace; font-size: 46px; font-weight: 700;
                letter-spacing: 2px; margin: 20px 0; padding: 16px; text-align: center;
                border: 3px solid #0f172a; border-radius: 12px; }
        .none { font-size: 15px; font-weight: 400; letter-spacing: 0; color: #64748b; }
        table { width: 100%; border-collapse: collapse; font-size: 15px; }
        td { padding: 8px 0; border-bottom: 1px solid #e2e8f0; }
        td:last-child { text-align: right; font-weight: 600; }
        p.hint { margin-top: 28px; font-size: 12px; color: #64748b; }
      </style></head><body>
      <h1>${escapeHtml(machine.name)}</h1>
      <div class="code">${
        machine.internalCode
          ? escapeHtml(machine.internalCode)
          : '<span class="none">Sin codigo interno</span>'
      }</div>
      <table>${rows
        .map(([label, value]) => `<tr><td>${label}</td><td>${escapeHtml(value)}</td></tr>`)
        .join("")}</table>
      <p class="hint">Ficha generada desde el inventario de maquinas.</p>
      </body></html>`);

    card.document.close();
    card.focus();
    card.print();
  }

  return (
    <section className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {[
          ["Maquinas registradas", totals.machines, "text-slate-900 dark:text-white"],
          ["Unidades en sala", totals.units, "text-emerald-600 dark:text-emerald-400"],
          ["No disponibles", totals.unavailable, "text-rose-600 dark:text-rose-400"],
          ["Sin codigo interno", totals.withoutCode, "text-amber-600 dark:text-amber-400"],
        ].map(([label, value, tone]) => (
          <article
            key={label}
            className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
          >
            <p className="text-xs font-semibold uppercase tracking-wide text-slate-500">{label}</p>
            <p className={`mt-2 text-2xl font-bold ${tone}`}>{value}</p>
          </article>
        ))}
      </div>

      {totals.withoutCode > 0 ? (
        <p className="rounded-2xl border border-amber-200 bg-amber-50 px-5 py-4 text-sm text-amber-800 dark:border-amber-500/30 dark:bg-amber-500/10 dark:text-amber-200">
          Hay {totals.withoutCode} maquina(s) sin codigo interno. Son equipos registrados desde
          Operaciones: completalos aqui para poder etiquetarlos y asociarlos a ejercicios.
        </p>
      ) : null}

      <div className="grid gap-6 xl:grid-cols-[minmax(0,380px)_minmax(0,1fr)]">
        {canManageMachines ? (
          <form
            onSubmit={submitMachine}
            className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
          >
            <h2 className="text-lg font-bold">{form.id ? "Editar maquina" : "Registrar maquina"}</h2>
            <p className="text-sm text-slate-500">
              El codigo interno es unico dentro de tu gimnasio y es lo que se imprime en la etiqueta.
            </p>

            <div className="mt-5 space-y-4">
              <label className="block">
                <span className="text-xs font-semibold uppercase tracking-wide">Nombre</span>
                <input
                  value={form.name}
                  onChange={(event) => updateField("name", event.target.value)}
                  placeholder="Prensa 45 grados"
                  required
                  className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                />
              </label>

              <div className="grid gap-4 sm:grid-cols-2">
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Codigo interno</span>
                  <input
                    value={form.internalCode}
                    onChange={(event) => updateField("internalCode", event.target.value)}
                    placeholder="MAQ-014"
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm uppercase dark:border-slate-700 dark:bg-slate-950"
                  />
                </label>
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Unidades</span>
                  <input
                    type="number"
                    min="1"
                    max="999"
                    value={form.units}
                    onChange={(event) => updateField("units", event.target.value)}
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </label>
              </div>

              <div className="grid gap-4 sm:grid-cols-2">
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Zona</span>
                  <input
                    value={form.zone}
                    onChange={(event) => updateField("zone", event.target.value)}
                    placeholder="Piernas"
                    list="machine-zones"
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                  <datalist id="machine-zones">
                    {zones.filter((zone) => zone !== "Todas").map((zone) => (
                      <option key={zone} value={zone} />
                    ))}
                  </datalist>
                </label>
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Categoria</span>
                  <select
                    value={form.category}
                    onChange={(event) => updateField("category", event.target.value)}
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  >
                    {categories.map((category) => (
                      <option key={category}>{category}</option>
                    ))}
                  </select>
                </label>
              </div>

              <div className="grid gap-4 sm:grid-cols-2">
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Estado</span>
                  <select
                    value={form.status}
                    onChange={(event) => updateField("status", event.target.value)}
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  >
                    {statuses.map((status) => (
                      <option key={status}>{status}</option>
                    ))}
                  </select>
                </label>
                <label className="block">
                  <span className="text-xs font-semibold uppercase tracking-wide">Mantenimiento</span>
                  <input
                    type="date"
                    value={form.nextMaintenance}
                    onChange={(event) => updateField("nextMaintenance", event.target.value)}
                    className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                  />
                </label>
              </div>
            </div>

            <div className="mt-5 flex flex-wrap gap-3">
              <button
                type="submit"
                className="h-11 rounded-xl bg-emerald-500 px-5 text-sm font-bold text-white hover:bg-emerald-600"
              >
                {form.id ? "Guardar cambios" : "Agregar maquina"}
              </button>
              {form.id ? (
                <button
                  type="button"
                  onClick={() => {
                    setForm(emptyMachine);
                    setFeedback("");
                  }}
                  className="h-11 rounded-xl border border-slate-200 px-5 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                >
                  Cancelar
                </button>
              ) : null}
            </div>

            {feedback ? <p className="mt-3 text-sm text-slate-500">{feedback}</p> : null}
          </form>
        ) : (
          <div className="rounded-2xl border border-slate-200/80 bg-white p-5 text-sm text-slate-500 dark:border-slate-800 dark:bg-slate-900">
            Consulta el inventario y la zona de cada maquina. El registro y los cambios de estado los
            hace el propietario o un administrador.
          </div>
        )}

        <div className="overflow-hidden rounded-2xl border border-slate-200/80 bg-white shadow-lg shadow-emerald-500/10 dark:border-slate-800 dark:bg-slate-900 dark:shadow-emerald-900/30">
          <div className="flex flex-col gap-3 border-b border-l-4 border-slate-200 border-l-emerald-500 px-5 py-4 dark:border-slate-800 dark:border-l-emerald-400 sm:flex-row sm:items-end sm:justify-between">
            <div>
              <h2 className="font-bold">Inventario de maquinas</h2>
              <p className="text-sm text-slate-500">{filtered.length} de {machines.length}</p>
            </div>
            <div className="flex flex-wrap gap-2">
              <input
                value={search}
                onChange={(event) => setSearch(event.target.value)}
                placeholder="Buscar nombre o codigo"
                className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950 sm:w-52"
              />
              <select
                value={zoneFilter}
                onChange={(event) => setZoneFilter(event.target.value)}
                className="h-10 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
              >
                {zones.map((zone) => (
                  <option key={zone}>{zone}</option>
                ))}
              </select>
              <select
                value={statusFilter}
                onChange={(event) => setStatusFilter(event.target.value)}
                className="h-10 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
              >
                {["Todos", ...statuses].map((status) => (
                  <option key={status}>{status}</option>
                ))}
              </select>
            </div>
          </div>

          {machines.length === 0 ? (
            <p className="px-5 py-10 text-center text-sm text-slate-500">
              Todavia no hay maquinas registradas. Agrega la primera para poder asociarla a ejercicios.
            </p>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full min-w-[720px] text-sm">
                <thead className="bg-slate-50 text-left text-xs font-semibold uppercase tracking-wide text-slate-500 dark:bg-slate-950/40">
                  <tr>
                    <th className="px-5 py-3">Maquina</th>
                    <th className="px-5 py-3">Codigo</th>
                    <th className="px-5 py-3">Zona</th>
                    <th className="px-5 py-3">Unidades</th>
                    <th className="px-5 py-3">Ejercicios</th>
                    <th className="px-5 py-3">Estado</th>
                    <th className="px-5 py-3 text-right">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
                  {filtered.map((machine) => (
                    <tr key={machine.id}>
                      <td className="px-5 py-3">
                        <p className="font-semibold">{machine.name}</p>
                        <p className="text-xs text-slate-500">{machine.category || "Sin categoria"}</p>
                      </td>
                      <td className="px-5 py-3 font-mono text-xs">
                        {machine.internalCode || <span className="text-slate-400">Sin codigo</span>}
                      </td>
                      <td className="px-5 py-3">{machine.zone || <span className="text-slate-400">—</span>}</td>
                      <td className="px-5 py-3">{machine.units}</td>
                      <td className="px-5 py-3">{machine.exerciseCount}</td>
                      <td className="px-5 py-3">
                        {canManageMachines ? (
                          <select
                            value={machine.status}
                            onChange={(event) => onUpdateMachineStatus(machine.id, event.target.value)}
                            className="h-9 rounded-xl border border-slate-200 bg-white px-2 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
                          >
                            {statuses.map((status) => (
                              <option key={status}>{status}</option>
                            ))}
                          </select>
                        ) : (
                          <span
                            className={`inline-flex rounded-full px-2.5 py-1 text-xs font-semibold ${statusStyles[machine.status] || ""}`}
                          >
                            {machine.status}
                          </span>
                        )}
                      </td>
                      <td className="px-5 py-3">
                        <div className="flex justify-end gap-2">
                          <button
                            type="button"
                            onClick={() => printCard(machine)}
                            className="rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                          >
                            Ficha
                          </button>
                          {canManageMachines ? (
                            <>
                              <button
                                type="button"
                                onClick={() => editMachine(machine)}
                                className="rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                              >
                                Editar
                              </button>
                              <button
                                type="button"
                                onClick={() => setPendingRetire(machine)}
                                className="rounded-lg border border-rose-200 px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/40 dark:text-rose-300 dark:hover:bg-rose-500/10"
                              >
                                Dar de baja
                              </button>
                            </>
                          ) : null}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>

      {pendingRetire ? (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-6 dark:border-slate-700 dark:bg-slate-900">
            <h3 className="text-lg font-bold">Dar de baja la maquina</h3>
            <p className="mt-2 text-sm text-slate-500">
              "{pendingRetire.name}" saldra del inventario y de Operaciones. No se borra: los
              ejercicios que la usan la siguen mostrando, y puedes volver a activarla editandola.
            </p>
            {pendingRetire.exerciseCount > 0 ? (
              <p className="mt-3 rounded-xl bg-amber-50 px-3 py-2 text-sm text-amber-800 dark:bg-amber-500/10 dark:text-amber-200">
                {pendingRetire.exerciseCount} ejercicio(s) la usan y quedaran marcados como no
                disponibles.
              </p>
            ) : null}
            <div className="mt-5 flex justify-end gap-3">
              <button
                type="button"
                onClick={() => setPendingRetire(null)}
                className="h-10 rounded-xl border border-slate-200 px-4 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={confirmRetire}
                className="h-10 rounded-xl bg-rose-500 px-4 text-sm font-bold text-white hover:bg-rose-600"
              >
                Dar de baja
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </section>
  );
}
