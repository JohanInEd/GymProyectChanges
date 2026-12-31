/**
 * Iconos de linea para la app del socio, con el mismo trazo que el boton de sol/luna de la cabecera.
 *
 * Sustituyen a los emoji y simbolos sueltos (🔊, ⚠, ✓, ▶) que cada sistema pintaba distinto: en
 * Windows el altavoz salia en color y a otro tamano, y el ✓ dependia de la fuente. Todos heredan el
 * color del texto (`currentColor`) y van con `aria-hidden`: el boton o la etiqueta de al lado ya dicen
 * lo que significan.
 */

function Icon({ className = "h-4 w-4", strokeWidth = 2, children }) {
  return (
    <svg
      viewBox="0 0 24 24"
      className={className}
      fill="none"
      stroke="currentColor"
      strokeWidth={strokeWidth}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
    >
      {children}
    </svg>
  );
}

export function CheckIcon({ className, strokeWidth = 3 }) {
  return (
    <Icon className={className} strokeWidth={strokeWidth}>
      <path d="M5 12.5l4.5 4.5L19 7.5" />
    </Icon>
  );
}

export function AlertIcon({ className }) {
  return (
    <Icon className={className}>
      <path d="M12 3.5L2.5 20h19L12 3.5Z" />
      <path d="M12 10v4.5M12 17.5h.01" />
    </Icon>
  );
}

export function SpeakerIcon({ muted = false, className }) {
  return (
    <Icon className={className}>
      <path d="M4 9.5h3.5L12 5.5v13l-4.5-4H4z" />
      {muted ? (
        <path d="M16 9.5l5 5M21 9.5l-5 5" />
      ) : (
        <path d="M15.5 9a4.5 4.5 0 0 1 0 6M18.5 6.5a8 8 0 0 1 0 11" />
      )}
    </Icon>
  );
}

export function PlayIcon({ className }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill="currentColor" aria-hidden="true">
      <path d="M8 5.5v13l10.5-6.5z" />
    </svg>
  );
}

export function PauseIcon({ className }) {
  return (
    <svg viewBox="0 0 24 24" className={className} fill="currentColor" aria-hidden="true">
      <rect x="6.5" y="5.5" width="4" height="13" rx="1" />
      <rect x="13.5" y="5.5" width="4" height="13" rx="1" />
    </svg>
  );
}
