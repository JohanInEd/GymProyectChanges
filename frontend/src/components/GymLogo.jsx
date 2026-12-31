import { useEffect, useState } from "react";

function initialsOf(name) {
  const parts = String(name || "")
    .trim()
    .split(/\s+/)
    .filter(Boolean);
  if (parts.length === 0) {
    return "GA";
  }
  return parts
    .slice(0, 2)
    .map((part) => part[0])
    .join("")
    .toUpperCase();
}

/**
 * Muestra el logo del gimnasio con respaldo a iniciales si no tiene logo o falla la carga,
 * evitando mostrar nunca un icono de imagen rota.
 */
export default function GymLogo({
  src,
  name,
  className = "h-12 w-12 rounded-xl",
  textClassName = "text-sm font-black",
}) {
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    setFailed(false);
  }, [src]);

  if (src && !failed) {
    return (
      <div
        className={`flex shrink-0 items-center justify-center overflow-hidden border border-slate-200/80 bg-white p-1 dark:border-slate-700 dark:bg-slate-900 ${className}`}
      >
        <img
          src={src}
          alt={name ? `Logo de ${name}` : "Logo del gimnasio"}
          className="h-full w-full object-contain"
          loading="lazy"
          decoding="async"
          onError={() => setFailed(true)}
        />
      </div>
    );
  }

  return (
    <div
      aria-hidden="true"
      className={`flex shrink-0 items-center justify-center bg-emerald-100 text-emerald-700 dark:bg-emerald-950 dark:text-emerald-300 ${textClassName} ${className}`}
    >
      {initialsOf(name)}
    </div>
  );
}
