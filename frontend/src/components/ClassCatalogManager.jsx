import { useEffect, useState } from "react";

const inputClass =
  "mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950";

const initialClassTemplateForm = {
  id: "",
  name: "",
  coach: "",
  duration: "60",
  capacity: "12",
  room: "",
};

/**
 * El catalogo de clases del gimnasio (Spinning, Yoga...): lo que luego se elige en "Programar clase".
 * Vivia en Configuracion, lejos de la unica pantalla que lo usa; ahora esta en Clases, debajo de la
 * agenda. Solo lo monta quien puede administrar clases (politica GymAdmin en el backend).
 */
export default function ClassCatalogManager({ classCatalog = [], onSaveClassTemplate, onDeleteClassTemplate }) {
  const [classTemplateForm, setClassTemplateForm] = useState(initialClassTemplateForm);
  const [classToDelete, setClassToDelete] = useState(null);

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

  function editClassTemplate(template) {
    setClassTemplateForm({
      id: template.id,
      name: template.name,
      coach: template.coach,
      duration: String(template.duration),
      capacity: String(template.capacity),
      room: template.room,
    });
  }

  function confirmDeleteClassTemplate() {
    onDeleteClassTemplate(classToDelete.id);
    if (classTemplateForm.id === classToDelete.id) {
      setClassTemplateForm(initialClassTemplateForm);
    }
    setClassToDelete(null);
  }

  function updateClassTemplateField(field, value) {
    setClassTemplateForm((current) => ({ ...current, [field]: value }));
  }

  function handleClassTemplateSubmit(event) {
    event.preventDefault();

    if (
      !classTemplateForm.name.trim() ||
      !classTemplateForm.coach.trim() ||
      !classTemplateForm.room.trim() ||
      !classTemplateForm.duration ||
      !classTemplateForm.capacity
    ) {
      return;
    }

    onSaveClassTemplate({
      id: classTemplateForm.id || crypto.randomUUID(),
      name: classTemplateForm.name.trim(),
      coach: classTemplateForm.coach.trim(),
      duration: Number(classTemplateForm.duration),
      capacity: Number(classTemplateForm.capacity),
      room: classTemplateForm.room.trim(),
    });

    setClassTemplateForm(initialClassTemplateForm);
  }

  return (
    <div className="grid gap-6 xl:grid-cols-[390px_minmax(0,1fr)]">
      <form
        onSubmit={handleClassTemplateSubmit}
        className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
      >
        <h2 className="text-lg font-bold">{classTemplateForm.id ? "Editar clase" : "Registrar clase"}</h2>
        <p className="text-sm text-slate-500">Las clases registradas aparecen automaticamente al programar una clase.</p>

        <div className="mt-5 grid gap-4 sm:grid-cols-2">
          {[
            ["name", "Nombre de la clase", "Spinning", "text"],
            ["coach", "Entrenador", "Nombre del entrenador", "text"],
            ["duration", "Duracion (min)", "60", "number"],
            ["capacity", "Capacidad", "12", "number"],
            ["room", "Salon o espacio", "Salon principal", "text"],
          ].map(([field, label, placeholder, type]) => (
            <label key={field} className={field === "name" || field === "room" ? "sm:col-span-2" : ""}>
              <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">{label}</span>
              <input
                type={type}
                min={type === "number" ? "1" : undefined}
                value={classTemplateForm[field]}
                onChange={(event) => updateClassTemplateField(field, event.target.value)}
                className={inputClass}
                placeholder={placeholder}
                required
              />
            </label>
          ))}
        </div>

        <div className="mt-5 flex justify-end gap-2">
          {classTemplateForm.id ? (
            <button
              type="button"
              onClick={() => setClassTemplateForm(initialClassTemplateForm)}
              className="h-11 rounded-xl border border-slate-200 px-5 text-sm font-semibold text-slate-600 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
            >
              Cancelar
            </button>
          ) : null}
          <button
            type="submit"
            className="h-11 rounded-xl bg-emerald-500 px-6 text-sm font-bold text-white shadow-md shadow-emerald-500/20 hover:bg-emerald-600"
          >
            {classTemplateForm.id ? "Guardar cambios" : "Agregar clase"}
          </button>
        </div>
      </form>

      <div className="overflow-hidden rounded-2xl border border-slate-200/80 bg-white dark:border-slate-800 dark:bg-slate-900">
        <div className="border-b border-slate-200 px-5 py-4 dark:border-slate-800">
          <h2 className="text-lg font-bold">Registro de clases</h2>
        </div>
        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-slate-200 text-sm dark:divide-slate-800">
            <thead className="text-left text-xs font-semibold uppercase tracking-wide text-slate-500">
              <tr>
                <th className="px-5 py-3">Clase</th>
                <th className="px-5 py-3">Entrenador</th>
                <th className="px-5 py-3">Duracion</th>
                <th className="px-5 py-3">Capacidad</th>
                <th className="px-5 py-3">Espacio</th>
                <th className="px-5 py-3 text-right">Acciones</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100 dark:divide-slate-800">
              {classCatalog.length === 0 ? (
                <tr>
                  <td colSpan={6} className="px-5 py-6 text-center text-slate-500">
                    Aun no hay clases registradas.
                  </td>
                </tr>
              ) : (
                classCatalog.map((template) => (
                  <tr key={template.id}>
                    <td className="px-5 py-3 font-medium text-slate-950 dark:text-white">{template.name}</td>
                    <td className="px-5 py-3 text-slate-600 dark:text-slate-300">{template.coach}</td>
                    <td className="px-5 py-3 text-slate-600 dark:text-slate-300">{template.duration} min</td>
                    <td className="px-5 py-3 text-slate-600 dark:text-slate-300">{template.capacity} cupos</td>
                    <td className="px-5 py-3 text-slate-600 dark:text-slate-300">{template.room}</td>
                    <td className="whitespace-nowrap px-5 py-3 text-right">
                      <button
                        type="button"
                        onClick={() => editClassTemplate(template)}
                        aria-label="Editar clase"
                        title="Editar clase"
                        className="inline-flex h-8 w-8 items-center justify-center rounded-md text-sky-600 transition hover:bg-sky-50 hover:text-sky-700 dark:text-sky-400 dark:hover:bg-sky-950/40"
                      >
                        <PencilIcon className="h-4 w-4" />
                      </button>
                      <button
                        type="button"
                        onClick={() => setClassToDelete(template)}
                        aria-label="Eliminar clase"
                        title="Eliminar clase"
                        className="ml-1 inline-flex h-8 w-8 items-center justify-center rounded-md text-rose-600 transition hover:bg-rose-50 hover:text-rose-700 dark:text-rose-400 dark:hover:bg-rose-950/40"
                      >
                        <TrashIcon className="h-4 w-4" />
                      </button>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {classToDelete ? (
        <div
          className="fixed inset-0 z-50 flex items-center justify-center bg-gray-950/50 p-4"
          onClick={() => setClassToDelete(null)}
        >
          <div
            role="dialog"
            aria-modal="true"
            aria-labelledby="delete-class-template-title"
            onClick={(event) => event.stopPropagation()}
            className="w-full max-w-sm rounded-lg border border-gray-200 bg-white p-5 shadow-xl dark:border-gray-700 dark:bg-gray-800"
          >
            <div className="flex items-center gap-3">
              <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-rose-100 text-rose-600 dark:bg-rose-950/40 dark:text-rose-400">
                <TrashIcon className="h-5 w-5" />
              </div>
              <h2 id="delete-class-template-title" className="text-base font-semibold text-gray-950 dark:text-white">
                Eliminar clase
              </h2>
            </div>

            <p className="mt-3 text-sm text-gray-600 dark:text-gray-300">
              Seguro que deseas eliminar la clase{" "}
              <span className="font-semibold text-gray-950 dark:text-white">{classToDelete.name}</span>? Esta accion no
              se puede deshacer.
            </p>

            <div className="mt-5 flex justify-end gap-2">
              <button
                type="button"
                onClick={() => setClassToDelete(null)}
                className="h-10 rounded-xl border border-gray-300 px-4 text-sm font-semibold text-gray-600 transition hover:bg-gray-50 dark:border-gray-600 dark:text-gray-300 dark:hover:bg-gray-700"
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={confirmDeleteClassTemplate}
                className="h-10 rounded-xl bg-rose-600 px-4 text-sm font-semibold text-white shadow-md shadow-rose-600/20 transition hover:bg-rose-700"
              >
                Eliminar
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </div>
  );
}

function PencilIcon(props) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      {...props}
    >
      <path d="M16.862 4.487a2.1 2.1 0 1 1 2.97 2.97L7.5 19.79l-4.243.707.707-4.243L16.862 4.487Z" />
    </svg>
  );
}

function TrashIcon(props) {
  return (
    <svg
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      strokeWidth="1.8"
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      {...props}
    >
      <path d="M4 7h16" />
      <path d="M9 7V5a2 2 0 0 1 2-2h2a2 2 0 0 1 2 2v2" />
      <path d="M6 7l1 13a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-13" />
      <path d="M10 11v6" />
      <path d="M14 11v6" />
    </svg>
  );
}
