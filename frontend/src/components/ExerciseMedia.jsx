import { useEffect, useState } from "react";
import { exercisesApi } from "../gymApi.js";

/**
 * Muestra la imagen o la animacion de un ejercicio.
 *
 * No es un <img src> normal: el endpoint de multimedia esta autenticado y una etiqueta img no manda
 * la cabecera Authorization, asi que el archivo se descarga con el token y se pinta desde un object
 * URL. Ese URL se libera al desmontar; sin eso, recorrer una biblioteca grande deja en memoria un
 * blob por cada imagen vista.
 *
 * Sigue el respaldo de HU-10: mientras carga se ve un marco y no un hueco, y si falla aparece
 * "Reintentar" en lugar de un icono roto.
 */
// En una cuenta demo el archivo nunca subio a ningun sitio: vive como `blob:` en esta pestana (ver
// saveDemoExercise en App.jsx). No hay nada que descargar ni token que mandar.
const isLocalMedia = (url) => url.startsWith("blob:") || url.startsWith("data:");

export default function ExerciseMedia({
  url,
  alt,
  kind = "image",
  className = "",
  emptyLabel = null,
}) {
  const [file, setFile] = useState(null);
  const [state, setState] = useState("loading");
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (!url) {
      setState("empty");
      setFile(null);
      return undefined;
    }

    let active = true;
    let created = null;
    setState("loading");

    if (isLocalMedia(url)) {
      // Se lee el propio blob solo para saber su tipo, que es lo que decide <img> o <video>. El URL
      // se usa tal cual y 🔴 **no se revoca al desmontar**: es del ejercicio en memoria, no de este
      // componente. Liberarlo aqui dejaria la tarjeta en blanco para siempre al volver a la pestana.
      fetch(url)
        .then((response) => response.blob())
        .then((blob) => {
          if (!active) return;
          setFile({ url, contentType: blob.type });
          setState("ready");
        })
        .catch(() => {
          if (active) setState("error");
        });

      return () => {
        active = false;
      };
    }

    exercisesApi.media(url).then((result) => {
      if (!active) {
        // El componente se desmonto (o cambio el archivo) mientras bajaba: hay que liberar el URL
        // igual, o queda un blob huerfano en memoria.
        if (result.ok) URL.revokeObjectURL(result.url);
        return;
      }

      if (result.ok) {
        created = result.url;
        setFile({ url: result.url, contentType: result.contentType });
        setState("ready");
      } else {
        setState("error");
      }
    });

    return () => {
      active = false;
      if (created) URL.revokeObjectURL(created);
    };
  }, [url, attempt]);

  if (state === "empty") {
    // emptyLabel existe para los recuadros pequenos (la miniatura de una rutina): "Sin imagen" no
    // cabe en 48 pixeles y se desbordaria fuera del marco.
    return (
      <div
        title={alt}
        className={`flex items-center justify-center overflow-hidden bg-slate-100 px-1 text-center text-xs text-slate-400 dark:bg-slate-800 dark:text-slate-500 ${className}`}
      >
        {emptyLabel ?? `Sin ${kind === "animation" ? "animacion" : "imagen"}`}
      </div>
    );
  }

  if (state === "error") {
    return (
      <div
        className={`flex flex-col items-center justify-center gap-2 bg-slate-100 p-3 text-center dark:bg-slate-800 ${className}`}
      >
        <span className="text-xs text-slate-500 dark:text-slate-400">No se pudo cargar</span>
        <button
          type="button"
          onClick={() => setAttempt((current) => current + 1)}
          className="rounded-lg border border-slate-300 px-2 py-1 text-xs font-semibold text-slate-600 hover:bg-white dark:border-slate-600 dark:text-slate-300 dark:hover:bg-slate-700"
        >
          Reintentar
        </button>
      </div>
    );
  }

  if (state === "loading" || !file) {
    return (
      <div
        className={`animate-pulse bg-slate-200 dark:bg-slate-700 ${className}`}
        aria-label={`Cargando ${alt}`}
      />
    );
  }

  // Un GIF va en un <img>; un MP4 o un WebM necesitan un <video>. La ruta es la misma para los tres,
  // asi que la decision se toma con el tipo que informo el servidor.
  if (file.contentType.startsWith("video/")) {
    return (
      <video src={file.url} className={className} autoPlay loop muted playsInline aria-label={alt} />
    );
  }

  return <img src={file.url} alt={alt} className={className} />;
}
