import { useState } from "react";
import { validateGymCode } from "../gymCodeApi.js";
import GymLogo from "./GymLogo.jsx";

const boxClass =
  "h-14 w-full rounded-xl border border-slate-200 bg-white text-center text-2xl font-bold tracking-[0.5em] text-slate-950 outline-none transition focus:border-emerald-500 focus:ring-4 focus:ring-emerald-500/10 dark:border-slate-700 dark:bg-slate-950 dark:text-white";

/**
 * Primer paso del ingreso del socio: el codigo de 4 digitos del gimnasio.
 *
 * No valida y entra de una: primero muestra el gimnasio encontrado y pide confirmarlo. Con 4
 * digitos hay 10.000 codigos y a medida que se llenen, un digito mal tecleado va a caer cada vez
 * mas seguido en un gimnasio real, no en un error. Ese paso de confirmacion es lo unico que separa
 * "me equivoque" de "entre al gimnasio de otra persona".
 */
export default function GymCodeGate({ onConfirmed, onShowStaffLogin }) {
  const [code, setCode] = useState("");
  const [found, setFound] = useState(null);
  const [error, setError] = useState("");
  const [isChecking, setIsChecking] = useState(false);

  async function submit(event) {
    event.preventDefault();

    if (code.length !== 4) {
      setError("El codigo son 4 numeros.");
      return;
    }

    setIsChecking(true);
    setError("");

    const result = await validateGymCode(code);
    setIsChecking(false);

    if (!result.ok) {
      setError(result.message);
      return;
    }

    if (!result.isValid) {
      setError("No encontramos ningun gimnasio con ese codigo.");
      return;
    }

    setFound({ gymName: result.gymName, city: result.city, logoUrl: result.logoUrl || "" });
  }

  if (found) {
    return (
      <div>
        <p className="text-xs font-bold uppercase tracking-[0.18em] text-emerald-600">Confirma tu gimnasio</p>
        <h2 className="mt-2 text-3xl font-bold tracking-tight">Es este tu gimnasio?</h2>

        <div className="mt-6 flex items-center gap-4 rounded-2xl border border-emerald-200 bg-emerald-50 p-5 dark:border-emerald-900 dark:bg-emerald-950/40">
          <GymLogo
            src={found.logoUrl}
            name={found.gymName}
            className="h-16 w-16 rounded-2xl"
            textClassName="text-lg font-black"
          />
          <div className="min-w-0">
            <p className="truncate text-lg font-bold text-emerald-900 dark:text-emerald-100">{found.gymName}</p>
            {found.city ? <p className="mt-0.5 text-sm text-emerald-700 dark:text-emerald-300">{found.city}</p> : null}
            <p className="mt-2 text-xs font-semibold uppercase tracking-widest text-emerald-600 dark:text-emerald-400">
              Codigo {code}
            </p>
          </div>
        </div>

        <button
          type="button"
          onClick={() => onConfirmed(code, found.gymName, found.logoUrl)}
          className="mt-6 h-12 w-full rounded-xl bg-emerald-500 text-sm font-bold text-white shadow-lg shadow-emerald-500/20 transition hover:-translate-y-0.5 hover:bg-emerald-600"
        >
          Si, continuar
        </button>
        <button
          type="button"
          onClick={() => {
            setFound(null);
            setCode("");
          }}
          className="mt-3 h-11 w-full rounded-xl border border-slate-200 text-sm font-semibold text-slate-600 transition hover:bg-slate-50 dark:border-slate-700 dark:text-slate-300 dark:hover:bg-slate-800"
        >
          No, cambiar codigo
        </button>
      </div>
    );
  }

  return (
    <div>
      <p className="text-xs font-bold uppercase tracking-[0.18em] text-emerald-600">Miembro</p>
      <h2 className="mt-2 text-3xl font-bold tracking-tight">Codigo de tu gimnasio</h2>
      <p className="mt-2 text-sm text-slate-500 dark:text-slate-400">
        Son los 4 numeros que tu gimnasio tiene publicados en recepcion.
      </p>

      <form onSubmit={submit} className="mt-7 space-y-5">
        <label className="block">
          <span className="text-sm font-semibold text-slate-700 dark:text-slate-300">Codigo</span>
          <input
            className={`mt-1.5 ${boxClass}`}
            value={code}
            onChange={(event) => {
              // Solo digitos y maximo 4: el campo no deja siquiera escribir algo que el backend
              // vaya a rechazar. inputMode="numeric" saca el teclado numerico en el telefono.
              setCode(event.target.value.replace(/\D/g, "").slice(0, 4));
              setError("");
            }}
            inputMode="numeric"
            autoComplete="off"
            placeholder="0000"
            aria-label="Codigo de 4 numeros del gimnasio"
            autoFocus
            required
          />
        </label>

        {error ? (
          <p role="alert" className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm font-medium text-rose-700 dark:border-rose-900 dark:bg-rose-950/40 dark:text-rose-200">
            {error}
          </p>
        ) : null}

        <button
          type="submit"
          disabled={isChecking || code.length !== 4}
          className="h-12 w-full rounded-xl bg-emerald-500 text-sm font-bold text-white shadow-lg shadow-emerald-500/20 transition hover:bg-emerald-600 disabled:cursor-not-allowed disabled:opacity-60"
        >
          {isChecking ? "Buscando..." : "Continuar"}
        </button>
      </form>

      <p className="mt-5 text-center text-sm text-slate-500 dark:text-slate-400">
        Trabajas en el gimnasio?{" "}
        <button type="button" onClick={onShowStaffLogin} className="font-bold text-emerald-600 hover:text-emerald-700">
          Entrar como admin
        </button>
      </p>
    </div>
  );
}
