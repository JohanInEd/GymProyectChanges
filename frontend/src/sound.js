/**
 * El aviso sonoro de la pantalla de entrenamiento.
 *
 * El tono se **sintetiza** con la Web Audio API en lugar de reproducir un archivo. Un mp3 seria mas
 * facil de cambiar, pero significaria meter un binario en el repo, una peticion mas en un telefono
 * con la red del gimnasio, y un archivo que hay que servir para que suene un pitido de dos decimas.
 * Treinta lineas de osciladores no dependen de nada y funcionan sin conexion.
 *
 * El socio puede silenciarlo, y la preferencia se recuerda: un pitido inesperado en una sala llena
 * es justo el motivo por el que alguien deja el movil en el bolsillo y no vuelve a usar la pantalla.
 */

const storageKey = "gymassist-workout-sound";

// Un solo AudioContext para toda la sesion. Crear uno por pitido agota el limite del navegador
// (Chrome corta sobre los seis) y deja la pantalla muda a mitad del entrenamiento.
let context = null;

export function isSoundEnabled() {
  try {
    return localStorage.getItem(storageKey) !== "off";
  } catch {
    // Navegacion privada o almacenamiento bloqueado: mejor que suene a que se quede mudo sin motivo.
    return true;
  }
}

export function setSoundEnabled(enabled) {
  try {
    localStorage.setItem(storageKey, enabled ? "on" : "off");
  } catch {
    // Se pierde la preferencia al recargar, pero el sonido de esta sesion ya cambio.
  }
}

function ensureContext() {
  const AudioContextCtor = window.AudioContext || window.webkitAudioContext;

  if (!AudioContextCtor) {
    return null;
  }

  if (!context) {
    context = new AudioContextCtor();
  }

  // iOS entrega el contexto "suspended" hasta que un gesto del usuario lo despierta. Esto se llama
  // desde el onClick de una serie, que es justo ese gesto, asi que aqui el resume() si prende.
  if (context.state === "suspended") {
    context.resume();
  }

  return context;
}

/**
 * Dos notas cortas que suben (La5 -> Mi6): "hecho", no "error".
 *
 * Corto a proposito — 0,25 s en total. Un sonido de celebracion largo se vuelve insoportable a la
 * cuarta vez, y en una rutina normal esto suena entre cuatro y ocho veces.
 */
export function playExerciseDoneChime() {
  if (!isSoundEnabled()) {
    return;
  }

  const audio = ensureContext();

  if (!audio) {
    return;
  }

  const startedAt = audio.currentTime;

  [
    [880, 0],
    [1318.51, 0.09],
  ].forEach(([frequency, offset]) => {
    const oscillator = audio.createOscillator();
    const gain = audio.createGain();

    oscillator.type = "sine";
    oscillator.frequency.value = frequency;

    const at = startedAt + offset;

    // La envolvente no es adorno: arrancar y cortar una onda de golpe produce un "clic" audible,
    // porque la senal salta de cero a su amplitud en una sola muestra.
    gain.gain.setValueAtTime(0, at);
    gain.gain.linearRampToValueAtTime(0.18, at + 0.012);
    gain.gain.exponentialRampToValueAtTime(0.0001, at + 0.16);

    oscillator.connect(gain).connect(audio.destination);
    oscillator.start(at);
    oscillator.stop(at + 0.18);
  });
}
