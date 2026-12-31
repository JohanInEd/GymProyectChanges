const API_BASE_URL = import.meta.env.VITE_API_BASE_URL || "";

export function resolveApiUrl(path) {
  if (!path) {
    return "";
  }
  if (/^https?:\/\//i.test(path) || path.startsWith("blob:") || path.startsWith("data:")) {
    return path;
  }
  return `${API_BASE_URL}${path.startsWith("/") ? path : `/${path}`}`;
}

let authToken = null;
let unauthorizedHandler = null;

export function setAuthToken(token) {
  authToken = token || null;
}

export function setUnauthorizedHandler(handler) {
  unauthorizedHandler = handler;
}

async function request(method, path, body) {
  const headers = {};
  if (body !== undefined) {
    headers["Content-Type"] = "application/json";
  }
  if (authToken) {
    headers.Authorization = `Bearer ${authToken}`;
  }

  let response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
    });
  } catch {
    return {
      ok: false,
      status: 0,
      message: "No se pudo conectar con el servidor. Intenta de nuevo.",
    };
  }

  return readResponse(response);
}

// Compartido por las peticiones JSON y las multipart: el manejo del 401 y de los cuerpos de error
// en texto plano es el mismo en las dos, y duplicarlo era la forma segura de que se separaran.
async function readResponse(response) {
  let data = null;
  const text = await response.text();
  if (text) {
    try {
      data = JSON.parse(text);
    } catch {
      data = text;
    }
  }

  if (response.status === 401) {
    // A 401 while we hold a token means an active session went invalid -> log out.
    // A 401 without a token is a failed login (or other anonymous call): surface the
    // server's own plain-string message ("Correo o contrasena incorrectos.") instead
    // of the misleading "session expired", and do not trigger the logout hook.
    if (authToken) {
      unauthorizedHandler?.();
      return { ok: false, status: 401, message: "Tu sesion expiro. Inicia sesion de nuevo." };
    }
    return {
      ok: false,
      status: 401,
      message: typeof data === "string" && data ? data : "Correo o contrasena incorrectos.",
    };
  }

  if (!response.ok) {
    // The API returns plain-string bodies for expected errors.
    return {
      ok: false,
      status: response.status,
      message: typeof data === "string" && data ? data : "Ocurrio un error. Intenta de nuevo.",
    };
  }

  return { ok: true, status: response.status, data };
}

// multipart/form-data, para los ejercicios: la imagen es obligatoria al crear, asi que viaja en la
// misma peticion que la ficha. Deliberadamente NO se pone Content-Type: el navegador tiene que
// escribirlo el mismo para incluir el "boundary", y ponerlo a mano rompe el cuerpo en silencio.
async function requestForm(method, path, formData) {
  const headers = {};
  if (authToken) {
    headers.Authorization = `Bearer ${authToken}`;
  }

  let response;
  try {
    response = await fetch(`${API_BASE_URL}${path}`, { method, headers, body: formData });
  } catch {
    return {
      ok: false,
      status: 0,
      message: "No se pudo conectar con el servidor. Intenta de nuevo.",
    };
  }

  return readResponse(response);
}

/**
 * Descarga un archivo protegido y devuelve un object URL para un <img> o un <video>.
 *
 * Existe porque el endpoint de multimedia esta autenticado y una etiqueta <img src> no manda la
 * cabecera Authorization. La alternativa era dejarlo anonimo, pero entonces cualquiera con el GUID
 * podria listar que ejercicios tiene un gimnasio. Quien llame a esto es responsable de liberar la
 * URL con URL.revokeObjectURL cuando el componente se desmonte.
 */
async function requestBlob(path) {
  const headers = {};
  if (authToken) {
    headers.Authorization = `Bearer ${authToken}`;
  }

  try {
    const response = await fetch(`${API_BASE_URL}${path}`, { headers });
    if (!response.ok) {
      return { ok: false, status: response.status, message: "No se pudo cargar el archivo." };
    }

    const blob = await response.blob();
    // El tipo lo dice el servidor, no la URL: la ruta de la animacion es la misma para un GIF y
    // para un MP4, y quien la pinta necesita saber si va en un <img> o en un <video>.
    return {
      ok: true,
      status: response.status,
      url: URL.createObjectURL(blob),
      contentType: blob.type || "",
    };
  } catch {
    return { ok: false, status: 0, message: "No se pudo cargar el archivo." };
  }
}

export const api = {
  get: (path) => request("GET", path),
  post: (path, body) => request("POST", path, body),
  put: (path, body) => request("PUT", path, body),
  delete: (path) => request("DELETE", path),
  postForm: (path, formData) => requestForm("POST", path, formData),
  putForm: (path, formData) => requestForm("PUT", path, formData),
  blob: (path) => requestBlob(path),
};
