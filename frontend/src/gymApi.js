import { api } from "./apiClient.js";

export const membersApi = {
  list: () => api.get("/api/members"),
  create: (payload) => api.post("/api/members", payload),
  update: (id, payload) => api.put(`/api/members/${id}`, payload),
  remove: (id) => api.delete(`/api/members/${id}`),
  updateMembership: (id, payload) => api.put(`/api/members/${id}/membership`, payload),
  toggleSuspend: (id) => api.post(`/api/members/${id}/suspend`),
  // En lote porque la pantalla marca N miembros y pulsa Asignar una vez. trainerId null = Quitar.
  assignTrainer: (trainerId, memberIds) => api.post("/api/members/trainer", { trainerId, memberIds }),
  // Habilita (o reestablece) la entrada del socio a la app. Es idempotente: llamarlo de nuevo le
  // cambia la contrasena, que hoy es la unica via para el socio que la olvido — los correos de
  // recuperacion todavia no se entregan.
  grantAccess: (id, password) => api.post(`/api/members/${id}/access`, { password }),
};

export const plansApi = {
  list: () => api.get("/api/plans"),
  save: (payload) => api.post("/api/plans", payload),
  remove: (id) => api.delete(`/api/plans/${id}`),
};

export const financeApi = {
  summary: () => api.get("/api/finance/summary"),
  // paymentId / expenseId los genera el cliente y se repiten en los reintentos: el servidor devuelve
  // el registro ya guardado en vez de cobrar o gastar dos veces.
  registerPayment: (payload) => api.post("/api/finance/payments", payload),
  registerExpense: (payload) => api.post("/api/finance/expenses", payload),
  // Una cuenta por cobrar pasa a pagada (sin renovar). Anular conserva la fila pero la saca de los totales.
  collectReceivable: (id, payload) => api.post(`/api/finance/payments/${id}/collect`, payload),
  voidPayment: (id) => api.delete(`/api/finance/payments/${id}`),
  voidExpense: (id) => api.delete(`/api/finance/expenses/${id}`),
};

export const inventoryApi = {
  list: () => api.get("/api/products"),
  save: (payload) => api.post("/api/products", payload),
  // Los botones + y - mandan una diferencia, que el servidor aplica sobre el stock real del momento;
  // escribir una cantidad la fija (conteo fisico).
  updateStock: (id, stock) => api.put(`/api/products/${id}/stock`, { stock }),
  adjustStock: (id, delta) => api.put(`/api/products/${id}/stock`, { delta }),
  remove: (id) => api.delete(`/api/products/${id}`),
};

export const classesApi = {
  listTemplates: () => api.get("/api/classes/templates"),
  saveTemplate: (payload) => api.post("/api/classes/templates", payload),
  removeTemplate: (id) => api.delete(`/api/classes/templates/${id}`),
  list: () => api.get("/api/classes"),
  create: (payload) => api.post("/api/classes", payload),
  remove: (id) => api.delete(`/api/classes/${id}`),
  reserve: (payload) => api.post("/api/classes/reservations", payload),
  cancelReservation: (id) => api.post(`/api/classes/reservations/${id}/cancel`),
};

export const progressApi = {
  all: () => api.get("/api/progress"),
  addRecord: (payload) => api.post("/api/progress/records", payload),
  addGoal: (payload) => api.post("/api/progress/goals", payload),
  toggleGoal: (id) => api.post(`/api/progress/goals/${id}/toggle`),
  addNote: (payload) => api.post("/api/progress/notes", payload),
};

export const operationsApi = {
  all: () => api.get("/api/operations"),
  saveBudget: (payload) => api.put("/api/operations/budgets", payload),
  saveEquipment: (payload) => api.post("/api/operations/equipment", payload),
  updateEquipmentStatus: (id, status) => api.put(`/api/operations/equipment/${id}/status`, { status }),
  removeEquipment: (id) => api.delete(`/api/operations/equipment/${id}`),
  createShift: (payload) => api.post("/api/operations/shifts", payload),
  removeShift: (id) => api.delete(`/api/operations/shifts/${id}`),
};

// Las maquinas son las mismas filas que operationsApi.saveEquipment escribe: una sola tabla, dos
// pantallas. Este endpoint es el que trae el codigo interno, la zona y las unidades, y el que
// cualquier rol puede leer (Operaciones devuelve tambien presupuestos y nomina).
export const machinesApi = {
  list: (params = {}) => api.get(`/api/machines${toQuery(params)}`),
  get: (id) => api.get(`/api/machines/${id}`),
  zones: () => api.get("/api/machines/zones"),
  save: (payload) => api.post("/api/machines", payload),
  updateStatus: (id, status) => api.put(`/api/machines/${id}/status`, { status }),
  remove: (id) => api.delete(`/api/machines/${id}`),
};

export const exercisesApi = {
  list: (params = {}) => api.get(`/api/exercises${toQuery(params)}`),
  get: (id) => api.get(`/api/exercises/${id}`),
  options: () => api.get("/api/exercises/options"),
  // El catalogo sugerido: fichas que existen en cualquier gimnasio, para no empezar en cero. Se
  // copian a la biblioteca del gimnasio y entran sin foto (ver ExercisePresets en el backend).
  presets: () => api.get("/api/exercises/presets"),
  importPresets: (keys) => api.post("/api/exercises/presets/import", { keys }),
  // multipart: la imagen es obligatoria al crear y viaja con la ficha.
  create: (formData) => api.postForm("/api/exercises", formData),
  update: (id, formData) => api.putForm(`/api/exercises/${id}`, formData),
  uploadMedia: (id, formData) => api.postForm(`/api/exercises/${id}/media`, formData),
  remove: (id) => api.delete(`/api/exercises/${id}`),
  // El archivo va autenticado, asi que se descarga y se convierte en object URL.
  media: (url) => api.blob(url),
};

// Las rutinas que el entrenador asigna. Se mandan los dias marcados en el calendario; las fechas de
// inicio y fin las deduce el servidor del primero y el ultimo, que es la unica forma de que "hoy"
// signifique hoy de verdad.
export const routinesApi = {
  list: (params = {}) => api.get(`/api/routines${toQuery(params)}`),
  create: (payload) => api.post("/api/routines", payload),
  remove: (id) => api.delete(`/api/routines/${id}`),
  // Lo prescrito contra lo cumplido. `trainerId` filtra aqui por el entrenador **del socio**, no por
  // quien firmo la rutina como en `list` — ver RoutinesController.Adherence.
  adherence: (params = {}) => api.get(`/api/routines/adherence${toQuery(params)}`),
  // Lo que el socio hizo serie por serie (peso, repeticiones, esfuerzo, dolor) y su progresion por
  // ejercicio. El entrenador solo recibe el de sus socios asignados.
  log: (memberId, days = 30) => api.get(`/api/routines/log${toQuery({ memberId, days })}`),
};

// La evaluacion del socio y lo que marco de su dieta. Solo propietario, administrador y su entrenador, y
// solo si el socio dio su consentimiento en la app (si no, vuelve vacio).
export const assessmentsApi = {
  list: (memberId) => api.get(`/api/members/${memberId}/assessments`),
  create: (memberId, payload) => api.post(`/api/members/${memberId}/assessments`, payload),
  meals: (memberId, days = 30) => api.get(`/api/members/${memberId}/meals?days=${days}`),
};

// Los planes de alimentacion, con el mismo calendario de dias que las rutinas.
export const mealPlansApi = {
  list: (params = {}) => api.get(`/api/meal-plans${toQuery(params)}`),
  create: (payload) => api.post("/api/meal-plans", payload),
  remove: (id) => api.delete(`/api/meal-plans/${id}`),
};

function toQuery(params) {
  const entries = Object.entries(params).filter(
    ([, value]) => value !== undefined && value !== null && value !== "",
  );

  return entries.length === 0 ? "" : `?${new URLSearchParams(entries).toString()}`;
}

export const staffApi = {
  list: () => api.get("/api/staff"),
  create: (payload) => api.post("/api/staff", payload),
  toggle: (id) => api.post(`/api/staff/${id}/toggle`),
};

export const gymProfileApi = {
  get: () => api.get("/api/gym"),
  update: (payload) => api.put("/api/gym", payload),
  uploadLogo: (file) => {
    const formData = new FormData();
    formData.append("file", file);
    return api.putForm("/api/gym/logo", formData);
  },
  deleteLogo: () => api.delete("/api/gym/logo"),
};

// The gym's own SaaS subscription and invoices (read-only; the platform issues them).
export const billingApi = {
  get: () => api.get("/api/billing"),
};

export const checkInApi = {
  recent: (take = 25) => api.get(`/api/check-ins/recent?take=${take}`),
  checkIn: (memberId) => api.post("/api/check-ins", { memberId }),
  checkOut: (memberId) => api.post("/api/check-ins/check-out", { memberId }),
};
