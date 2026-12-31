// Las iniciales de una persona en un cuadro de color, tal como se ven en la tabla de miembros.
//
// Existe como componente y no copiado en cada pantalla por la misma razon que membershipStatus.js:
// eran seis bloques de markup equivalentes (tres de ellos ya con un gris plano distinto al de la
// tabla) que se separan en cuanto alguien retoca uno. El color no es decorativo: sale del estado de
// la mensualidad, asi que la misma persona se ve del mismo color en Miembros, Check-in, Clases y
// Rutinas, y un vencido se reconoce sin leer la fila.
//
// Va `aria-hidden` a proposito: en todos los sitios donde se usa, el nombre completo esta al lado,
// asi que un lector de pantalla solo repetiria las iniciales.

import { getMembershipStatusStyle } from "../membershipStatus";

// Primeras letras de los dos primeros nombres. Se filtran los vacios porque un nombre con doble
// espacio ("Ana  Silva") dejaba un hueco en las iniciales.
export function memberInitials(fullName) {
  return (fullName || "")
    .split(" ")
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0])
    .join("")
    .toUpperCase();
}

// El cuadro en si. `toneClass` es el par fondo/texto; quien lo llama decide que significa el color.
export function PersonAvatar({ name, toneClass, className = "h-9 w-9 rounded-xl text-xs" }) {
  return (
    <span
      aria-hidden="true"
      className={`flex shrink-0 items-center justify-center font-bold ${className} ${toneClass}`}
    >
      {memberInitials(name)}
    </span>
  );
}

// Para un miembro del gimnasio: el color lo decide su mensualidad. `tailwindClass` es el respaldo
// que ya manda el backend para un estado que aun no este en el mapa.
export default function MemberAvatar({ member, className }) {
  const style = getMembershipStatusStyle(member?.status, member?.tailwindClass);

  return <PersonAvatar name={member?.fullName} toneClass={style.avatar} className={className} />;
}
