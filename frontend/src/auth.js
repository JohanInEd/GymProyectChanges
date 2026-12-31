// "machines", "exercises" y "routines" solo abren la pestana. Quien puede *escribir* lo decide el
// backend con sus propias politicas (GymAdmin para las maquinas y para repartir clientes entre
// entrenadores, TrainingAuthor para los ejercicios y las rutinas), segun la matriz 2.2 de la
// especificacion: el entrenador crea y edita ejercicios pero no los borra, y las maquinas solo las toca
// el propietario o un administrador. Esta lista es navegacion, no seguridad.
export const roleConfig = {
  owner: {
    label: "Propietario",
    description: "Acceso completo, usuarios, finanzas y configuracion.",
    permissions: ["finance", "clients", "checkin", "membership", "progress", "classes", "inventory", "operations", "machines", "exercises", "routines", "setup", "users"],
  },
  admin: {
    label: "Administrador",
    description: "Gestion operativa, financiera, comercial y seguimiento de miembros.",
    permissions: ["finance", "clients", "checkin", "membership", "progress", "classes", "inventory", "operations", "machines", "exercises", "routines", "setup"],
  },
  reception: {
    label: "Recepcion",
    description: "Miembros, mensualidades, reservas, inventario y control de acceso.",
    permissions: ["clients", "checkin", "membership", "classes", "inventory", "machines"],
  },
  trainer: {
    label: "Entrenador",
    description: "Consulta de miembros, progreso corporal, clases, ejercicios y rutinas.",
    permissions: ["clients", "progress", "classes", "machines", "exercises", "routines"],
  },
};

/** Escribir el inventario de maquinas. Coincide con la politica GymAdmin del backend. */
export function canManageMachines(user) {
  return Boolean(user?.active && (user.role === "owner" || user.role === "admin"));
}

/** Crear y editar ejercicios: propietario, administrador y entrenador (TrainingAuthor). */
export function canAuthorExercises(user) {
  return Boolean(
    user?.active && (user.role === "owner" || user.role === "admin" || user.role === "trainer"),
  );
}

/**
 * Asignar rutinas: los mismos tres que escriben la biblioteca (TrainingAuthor). Quien puede definir un
 * ejercicio es quien puede prescribirlo.
 */
export const canAssignRoutines = canAuthorExercises;

/**
 * Repartir socios entre entrenadores: solo propietario y administrador (GymAdmin en el backend). El
 * entrenador ve la reparticion pero no la cambia — asignarse clientes a si mismo es una decision de
 * administracion.
 */
export const canAssignTrainers = canManageMachines;

export function hasPermission(user, permission) {
  return Boolean(user?.active && roleConfig[user.role]?.permissions.includes(permission));
}

export function getRoleLabel(role) {
  return roleConfig[role]?.label || role;
}
