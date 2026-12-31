const sessionStorageKey = "gymflow-session";

export function loadSession() {
  try {
    const stored = JSON.parse(localStorage.getItem(sessionStorageKey) || "null");
    return stored && stored.token && stored.user ? stored : null;
  } catch {
    return null;
  }
}

export function saveSession(token, user) {
  localStorage.setItem(sessionStorageKey, JSON.stringify({ token, user }));
}

export function clearSession() {
  localStorage.removeItem(sessionStorageKey);
}

// El gimnasio que el socio ya confirmo una vez. Se recuerda aparte de la sesion y sobrevive al
// cierre de sesion a proposito: el codigo identifica al gimnasio, no a la persona, y volver a
// pedirlo cada vez que alguien entra desde su telefono es friccion pura. "Cambiar gimnasio" en la
// pantalla de ingreso lo borra.
const clientGymStorageKey = "gymassist-client-gym";

export function loadClientGym() {
  try {
    const stored = JSON.parse(localStorage.getItem(clientGymStorageKey) || "null");
    return stored && stored.code ? stored : null;
  } catch {
    return null;
  }
}

export function saveClientGym(code, name, logoUrl = "") {
  localStorage.setItem(clientGymStorageKey, JSON.stringify({ code, name, logoUrl: logoUrl || "" }));
}

export function clearClientGym() {
  localStorage.removeItem(clientGymStorageKey);
}
