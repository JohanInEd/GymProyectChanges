import { api, resolveApiUrl } from "./apiClient.js";

/**
 * Valida el codigo de 4 digitos del gimnasio antes de que el socio inicie sesion.
 * Devuelve el nombre del gimnasio para que lo confirme: con codigos tan cortos, un digito mal
 * tecleado cae facilmente en otro gimnasio que si existe, y sin ese "?es este tu gimnasio?" el
 * socio no tendria como darse cuenta.
 */
export async function validateGymCode(code) {
  const result = await api.get(`/api/gym-codes/${encodeURIComponent(code)}`);
  if (!result.ok) {
    return { ok: false, message: result.message };
  }

  return {
    ok: true,
    isValid: Boolean(result.data?.isValid),
    gymName: result.data?.gymName || "",
    city: result.data?.city || "",
    logoUrl: result.data?.logoUrl ? resolveApiUrl(result.data.logoUrl) : "",
  };
}
