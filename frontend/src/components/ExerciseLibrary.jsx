import { useMemo, useRef, useState } from "react";
import ExerciseMedia from "./ExerciseMedia.jsx";
import MuscleGroupFilter from "./MuscleGroupFilter.jsx";
import MuscleMap, { MUSCLE_GROUP_LABELS } from "./MuscleMap.jsx";
import { contraindicationLabels, zoneLabel } from "../contraindications.js";
import { canReencodeVideo, optimizeImage, reencodeVideo } from "../mediaCompression.js";

// Los nombres de los grupos viven en MuscleMap.jsx, junto al dibujo que los representa, para que la
// etiqueta y la zona pintada no puedan separarse.
const muscleGroupLabels = MUSCLE_GROUP_LABELS;

const movementPatternLabels = {
  EmpujeHorizontal: "Empuje horizontal",
  EmpujeVertical: "Empuje vertical",
  TraccionHorizontal: "Traccion horizontal",
  TraccionVertical: "Traccion vertical",
  DominanteRodilla: "Dominante de rodilla",
  DominanteCadera: "Dominante de cadera",
  Core: "Core",
  Cardio: "Cardio",
  Aislamiento: "Aislamiento (una articulacion)",
};

const emptyForm = {
  id: "",
  name: "",
  primaryMuscleGroup: "Pecho",
  secondaryMuscleGroups: [],
  type: "Fuerza",
  movementPattern: "EmpujeHorizontal",
  minimumLevel: "Principiante",
  isCompound: false,
  instructions: "",
  commonMistakes: "",
  contraindications: [],
  isModifiable: false,
  alternativeExerciseId: "",
  machineIds: [],
};

const IMAGE_MAX_BYTES = 2 * 1024 * 1024;
const ANIMATION_MAX_BYTES = 3 * 1024 * 1024;
const ANIMATION_MAX_SECONDS = 15;
const IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp"];
const ANIMATION_TYPES = ["image/gif", "video/mp4", "video/webm"];
// Lo que se acepta elegir: ademas de lo que guarda el servidor, el .mov del iPhone, que nunca se sube
// tal cual porque se recodifica a WebM/MP4 antes de enviarlo (ver prepareAnimation).
const ANIMATION_INPUT_TYPES = [...ANIMATION_TYPES, "video/quicktime"];

const hasMuscleMap = (exercise) =>
  exercise.primaryMuscles?.length > 0 || exercise.secondaryMuscles?.length > 0;

/**
 * Lo que ensena el recuadro de una tarjeta: "image", "animation" o "muscles".
 *
 * Sin eleccion del entrenador va la foto si la hay, y si no el mapa de musculos: casi todo el
 * catalogo entra sin foto, y un recuadro gris "Sin imagen" en cada tarjeta no decia nada que el
 * aviso "Sin foto" no dijera ya.
 */
function cardMediaView(exercise, chosen) {
  if (chosen === "animation" && exercise.animationUrl) return "animation";
  if (chosen === "muscles" && hasMuscleMap(exercise)) return "muscles";
  if (chosen === "image" && exercise.imageUrl) return "image";
  return exercise.imageUrl || !hasMuscleMap(exercise) ? "image" : "muscles";
}

/**
 * La biblioteca de ejercicios del gimnasio (modulo 4 de la especificacion).
 *
 * Las validaciones de archivo de aqui son una comodidad, no un control: el servidor vuelve a
 * comprobar tamano y formato, y es el unico que decide. La excepcion util es la **duracion** de la
 * animacion: los 15 segundos de 9.1 solo se miden aqui, porque leerlos en el servidor exige
 * interpretar el contenedor del video. Quien llame a la API directamente sube una animacion mas
 * larga si pesa menos de 3 MB.
 */
export default function ExerciseLibrary({
  exercises,
  machines,
  canAuthorExercises,
  canDeleteExercises,
  presets = [],
  onSaveExercise,
  onDeleteExercise,
  onImportPresets,
}) {
  const [form, setForm] = useState(emptyForm);
  const [search, setSearch] = useState("");
  const [groupFilter, setGroupFilter] = useState("Todos");
  const [typeFilter, setTypeFilter] = useState("Todos");
  const [levelFilter, setLevelFilter] = useState("Todos");
  const [feedback, setFeedback] = useState("");
  const [fileError, setFileError] = useState("");
  const [saving, setSaving] = useState(false);
  // Lo que se muestra en el boton mientras se reducen la foto o el video, antes de guardar.
  const [preparing, setPreparing] = useState("");
  const [pendingDelete, setPendingDelete] = useState(null);
  // La vista elegida para el recuadro de cada tarjeta, por id (ver cardMediaView).
  const [mediaView, setMediaView] = useState({});
  const [showCatalog, setShowCatalog] = useState(false);
  const [selectedPresets, setSelectedPresets] = useState([]);
  const [catalogGroup, setCatalogGroup] = useState("Todos");
  const [importing, setImporting] = useState(false);
  const [importResult, setImportResult] = useState(null);
  const imageInput = useRef(null);
  const animationInput = useRef(null);

  const availableMachines = useMemo(() => machines.filter((machine) => machine.active), [machines]);

  const filtered = useMemo(() => {
    const query = search.trim().toLowerCase();

    return exercises.filter((exercise) => {
      const matchesGroup = groupFilter === "Todos" || exercise.primaryMuscleGroup === groupFilter;
      const matchesType = typeFilter === "Todos" || exercise.type === typeFilter;
      const matchesLevel = levelFilter === "Todos" || exercise.minimumLevel === levelFilter;
      const matchesSearch = !query || exercise.name.toLowerCase().includes(query);

      return matchesGroup && matchesType && matchesLevel && matchesSearch;
    });
  }, [exercises, groupFilter, levelFilter, search, typeFilter]);

  // Cuantos ejercicios hay en cada grupo, respetando los demas filtros pero **no** el de grupo: con
  // "Pierna" elegido, los otros ocho contadores tienen que seguir diciendo lo que hay detras de
  // ellos, o el control deja de servir para explorar la biblioteca.
  const groupCounts = useMemo(() => {
    const query = search.trim().toLowerCase();
    const counts = { Todos: 0 };

    for (const exercise of exercises) {
      if (typeFilter !== "Todos" && exercise.type !== typeFilter) continue;
      if (levelFilter !== "Todos" && exercise.minimumLevel !== levelFilter) continue;
      if (query && !exercise.name.toLowerCase().includes(query)) continue;

      counts.Todos += 1;
      counts[exercise.primaryMuscleGroup] = (counts[exercise.primaryMuscleGroup] ?? 0) + 1;
    }

    return counts;
  }, [exercises, levelFilter, search, typeFilter]);

  const totals = useMemo(
    () => ({
      exercises: exercises.length,
      withAnimation: exercises.filter((exercise) => exercise.animationUrl).length,
      unavailable: exercises.filter((exercise) => !exercise.machineAvailable).length,
      // Los que entraron desde el catalogo sugerido y todavia esperan la foto del gimnasio.
      withoutImage: exercises.filter((exercise) => !exercise.imageUrl).length,
    }),
    [exercises],
  );

  // Lo que el gimnasio aun no tiene. Lo que ya tiene se sigue mostrando, marcado, porque saber que ya
  // lo tienes es la mitad de la respuesta a "?que me falta?".
  const catalogGroups = useMemo(
    () => Array.from(new Set(presets.map((preset) => preset.primaryMuscleGroup))),
    [presets],
  );

  const visiblePresets = useMemo(
    () =>
      presets.filter(
        (preset) => catalogGroup === "Todos" || preset.primaryMuscleGroup === catalogGroup,
      ),
    [presets, catalogGroup],
  );

  const importablePresets = useMemo(
    () => visiblePresets.filter((preset) => !preset.alreadyInLibrary),
    [visiblePresets],
  );

  const pendingPresetCount = useMemo(
    () => presets.filter((preset) => !preset.alreadyInLibrary).length,
    [presets],
  );

  function togglePreset(key) {
    setImportResult(null);
    setSelectedPresets((current) =>
      current.includes(key) ? current.filter((item) => item !== key) : [...current, key],
    );
  }

  function toggleVisiblePresets() {
    setImportResult(null);
    const keys = importablePresets.map((preset) => preset.key);
    const allSelected = keys.length > 0 && keys.every((key) => selectedPresets.includes(key));

    setSelectedPresets((current) =>
      allSelected
        ? current.filter((key) => !keys.includes(key))
        : Array.from(new Set([...current, ...keys])),
    );
  }

  async function importSelectedPresets() {
    if (selectedPresets.length === 0) {
      return;
    }

    setImporting(true);
    const result = await onImportPresets(selectedPresets);
    setImporting(false);

    setImportResult(result);
    if (result.ok) {
      setSelectedPresets([]);
    }
  }

  function updateField(field, value) {
    setForm((current) => ({ ...current, [field]: value }));
  }

  function toggleInList(field, value) {
    setForm((current) => {
      const nextList = current[field].includes(value)
        ? current[field].filter((item) => item !== value)
        : [...current[field], value];

      return {
        ...current,
        [field]: nextList,
        ...(field === "contraindications" && nextList.length === 0 ? { isModifiable: false } : {}),
      };
    });
  }

  /** Los 15 segundos de 9.1. El servidor no puede medirlos, asi que este es el unico sitio. */
  function readDuration(file) {
    return new Promise((resolve) => {
      if (file.type === "image/gif") {
        // Un GIF no expone duracion a traves de <video>; los cuadros habria que contarlos byte a
        // byte. Se acepta por tamano, que es el limite que si se puede comprobar.
        resolve(null);
        return;
      }

      const probe = document.createElement("video");
      const url = URL.createObjectURL(file);
      probe.preload = "metadata";
      probe.onloadedmetadata = () => {
        URL.revokeObjectURL(url);
        resolve(Number.isFinite(probe.duration) ? probe.duration : null);
      };
      probe.onerror = () => {
        URL.revokeObjectURL(url);
        resolve(null);
      };
      probe.src = url;
    });
  }

  /**
   * Deja la animacion lista para el servidor. Un video que pesa mas de 3 MB, o un .mov, se recodifica
   * aqui; la duracion se mide antes, sobre el original, porque el WebM que graba el navegador no la
   * declara. Devuelve { file } o { error }. Un GIF no se puede recodificar: se pide como video.
   */
  async function prepareAnimation(animation) {
    if (!animation || animation.type === "image/gif") {
      return { file: animation };
    }

    const needsReencode = animation.size > ANIMATION_MAX_BYTES || animation.type === "video/quicktime";
    if (!needsReencode) {
      return { file: animation };
    }

    const duration = await readDuration(animation);
    if (duration !== null && duration > ANIMATION_MAX_SECONDS) {
      return {
        error: `La animacion no puede durar mas de ${ANIMATION_MAX_SECONDS} segundos (esta dura ${Math.round(duration)}). Recortala y vuelve a subirla.`,
      };
    }

    if (!canReencodeVideo()) {
      return {
        error: "Este navegador no puede optimizar el video. Subelo en MP4 o WebM de menos de 3 MB, o prueba desde Chrome.",
      };
    }

    try {
      const file = await reencodeVideo(animation, {
        maxBytes: ANIMATION_MAX_BYTES,
        durationSeconds: duration,
        onProgress: (fraction) =>
          setPreparing(`Optimizando video ${Math.round(fraction * 100)}%...`),
      });
      return { file };
    } catch {
      return {
        error: "No se pudo optimizar el video. Prueba con uno mas corto o subelo en MP4 de menos de 3 MB.",
      };
    }
  }

  async function validateFiles(image, animation) {
    if (image) {
      if (!IMAGE_TYPES.includes(image.type)) {
        return "La imagen debe ser JPG, PNG o WebP.";
      }
      if (image.size > IMAGE_MAX_BYTES) {
        return "La imagen no puede superar 2 MB. Formatos: JPG, PNG, WebP";
      }
    }

    if (animation) {
      if (!ANIMATION_TYPES.includes(animation.type)) {
        return "La animacion debe ser GIF, MP4 o WebM.";
      }
      if (animation.size > ANIMATION_MAX_BYTES) {
        return animation.type === "image/gif"
          ? "El GIF supera 3 MB. Subelo como video (MP4 o MOV): los videos se optimizan solos."
          : "La animacion no puede superar 3 MB. Formatos: GIF, MP4, WebM";
      }
      const duration = await readDuration(animation);
      if (duration !== null && duration > ANIMATION_MAX_SECONDS) {
        return `La animacion no puede durar mas de ${ANIMATION_MAX_SECONDS} segundos (esta dura ${Math.round(duration)}).`;
      }
    }

    return "";
  }

  async function submitExercise(event) {
    event.preventDefault();
    setFileError("");

    const pickedImage = imageInput.current?.files?.[0] || null;
    const pickedAnimation = animationInput.current?.files?.[0] || null;

    setSaving(true);

    // Antes de validar se reducen: la foto del celular y el video pesan varias veces el limite, y
    // rechazarlos dejaria al entrenador sin forma de subir lo que acaba de grabar.
    let image = pickedImage;
    if (image && IMAGE_TYPES.includes(image.type)) {
      setPreparing("Optimizando imagen...");
      image = await optimizeImage(image, { maxBytes: IMAGE_MAX_BYTES });
    }

    if (pickedAnimation && pickedAnimation.type !== "image/gif") {
      setPreparing("Optimizando video...");
    }
    const prepared = await prepareAnimation(pickedAnimation);
    setPreparing("");

    // La imagen es opcional: se puede crear el ejercicio sin foto y subirla despues. Al editar se
    // conserva la que ya tiene si no se sube otra. Lo unico que se valida es el archivo que si venga.
    const problem = prepared.error || (await validateFiles(image, prepared.file));
    if (problem) {
      setSaving(false);
      setFileError(problem);
      return;
    }

    const result = await onSaveExercise({ ...form, name: form.name.trim() }, image, prepared.file);
    setSaving(false);

    setFeedback(result.message);
    if (result.ok) {
      resetForm();
    }
  }

  function resetForm() {
    setForm(emptyForm);
    setFileError("");
    if (imageInput.current) imageInput.current.value = "";
    if (animationInput.current) animationInput.current.value = "";
  }

  function editExercise(exercise) {
    setForm({
      id: exercise.id,
      name: exercise.name,
      primaryMuscleGroup: exercise.primaryMuscleGroup,
      secondaryMuscleGroups: exercise.secondaryMuscleGroups,
      type: exercise.type,
      movementPattern: exercise.movementPattern,
      minimumLevel: exercise.minimumLevel,
      isCompound: exercise.isCompound,
      instructions: exercise.instructions || "",
      commonMistakes: exercise.commonMistakes || "",
      contraindications: exercise.contraindications || [],
      isModifiable: Boolean(exercise.isModifiable && exercise.contraindications?.length > 0),
      alternativeExerciseId: exercise.alternativeExerciseId || "",
      machineIds: exercise.machines.map((machine) => machine.machineId),
    });
    setFeedback("");
    setFileError("");
    if (imageInput.current) imageInput.current.value = "";
    if (animationInput.current) animationInput.current.value = "";
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  async function confirmDelete() {
    const result = await onDeleteExercise(pendingDelete.id);
    setPendingDelete(null);
    setFeedback(result.message);
  }

  return (
    <section className="space-y-6">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {[
          ["Ejercicios activos", totals.exercises, "text-slate-900 dark:text-white"],
          ["Con animacion", totals.withAnimation, "text-emerald-600 dark:text-emerald-400"],
          ["Maquina no disponible", totals.unavailable, "text-rose-600 dark:text-rose-400"],
          ["Sin foto", totals.withoutImage, "text-amber-600 dark:text-amber-400"],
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

      {canAuthorExercises && presets.length > 0 ? (
        <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <h2 className="text-lg font-bold">Catalogo sugerido</h2>
              <p className="text-sm text-slate-500">
                {pendingPresetCount === 0
                  ? "Ya tienes en tu biblioteca los "
                  : "Ejercicios que existen en cualquier gimnasio, con instrucciones y errores comunes ya escritos. "}
                {pendingPresetCount === 0
                  ? `${presets.length} ejercicios del catalogo.`
                  : `Te faltan ${pendingPresetCount} de ${presets.length}.`}
              </p>
            </div>
            <button
              type="button"
              onClick={() => setShowCatalog((current) => !current)}
              className="h-10 rounded-xl border border-slate-200 px-4 text-sm font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
            >
              {showCatalog ? "Ocultar catalogo" : "Ver catalogo"}
            </button>
          </div>

          {showCatalog ? (
            <>
              <p className="mt-4 rounded-xl bg-amber-50 px-4 py-3 text-sm text-amber-900 dark:bg-amber-950/30 dark:text-amber-100">
                Estos ejercicios entran <span className="font-semibold">sin foto</span>: el catalogo es el
                mismo para todos los gimnasios y una imagen generica seria la maquina de otro. Quedan
                marcados como "Sin foto" hasta que subas la tuya, y ya se pueden asignar en una rutina.
              </p>

              <div className="mt-4 flex flex-wrap items-center gap-2">
                <select
                  value={catalogGroup}
                  onChange={(event) => setCatalogGroup(event.target.value)}
                  className="h-10 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
                >
                  <option value="Todos">Todos los grupos</option>
                  {catalogGroups.map((group) => (
                    <option key={group} value={group}>
                      {muscleGroupLabels[group] || group}
                    </option>
                  ))}
                </select>
                <button
                  type="button"
                  onClick={toggleVisiblePresets}
                  disabled={importablePresets.length === 0}
                  className="h-10 rounded-xl border border-slate-200 px-4 text-xs font-semibold text-slate-600 hover:bg-slate-50 disabled:opacity-40 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                >
                  Seleccionar los {importablePresets.length} que faltan
                </button>
                <button
                  type="button"
                  onClick={importSelectedPresets}
                  disabled={selectedPresets.length === 0 || importing}
                  className="h-10 rounded-xl bg-emerald-500 px-5 text-sm font-bold text-white shadow-md shadow-emerald-500/20 hover:bg-emerald-600 disabled:opacity-40"
                >
                  {importing
                    ? "Importando..."
                    : `Importar ${selectedPresets.length || ""}`.trim()}
                </button>
              </div>

              <div className="mt-4 grid max-h-96 gap-2 overflow-y-auto sm:grid-cols-2 xl:grid-cols-3">
                {visiblePresets.map((preset) => {
                  const isSelected = selectedPresets.includes(preset.key);

                  return (
                    <button
                      key={preset.key}
                      type="button"
                      onClick={() => togglePreset(preset.key)}
                      disabled={preset.alreadyInLibrary}
                      className={`rounded-xl border px-3 py-2 text-left transition disabled:cursor-default ${
                        preset.alreadyInLibrary
                          ? "border-slate-200 bg-slate-50 text-slate-400 dark:border-slate-800 dark:bg-slate-800/40 dark:text-slate-500"
                          : isSelected
                            ? "border-emerald-400 bg-emerald-50 text-emerald-800 dark:border-emerald-500 dark:bg-emerald-950/40 dark:text-emerald-100"
                            : "border-slate-200 hover:border-emerald-200 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800/60"
                      }`}
                    >
                      <span className="block truncate text-sm font-semibold">{preset.name}</span>
                      <span className="block truncate text-xs opacity-80">
                        {muscleGroupLabels[preset.primaryMuscleGroup] || preset.primaryMuscleGroup} ·{" "}
                        {preset.type} · {preset.minimumLevel}
                      </span>
                      <span className="mt-0.5 block truncate text-xs opacity-70">
                        {preset.alreadyInLibrary
                          ? "Ya en tu biblioteca"
                          : preset.suggestedMachine
                            ? preset.machineAvailableInGym
                              ? `Se asociara a ${preset.suggestedMachine}`
                              : `Suele usar ${preset.suggestedMachine} (no registrada)`
                            : "Sin maquina"}
                      </span>
                      {preset.contraindications?.length > 0 ? (
                        <span
                          className={`mt-1 block truncate text-[11px] font-medium ${
                            preset.alreadyInLibrary
                              ? "opacity-60"
                              : preset.isModifiable
                                ? "text-amber-700 dark:text-amber-300"
                                : "text-rose-600 dark:text-rose-300"
                          }`}
                        >
                          {preset.isModifiable ? "Ajustable (peso/técnica): " : "Contraindicado: "}
                          {preset.contraindications.map(zoneLabel).join(", ")}
                        </span>
                      ) : null}
                    </button>
                  );
                })}
              </div>

              {importResult ? (
                <p
                  className={`mt-4 rounded-xl px-4 py-3 text-sm font-medium ${
                    importResult.ok
                      ? "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-200"
                      : "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-200"
                  }`}
                  aria-live="polite"
                >
                  {importResult.message}
                </p>
              ) : null}
            </>
          ) : null}
        </div>
      ) : null}

      {canAuthorExercises ? (
        <form
          onSubmit={submitExercise}
          className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900"
        >
          <h2 className="text-lg font-bold">{form.id ? "Editar ejercicio" : "Nuevo ejercicio"}</h2>
          <p className="text-sm text-slate-500">
            La imagen y la animacion son opcionales: puedes crear el ejercicio ahora y subir la foto
            despues. Queda marcado como "Sin foto" hasta entonces, y ya se puede asignar en una rutina.
          </p>

          <div className="mt-5 grid gap-4 lg:grid-cols-3">
            <label className="block lg:col-span-2">
              <span className="text-xs font-semibold uppercase tracking-wide">Nombre</span>
              <input
                value={form.name}
                onChange={(event) => updateField("name", event.target.value)}
                placeholder="Press banca"
                required
                maxLength={120}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </label>

            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Grupo muscular</span>
              <select
                value={form.primaryMuscleGroup}
                onChange={(event) => updateField("primaryMuscleGroup", event.target.value)}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                {Object.entries(muscleGroupLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>

            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Tipo</span>
              <select
                value={form.type}
                onChange={(event) => updateField("type", event.target.value)}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                {["Fuerza", "Cardio", "Movilidad"].map((type) => (
                  <option key={type} value={type}>
                    {type}
                  </option>
                ))}
              </select>
            </label>

            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Patron de movimiento</span>
              <select
                value={form.movementPattern}
                onChange={(event) => updateField("movementPattern", event.target.value)}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                {Object.entries(movementPatternLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>

            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Nivel minimo</span>
              <select
                value={form.minimumLevel}
                onChange={(event) => updateField("minimumLevel", event.target.value)}
                className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
              >
                {["Principiante", "Intermedio", "Avanzado"].map((level) => (
                  <option key={level} value={level}>
                    {level}
                  </option>
                ))}
              </select>
            </label>
          </div>

          <div className="mt-4 grid gap-4 lg:grid-cols-2">
            <fieldset>
              <legend className="text-xs font-semibold uppercase tracking-wide">
                Grupos secundarios
              </legend>
              <div className="mt-2 flex flex-wrap gap-2">
                {Object.entries(muscleGroupLabels)
                  .filter(([value]) => value !== form.primaryMuscleGroup)
                  .map(([value, label]) => (
                    <button
                      key={value}
                      type="button"
                      onClick={() => toggleInList("secondaryMuscleGroups", value)}
                      className={`rounded-full border px-3 py-1 text-xs font-semibold transition ${
                        form.secondaryMuscleGroups.includes(value)
                          ? "border-emerald-500 bg-emerald-50 text-emerald-700 dark:bg-emerald-500/10 dark:text-emerald-300"
                          : "border-slate-200 text-slate-500 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800"
                      }`}
                    >
                      {label}
                    </button>
                  ))}
              </div>
            </fieldset>

            <fieldset>
              <legend className="flex flex-wrap items-center gap-2 text-xs font-semibold uppercase tracking-wide">
                <span>Contraindicaciones</span>
                {form.contraindications.length > 0 ? (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[10px] font-bold normal-case tracking-normal ${
                      form.isModifiable
                        ? "bg-amber-100 text-amber-800 dark:bg-amber-950/60 dark:text-amber-300"
                        : "bg-rose-100 text-rose-700 dark:bg-rose-950/60 dark:text-rose-300"
                    }`}
                  >
                    {form.isModifiable ? "Ajustable" : "No asignar"}
                  </span>
                ) : null}
              </legend>
              <div className="mt-2 flex flex-wrap gap-2">
                {Object.entries(contraindicationLabels).map(([value, label]) => {
                  const selected = form.contraindications.includes(value);
                  return (
                    <button
                      key={value}
                      type="button"
                      onClick={() => toggleInList("contraindications", value)}
                      className={`rounded-full border px-3 py-1 text-xs font-semibold transition ${
                        selected
                          ? form.isModifiable
                            ? "border-amber-500 bg-amber-50 text-amber-800 dark:bg-amber-500/15 dark:text-amber-300"
                            : "border-rose-500 bg-rose-50 text-rose-700 dark:bg-rose-500/10 dark:text-rose-300"
                          : "border-slate-200 text-slate-500 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800"
                      }`}
                    >
                      {label}
                    </button>
                  );
                })}
              </div>

              <div
                className={`mt-3 rounded-xl border p-3 transition ${
                  form.contraindications.length === 0
                    ? "border-slate-200/70 bg-slate-50/60 opacity-70 dark:border-slate-800 dark:bg-slate-800/30"
                    : form.isModifiable
                      ? "border-amber-300 bg-amber-50/70 dark:border-amber-800/70 dark:bg-amber-950/30"
                      : "border-slate-200 bg-white dark:border-slate-700 dark:bg-slate-950"
                }`}
              >
                <label
                  className={`flex items-start gap-2.5 text-sm ${
                    form.contraindications.length === 0 ? "cursor-not-allowed" : "cursor-pointer"
                  }`}
                >
                  <input
                    type="checkbox"
                    checked={Boolean(form.isModifiable && form.contraindications.length > 0)}
                    disabled={form.contraindications.length === 0}
                    onChange={(event) => updateField("isModifiable", event.target.checked)}
                    className="mt-0.5 h-4 w-4 shrink-0 rounded border-slate-300 text-amber-600 focus:ring-amber-500 disabled:opacity-50"
                  />
                  <span className="min-w-0">
                    <span className="flex flex-wrap items-center gap-2 font-semibold text-slate-800 dark:text-slate-100">
                      <span>Es modificable / ajustable</span>
                      {form.contraindications.length === 0 ? (
                        <span className="text-xs font-normal text-slate-400 dark:text-slate-500">
                          · Marca primero al menos una zona
                        </span>
                      ) : null}
                    </span>
                    <span className="mt-0.5 block text-xs text-slate-500 dark:text-slate-400">
                      Indica que el miembro sí puede realizarlo ajustando el peso o la técnica aunque tenga lesión en las zonas marcadas.
                    </span>
                  </span>
                </label>
              </div>
            </fieldset>
          </div>

          <fieldset className="mt-4">
            <legend className="text-xs font-semibold uppercase tracking-wide">Maquinas</legend>
            {availableMachines.length === 0 ? (
              <p className="mt-2 text-sm text-slate-500">
                No hay maquinas registradas. Un ejercicio de peso corporal no necesita ninguna.
              </p>
            ) : (
              <>
                <div className="mt-2 flex flex-wrap gap-2">
                  {availableMachines.map((machine) => (
                    <button
                      key={machine.id}
                      type="button"
                      onClick={() => toggleInList("machineIds", machine.id)}
                      className={`rounded-full border px-3 py-1 text-xs font-semibold transition ${
                        form.machineIds.includes(machine.id)
                          ? "border-sky-500 bg-sky-50 text-sky-700 dark:bg-sky-500/10 dark:text-sky-300"
                          : "border-slate-200 text-slate-500 hover:bg-slate-50 dark:border-slate-700 dark:hover:bg-slate-800"
                      }`}
                    >
                      {machine.name}
                      {machine.internalCode ? ` · ${machine.internalCode}` : ""}
                    </button>
                  ))}
                </div>
                {form.machineIds.length > 1 ? (
                  <p className="mt-2 text-xs text-slate-500">
                    La primera que selecciones queda como principal.
                  </p>
                ) : null}
              </>
            )}
          </fieldset>

          <div className="mt-4 grid gap-4 lg:grid-cols-2">
            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Instrucciones</span>
              <textarea
                value={form.instructions}
                onChange={(event) => updateField("instructions", event.target.value)}
                rows={4}
                maxLength={4000}
                placeholder="Como se ejecuta el movimiento, paso a paso."
                className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </label>
            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Errores comunes</span>
              <textarea
                value={form.commonMistakes}
                onChange={(event) => updateField("commonMistakes", event.target.value)}
                rows={4}
                maxLength={4000}
                placeholder="Que suele hacerse mal y como corregirlo."
                className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm dark:border-slate-700 dark:bg-slate-950"
              />
            </label>
          </div>

          <div className="mt-4 grid gap-4 lg:grid-cols-3">
            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">
                Imagen (opcional)
              </span>
              <input
                ref={imageInput}
                type="file"
                accept="image/jpeg,image/png,image/webp"
                className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm file:mr-3 file:rounded-lg file:border-0 file:bg-slate-100 file:px-3 file:py-1.5 file:text-xs file:font-semibold dark:border-slate-700 dark:bg-slate-950 dark:file:bg-slate-800"
              />
              <span className="mt-1 block text-xs text-slate-500">
                JPG, PNG o WebP. Las fotos del celular se reducen solas al guardar. Ideal:
                imagen cuadrada (se muestra completa, sin recortar).
              </span>
            </label>

            <label className="block">
              <span className="text-xs font-semibold uppercase tracking-wide">Animacion (opcional)</span>
              <input
                ref={animationInput}
                type="file"
                accept={ANIMATION_INPUT_TYPES.join(",")}
                className="mt-1.5 w-full rounded-xl border border-slate-200 bg-white px-3 py-2 text-sm file:mr-3 file:rounded-lg file:border-0 file:bg-slate-100 file:px-3 file:py-1.5 file:text-xs file:font-semibold dark:border-slate-700 dark:bg-slate-950 dark:file:bg-slate-800"
              />
              <span className="mt-1 block text-xs text-slate-500">
                GIF, MP4, WebM o MOV de hasta {ANIMATION_MAX_SECONDS} segundos. Los videos pesados se
                optimizan al guardar: tarda lo que dura el video, sin cambiar de pestana.
              </span>
            </label>

            <div className="space-y-3">
              <label className="flex items-center gap-2 text-sm">
                <input
                  type="checkbox"
                  checked={form.isCompound}
                  onChange={(event) => updateField("isCompound", event.target.checked)}
                  className="h-4 w-4 rounded border-slate-300"
                />
                <span className="font-semibold">Es un ejercicio compuesto</span>
              </label>

              <label className="block">
                <span className="text-xs font-semibold uppercase tracking-wide">
                  Ejercicio alternativo
                </span>
                <select
                  value={form.alternativeExerciseId}
                  onChange={(event) => updateField("alternativeExerciseId", event.target.value)}
                  className="mt-1.5 h-11 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950"
                >
                  <option value="">Sin alternativa</option>
                  {exercises
                    .filter((exercise) => exercise.id !== form.id)
                    .map((exercise) => (
                      <option key={exercise.id} value={exercise.id}>
                        {exercise.name}
                      </option>
                    ))}
                </select>
                <span className="mt-1 block text-xs text-slate-500">
                  Se sugiere cuando la maquina no esta disponible.
                </span>
              </label>
            </div>
          </div>

          {fileError ? (
            <p className="mt-4 rounded-xl bg-rose-50 px-3 py-2 text-sm text-rose-700 dark:bg-rose-500/10 dark:text-rose-300">
              {fileError}
            </p>
          ) : null}

          <div className="mt-5 flex flex-wrap gap-3">
            <button
              type="submit"
              disabled={saving}
              className="h-11 rounded-xl bg-emerald-500 px-5 text-sm font-bold text-white hover:bg-emerald-600 disabled:opacity-60"
            >
              {saving ? preparing || "Guardando..." : form.id ? "Guardar cambios" : "Crear ejercicio"}
            </button>
            {form.id ? (
              <button
                type="button"
                onClick={() => {
                  resetForm();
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
      ) : null}

      <div className="rounded-2xl border border-slate-200/80 bg-white p-5 dark:border-slate-800 dark:bg-slate-900">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div>
            <h2 className="text-lg font-bold">Biblioteca</h2>
            <p className="text-sm text-slate-500">
              {filtered.length} de {exercises.length} ejercicios
            </p>
          </div>
          <div className="flex flex-wrap gap-2">
            <input
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              placeholder="Buscar ejercicio"
              className="h-10 w-full rounded-xl border border-slate-200 bg-white px-3 text-sm dark:border-slate-700 dark:bg-slate-950 sm:w-48"
            />
            <select
              value={typeFilter}
              onChange={(event) => setTypeFilter(event.target.value)}
              className="h-10 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="Todos">Todo tipo</option>
              {["Fuerza", "Cardio", "Movilidad"].map((type) => (
                <option key={type}>{type}</option>
              ))}
            </select>
            <select
              value={levelFilter}
              onChange={(event) => setLevelFilter(event.target.value)}
              className="h-10 rounded-xl border border-slate-200 bg-white px-3 text-xs font-semibold dark:border-slate-700 dark:bg-slate-950"
            >
              <option value="Todos">Todo nivel</option>
              {["Principiante", "Intermedio", "Avanzado"].map((level) => (
                <option key={level}>{level}</option>
              ))}
            </select>
          </div>
        </div>

        <MuscleGroupFilter
          value={groupFilter}
          onChange={setGroupFilter}
          counts={groupCounts}
          allLabel="Todos"
          className="mt-4 border-t border-slate-200/80 pt-4 dark:border-slate-800"
        />

        {exercises.length === 0 ? (
          <p className="py-10 text-center text-sm text-slate-500">
            La biblioteca esta vacia. Crea el primer ejercicio: solo necesita nombre y grupo muscular;
            la imagen puedes subirla despues.
          </p>
        ) : filtered.length === 0 ? (
          <p className="py-10 text-center text-sm text-slate-500">
            Ningun ejercicio coincide con los filtros.
          </p>
        ) : (
          <div className="mt-5 grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
            {filtered.map((exercise) => {
              const view = cardMediaView(exercise, mediaView[exercise.id]);
              const chooseView = (next) =>
                setMediaView((current) => ({ ...current, [exercise.id]: next }));

              return (
                <article
                  key={exercise.id}
                  className="flex flex-col overflow-hidden rounded-2xl border border-slate-200 dark:border-slate-800"
                >
                  <div className="relative">
                    {view === "muscles" ? (
                      // Sin leyenda: los nombres de cada musculo no caben en la tarjeta, y el grupo ya
                      // esta escrito debajo del titulo.
                      <div className="flex h-48 items-center justify-center overflow-hidden bg-slate-100 p-2 dark:bg-slate-800">
                        <MuscleMap
                          primary={exercise.primaryMuscles}
                          secondary={exercise.secondaryMuscles}
                          showLegend={false}
                          className="w-full max-w-[190px]"
                        />
                      </div>
                    ) : (
                      <ExerciseMedia
                        url={view === "animation" ? exercise.animationUrl : exercise.imageUrl}
                        kind={view}
                        alt={exercise.name}
                        className="h-48 w-full bg-slate-100 object-contain dark:bg-slate-800"
                      />
                    )}
                    {exercise.imageUrl && hasMuscleMap(exercise) ? (
                      <button
                        type="button"
                        onClick={() => chooseView(view === "muscles" ? "image" : "muscles")}
                        className="absolute bottom-2 left-2 rounded-lg bg-slate-900/70 px-2.5 py-1 text-xs font-semibold text-white hover:bg-slate-900"
                      >
                        {view === "muscles" ? "Ver imagen" : "Ver musculos"}
                      </button>
                    ) : null}
                    {exercise.animationUrl ? (
                      <button
                        type="button"
                        // Volver de la animacion deja la vista por defecto: la foto, o el mapa si no hay.
                        onClick={() => chooseView(view === "animation" ? null : "animation")}
                        className="absolute bottom-2 right-2 rounded-lg bg-slate-900/70 px-2.5 py-1 text-xs font-semibold text-white hover:bg-slate-900"
                      >
                        {view !== "animation" ? "Ver animacion" : exercise.imageUrl ? "Ver imagen" : "Ver musculos"}
                      </button>
                    ) : null}
                    {!exercise.machineAvailable ? (
                      <span className="absolute left-2 top-2 rounded-full bg-rose-500 px-2.5 py-1 text-xs font-bold text-white">
                        Maquina no disponible
                      </span>
                    ) : null}
                    {!exercise.imageUrl ? (
                      // Los importados del catalogo entran sin foto. Se marca en lugar de disimularlo:
                      // es un pendiente del gimnasio, no un fallo de carga.
                      <span className="absolute right-2 top-2 rounded-full bg-amber-500 px-2.5 py-1 text-xs font-bold text-white">
                        Sin foto
                      </span>
                    ) : null}
                  </div>

                  <div className="flex flex-1 flex-col gap-3 p-4">
                    <div>
                      <h3 className="font-bold">{exercise.name}</h3>
                      <p className="text-xs text-slate-500">
                        {muscleGroupLabels[exercise.primaryMuscleGroup] || exercise.primaryMuscleGroup} ·{" "}
                        {exercise.type} · {exercise.minimumLevel}
                        {exercise.isCompound ? " · Compuesto" : ""}
                      </p>
                    </div>

                    {exercise.machines.length > 0 ? (
                      <ul className="space-y-1 text-xs text-slate-600 dark:text-slate-300">
                        {exercise.machines.map((machine) => (
                          <li key={machine.machineId} className="flex items-center gap-1.5">
                            <span className={machine.available ? "text-emerald-500" : "text-rose-500"}>
                              ●
                            </span>
                            <span className="font-semibold">{machine.name}</span>
                            {machine.internalCode ? <span className="font-mono">{machine.internalCode}</span> : null}
                            {machine.zone ? <span className="text-slate-400">· {machine.zone}</span> : null}
                          </li>
                        ))}
                      </ul>
                    ) : (
                      // No dice "peso corporal": un ejercicio importado del catalogo puede necesitar una
                      // maquina que este gimnasio no tiene registrada, y afirmar lo contrario seria falso.
                      <p className="text-xs text-slate-400">Sin maquina asociada</p>
                    )}

                    {exercise.contraindications?.length > 0 ? (
                      exercise.isModifiable ? (
                        <p className="rounded-lg bg-amber-50 px-2.5 py-1.5 text-xs font-medium text-amber-800 dark:bg-amber-950/40 dark:text-amber-200">
                          <span className="font-bold">Ajustable (peso/técnica):</span>{" "}
                          {exercise.contraindications.map(zoneLabel).join(", ")}
                        </p>
                      ) : (
                        <p className="rounded-lg bg-rose-50 px-2.5 py-1.5 text-xs font-medium text-rose-700 dark:bg-rose-950/40 dark:text-rose-300">
                          <span className="font-bold">Contraindicado:</span>{" "}
                          {exercise.contraindications.map(zoneLabel).join(", ")}
                        </p>
                      )
                    ) : null}

                    {!exercise.machineAvailable ? (
                      <p className="text-xs text-slate-500">
                        {exercise.alternativeExerciseName
                          ? `Alternativa: ${exercise.alternativeExerciseName}`
                          : "Sin alternativa definida: consultar con el entrenador."}
                      </p>
                    ) : null}

                    {canAuthorExercises ? (
                      <div className="mt-auto flex gap-2 pt-2">
                        <button
                          type="button"
                          onClick={() => editExercise(exercise)}
                          className="rounded-lg border border-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-600 hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
                        >
                          Editar
                        </button>
                        {canDeleteExercises ? (
                          <button
                            type="button"
                            onClick={() => setPendingDelete(exercise)}
                            className="rounded-lg border border-rose-200 px-2.5 py-1 text-xs font-semibold text-rose-600 hover:bg-rose-50 dark:border-rose-500/40 dark:text-rose-300 dark:hover:bg-rose-500/10"
                          >
                            Eliminar
                          </button>
                        ) : null}
                      </div>
                    ) : null}
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </div>

      {pendingDelete ? (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/50 p-4">
          <div className="w-full max-w-md rounded-lg border border-slate-200 bg-white p-6 dark:border-slate-700 dark:bg-slate-900">
            <h3 className="text-lg font-bold">Eliminar ejercicio</h3>
            <p className="mt-2 text-sm text-slate-500">
              "{pendingDelete.name}" saldra del buscador. No se borra: las rutinas que ya lo usan lo
              siguen mostrando, y puedes recuperarlo volviendo a crearlo con el mismo nombre.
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
                Eliminar
              </button>
            </div>
          </div>
        </div>
      ) : null}
    </section>
  );
}
