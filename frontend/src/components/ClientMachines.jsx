import { useMemo, useState } from "react";
import { formatDate } from "../dates.js";

/**
 * Las maquinas del gimnasio, para el socio.
 *
 * Complementa lo que ya hace `ClientWorkout`, que muestra la maquina **de cada ejercicio de su
 * rutina** (HU-13) y la avisa cuando no se puede usar (HU-14). Aqui la pregunta es la contraria y no
 * tenia respuesta en la app: "que hay en este gimnasio y que puedo usar hoy", sin depender de lo que
 * el entrenador haya asignado.
 *
 * No hace falta endpoint nuevo: `GET /api/machines` ya esta en la politica `TrainingRead`, la unica
 * deliberadamente abierta al socio porque devuelve el catalogo del propio gimnasio y ningun dato de
 * personas. El servidor ya excluye las dadas de baja (`IsActive`) y ya ordena por zona y nombre.
 *
 * 🔴 **"Disponible" aqui es el estado del inventario, no si esta libre en este momento.** Nada en el
 * sistema registra la ocupacion de una maquina, asi que esta pantalla no puede decir si hay alguien
 * encima. Se llama "Disponible" y no "Libre" a proposito: prometer lo segundo con el dato de lo
 * primero manda al socio al otro extremo del gimnasio a una maquina ocupada.
 */
export default function ClientMachines({ machines, defaultOpen = false }) {
  const [isOpen, setIsOpen] = useState(defaultOpen);
  const [zone, setZone] = useState(null);

  const zones = useMemo(() => zoneCounts(machines), [machines]);
  const available = useMemo(() => machines.filter((m) => m.available).length, [machines]);
  const groups = useMemo(() => groupByZone(machines, zone), [machines, zone]);

  // Un gimnasio sin maquinas cargadas no merece una seccion vacia: el socio no puede hacer nada al
  // respecto y el hueco solo empuja el historial hacia abajo.
  if (machines.length === 0) {
    return null;
  }

  return (
    <section className="mt-5 overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm dark:border-slate-800 dark:bg-slate-900">
      {/* Plegada por defecto: es material de consulta y la pantalla ya es larga en un telefono. El
          resumen del encabezado es justo lo que se mira de pasada ("quedan 12 de 14"), asi que
          abrirla solo hace falta para buscar una maquina concreta. */}
      {/* El h2 envuelve al boton en vez de ir dentro de el: un <button> solo admite contenido de
          frase, asi que un encabezado dentro es HTML invalido y, mas importante, saca a esta seccion
          del indice de encabezados — que es justo por donde la busca quien navega con lector de
          pantalla. Las demas secciones de la pantalla si son h2. */}
      <h2>
        <button
          type="button"
          onClick={() => setIsOpen((current) => !current)}
          aria-expanded={isOpen}
          aria-controls="client-machines-panel"
          className="flex w-full items-center gap-3 p-4 text-left transition hover:bg-slate-50 sm:p-6 dark:hover:bg-slate-800/50"
        >
          <span className="min-w-0 flex-1">
            <span className="block text-lg font-bold sm:text-xl">Maquinas del gimnasio</span>
            <span className="mt-1 block text-sm font-normal text-slate-500 dark:text-slate-400">
              {available} {available === 1 ? "disponible" : "disponibles"} de {machines.length}
            </span>
          </span>
          <span
            aria-hidden="true"
            className={`shrink-0 text-slate-400 transition-transform ${isOpen ? "rotate-180" : ""}`}
          >
            ▾
          </span>
        </button>
      </h2>

      {isOpen ? (
        <div id="client-machines-panel" className="border-t border-slate-100 p-4 sm:p-6 dark:border-slate-800">
          {zones.length > 1 ? (
            <div className="flex flex-wrap gap-2" role="group" aria-label="Filtrar por zona">
              <FilterChip isActive={zone === null} onClick={() => setZone(null)}>
                Todas <span className="opacity-60">({machines.length})</span>
              </FilterChip>
              {zones.map(({ zone: name, count }) => (
                <FilterChip key={name} isActive={zone === name} onClick={() => setZone(name)}>
                  {name} <span className="opacity-60">({count})</span>
                </FilterChip>
              ))}
            </div>
          ) : null}

          <div className={zones.length > 1 ? "mt-5 space-y-5" : "space-y-5"}>
            {groups.map(({ zone: name, items }) => (
              <div key={name}>
                <p className="text-[11px] font-bold uppercase tracking-[0.12em] text-slate-500 dark:text-slate-400">
                  {name}
                </p>
                <ul className="mt-2 space-y-1.5">
                  {items.map((machine) => (
                    <MachineRow key={machine.id} machine={machine} />
                  ))}
                </ul>
              </div>
            ))}
          </div>
        </div>
      ) : null}
    </section>
  );
}

/**
 * Una maquina. El codigo interno va en mono y bien visible porque es lo que esta pegado en la
 * etiqueta de la maquina: es como se encuentra en la sala, no por el nombre.
 */
function MachineRow({ machine }) {
  const style = statusStyle(machine);

  return (
    <li className="flex items-center gap-3 rounded-xl border border-slate-100 px-3 py-2.5 dark:border-slate-800">
      <span aria-hidden="true" className={`h-2.5 w-2.5 shrink-0 rounded-full ${style.dot}`} />

      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold">
          {machine.name}
          {machine.units > 1 ? (
            <span className="ml-1.5 font-normal text-slate-400">×{machine.units}</span>
          ) : null}
        </p>
        <p className="truncate text-xs text-slate-500 dark:text-slate-400">
          {machine.internalCode ? (
            <span className="font-mono">{machine.internalCode}</span>
          ) : (
            "Sin codigo"
          )}
          {machine.category ? ` · ${machine.category}` : ""}
          {/* La fecha solo cuando no se puede usar: en una operativa no dice nada que el socio
              necesite, y en una parada es exactamente lo que va a preguntar en recepcion. */}
          {!machine.available && machine.nextMaintenance
            ? ` · vuelve el ${formatDate(machine.nextMaintenance)}`
            : ""}
        </p>
      </div>

      <span className={`shrink-0 rounded-full px-2.5 py-1 text-[11px] font-bold ${style.badge}`}>
        {style.label}
      </span>
    </li>
  );
}

function statusStyle(machine) {
  if (machine.available) {
    return {
      label: "Disponible",
      dot: "bg-emerald-500",
      badge: "bg-emerald-100 text-emerald-700 dark:bg-emerald-950/50 dark:text-emerald-300",
    };
  }

  // Se distinguen las dos porque al socio le cambian el plan de forma distinta: una vuelve, la otra
  // no. El texto sale del propio estado del servidor para que no haya un segundo vocabulario aqui.
  if (machine.status === "Mantenimiento") {
    return {
      label: "Mantenimiento",
      dot: "bg-amber-500",
      badge: "bg-amber-100 text-amber-700 dark:bg-amber-950/50 dark:text-amber-300",
    };
  }

  return {
    label: machine.status || "No disponible",
    dot: "bg-rose-500",
    badge: "bg-rose-100 text-rose-700 dark:bg-rose-950/50 dark:text-rose-300",
  };
}

/** Las zonas con cuantas maquinas tiene cada una, en el orden en que las manda el servidor. */
function zoneCounts(machines) {
  const counts = new Map();

  for (const machine of machines) {
    const name = zoneOf(machine);
    counts.set(name, (counts.get(name) || 0) + 1);
  }

  return [...counts].map(([zone, count]) => ({ zone, count }));
}

/** Agrupa por zona respetando el orden del servidor (ya viene ordenado por zona y nombre). */
function groupByZone(machines, selected) {
  const groups = [];

  for (const machine of machines) {
    const name = zoneOf(machine);

    if (selected !== null && name !== selected) {
      continue;
    }

    const last = groups[groups.length - 1];

    if (last && last.zone === name) {
      last.items.push(machine);
    } else {
      groups.push({ zone: name, items: [machine] });
    }
  }

  return groups;
}

/**
 * Las maquinas sin zona se agrupan bajo una etiqueta en lugar de quedarse sueltas. Existen de verdad:
 * las que se dieron de alta desde Operaciones nacen sin zona ni codigo interno.
 */
function zoneOf(machine) {
  const zone = (machine.zone || "").trim();
  return zone === "" ? "Sin zona" : zone;
}

function FilterChip({ isActive, onClick, children }) {
  return (
    <button
      type="button"
      onClick={onClick}
      aria-pressed={isActive}
      className={`rounded-full border px-3 py-1.5 text-xs font-bold transition ${
        isActive
          ? "border-slate-900 bg-slate-900 text-white dark:border-white dark:bg-white dark:text-slate-900"
          : "border-slate-200 text-slate-600 hover:border-slate-400 dark:border-slate-700 dark:text-slate-300 dark:hover:border-slate-500"
      }`}
    >
      {children}
    </button>
  );
}
