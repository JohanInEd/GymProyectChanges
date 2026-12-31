// Reduce en el navegador las fotos y videos del ejercicio antes de subirlos.
//
// El servidor acepta 2 MB por imagen y 3 MB por animacion, y una foto de celular pesa de 3 a 8 MB y
// un video de 15 segundos de 20 a 30 MB: sin esto, el entrenador que fotografia la maquina recibe
// un error en lugar de una ficha. Se hace aqui y no en el servidor porque asi no viaja el archivo
// grande (los datos moviles del entrenador) y el backend no necesita ffmpeg ni un decodificador.
// Los limites del servidor no cambian: siguen siendo el control.

const IMAGE_MAX_SIDE = 1600;
// Por debajo de esto y con lados razonables la foto se sube tal cual: recodificarla solo perderia
// calidad. Por encima se reduce aunque quepa en los 2 MB, porque la descarga la pagan los socios.
const IMAGE_OPTIMIZE_ABOVE_BYTES = 1024 * 1024;
const IMAGE_ATTEMPTS = [
  { side: 1600, quality: 0.85 },
  { side: 1600, quality: 0.72 },
  { side: 1280, quality: 0.7 },
  { side: 1024, quality: 0.62 },
];

const VIDEO_MAX_SIDE = 720;
const VIDEO_MAX_BITRATE = 2_000_000;
const VIDEO_FPS = 30;
// El orden importa: VP9 da la mejor calidad por byte, MP4 es lo unico que graba Safari.
const RECORDER_TYPES = ["video/webm;codecs=vp9", "video/webm;codecs=vp8", "video/webm", "video/mp4"];

function baseName(fileName) {
  const dot = fileName.lastIndexOf(".");
  return (dot > 0 ? fileName.slice(0, dot) : fileName) || "ejercicio";
}

function canvasToBlob(canvas, type, quality) {
  return new Promise((resolve) => canvas.toBlob(resolve, type, quality));
}

async function decodeImage(file) {
  if (typeof createImageBitmap === "function") {
    try {
      // from-image aplica la orientacion EXIF: sin ella la foto vertical del celular sale acostada.
      return await createImageBitmap(file, { imageOrientation: "from-image" });
    } catch {
      // Cae al <img>, que algunos navegadores decodifican cuando createImageBitmap no.
    }
  }

  const url = URL.createObjectURL(file);
  try {
    const image = new Image();
    image.src = url;
    await image.decode();
    return image;
  } finally {
    URL.revokeObjectURL(url);
  }
}

/**
 * Devuelve una foto que cabe en `maxBytes`: la misma si ya es liviana, o reducida a 1600 px de lado
 * mayor y recodificada en WebP (JPEG donde el navegador no sabe escribir WebP). Si no se puede
 * decodificar (un HEIC en un navegador de escritorio) devuelve el original y decide la validacion.
 */
export async function optimizeImage(file, { maxBytes }) {
  let source;
  try {
    source = await decodeImage(file);
  } catch {
    return file;
  }

  const width = source.width;
  const height = source.height;
  if (file.size <= IMAGE_OPTIMIZE_ABOVE_BYTES && Math.max(width, height) <= IMAGE_MAX_SIDE) {
    source.close?.();
    return file;
  }

  const canvas = document.createElement("canvas");
  const context = canvas.getContext("2d");
  let best = null;

  try {
    for (const attempt of IMAGE_ATTEMPTS) {
      const scale = Math.min(1, attempt.side / Math.max(width, height));
      canvas.width = Math.max(1, Math.round(width * scale));
      canvas.height = Math.max(1, Math.round(height * scale));
      context.clearRect(0, 0, canvas.width, canvas.height);
      context.drawImage(source, 0, 0, canvas.width, canvas.height);

      let blob = await canvasToBlob(canvas, "image/webp", attempt.quality);
      if (!blob || blob.type !== "image/webp") {
        // Sin WebP, toBlob devuelve PNG, que pesaria mas que el original. JPEG no tiene
        // transparencia, asi que se pinta sobre blanco en lugar de dejar el fondo negro.
        context.globalCompositeOperation = "destination-over";
        context.fillStyle = "#ffffff";
        context.fillRect(0, 0, canvas.width, canvas.height);
        context.globalCompositeOperation = "source-over";
        blob = await canvasToBlob(canvas, "image/jpeg", attempt.quality);
      }

      if (blob && (!best || blob.size < best.size)) {
        best = blob;
      }
      if (best && best.size <= maxBytes) {
        break;
      }
    }
  } finally {
    source.close?.();
  }

  if (!best || best.size >= file.size) {
    return file;
  }

  const extension = best.type === "image/webp" ? "webp" : "jpg";
  return new File([best], `${baseName(file.name)}.${extension}`, { type: best.type });
}

const LOGO_MAX_SIDE = 512;
const LOGO_ATTEMPTS = [
  { side: 512, quality: 0.88 },
  { side: 512, quality: 0.76 },
  { side: 384, quality: 0.74 },
  { side: 256, quality: 0.7 },
];

/**
 * Optimiza un logo antes de subirlo (max. 512 px, conserva transparencia con WebP/PNG).
 * Si el archivo ya cabe en maxBytes y es compacto, se envia tal cual para no perder nitidez.
 */
export async function optimizeLogo(file, { maxBytes = 512 * 1024 } = {}) {
  let source;
  try {
    source = await decodeImage(file);
  } catch {
    return file;
  }

  const width = source.width;
  const height = source.height;
  if (file.size <= maxBytes && Math.max(width, height) <= LOGO_MAX_SIDE) {
    source.close?.();
    return file;
  }

  const canvas = document.createElement("canvas");
  const context = canvas.getContext("2d");
  let best = null;

  try {
    for (const attempt of LOGO_ATTEMPTS) {
      const scale = Math.min(1, attempt.side / Math.max(width, height));
      canvas.width = Math.max(1, Math.round(width * scale));
      canvas.height = Math.max(1, Math.round(height * scale));
      context.clearRect(0, 0, canvas.width, canvas.height);
      context.drawImage(source, 0, 0, canvas.width, canvas.height);

      let blob = await canvasToBlob(canvas, "image/webp", attempt.quality);
      if (!blob || blob.type !== "image/webp") {
        // Sin WebP, intentar PNG primero para mantener transparencia si cabe en el limite.
        const pngBlob = await canvasToBlob(canvas, "image/png");
        if (pngBlob && pngBlob.size <= maxBytes) {
          blob = pngBlob;
        } else {
          context.globalCompositeOperation = "destination-over";
          context.fillStyle = "#ffffff";
          context.fillRect(0, 0, canvas.width, canvas.height);
          context.globalCompositeOperation = "source-over";
          blob = await canvasToBlob(canvas, "image/jpeg", attempt.quality);
        }
      }

      if (blob && (!best || blob.size < best.size)) {
        best = blob;
      }
      if (best && best.size <= maxBytes) {
        break;
      }
    }
  } finally {
    source.close?.();
  }

  if (!best || (file.size <= maxBytes && best.size >= file.size)) {
    return file;
  }

  const extension = best.type === "image/webp" ? "webp" : best.type === "image/png" ? "png" : "jpg";
  return new File([best], `${baseName(file.name)}.${extension}`, { type: best.type });
}

function pickRecorderType() {
  if (typeof MediaRecorder === "undefined" || typeof MediaRecorder.isTypeSupported !== "function") {
    return null;
  }
  return RECORDER_TYPES.find((type) => MediaRecorder.isTypeSupported(type)) || null;
}

/** True si este navegador puede recodificar un video (MediaRecorder + captura de un canvas). */
export function canReencodeVideo() {
  return (
    typeof document !== "undefined" &&
    typeof HTMLCanvasElement !== "undefined" &&
    typeof HTMLCanvasElement.prototype.captureStream === "function" &&
    pickRecorderType() !== null
  );
}

function waitFor(element, event) {
  return new Promise((resolve, reject) => {
    element.addEventListener(event, resolve, { once: true });
    element.addEventListener("error", () => reject(new Error("No se pudo leer el video.")), { once: true });
  });
}

async function recordOnce(file, { maxSide, bitrate, knownDuration, onProgress }) {
  const mimeType = pickRecorderType();
  const url = URL.createObjectURL(file);
  const video = document.createElement("video");
  video.muted = true;
  video.playsInline = true;
  video.preload = "auto";
  video.src = url;

  let stream = null;
  try {
    await waitFor(video, "loadeddata");

    // Los WebM grabados por un navegador no declaran duracion (Infinity); entonces vale la medida
    // por quien llama, y sin ninguna de las dos solo se pierde el porcentaje.
    const duration = Number.isFinite(video.duration) ? video.duration : knownDuration || 0;
    const scale = Math.min(1, maxSide / Math.max(video.videoWidth, video.videoHeight));
    // Lados pares: los codificadores de video rechazan o recortan los impares.
    const width = Math.max(2, Math.round((video.videoWidth * scale) / 2) * 2);
    const height = Math.max(2, Math.round((video.videoHeight * scale) / 2) * 2);

    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    const context = canvas.getContext("2d");
    context.drawImage(video, 0, 0, width, height);

    // Solo la imagen: el canvas no lleva audio, y una animacion de ejercicio no lo necesita.
    stream = canvas.captureStream(VIDEO_FPS);
    const recorder = new MediaRecorder(stream, { mimeType, videoBitsPerSecond: bitrate });
    const chunks = [];
    recorder.ondataavailable = (event) => {
      if (event.data && event.data.size > 0) chunks.push(event.data);
    };
    const stopped = new Promise((resolve) => {
      recorder.onstop = resolve;
    });

    const scheduleFrame = (callback) =>
      typeof video.requestVideoFrameCallback === "function"
        ? video.requestVideoFrameCallback(callback)
        : requestAnimationFrame(callback);

    const drawFrame = () => {
      context.drawImage(video, 0, 0, width, height);
      if (duration > 0) onProgress?.(Math.min(1, video.currentTime / duration));
      if (!video.ended) scheduleFrame(drawFrame);
    };

    recorder.start(500);
    // Se graba en tiempo real: recodificar un video de 15 s tarda 15 s. Es el precio de no subir
    // 30 MB ni instalar un codificador en el navegador.
    const ended = waitFor(video, "ended");
    await video.play();
    scheduleFrame(drawFrame);

    // Respaldo por si "ended" no llega (algunos .mov sin duracion fiable).
    const safety = new Promise((resolve) => setTimeout(resolve, (duration || 30) * 1000 + 10_000));
    await Promise.race([ended, safety]);
    video.pause();
    recorder.stop();
    await stopped;

    onProgress?.(1);
    return new Blob(chunks, { type: mimeType.split(";")[0] });
  } finally {
    stream?.getTracks().forEach((track) => track.stop());
    video.removeAttribute("src");
    video.load();
    URL.revokeObjectURL(url);
  }
}

/**
 * Recodifica el video a 720 px de lado mayor, sin audio y con el bitrate que lo deja en `maxBytes`
 * para su duracion. Si el primer intento no cabe, se repite mas chico. Lanza si no lo logra.
 */
export async function reencodeVideo(file, { maxBytes, durationSeconds, onProgress }) {
  if (!canReencodeVideo()) {
    throw new Error("Este navegador no puede optimizar videos.");
  }

  // Margen del 20% para la cabecera del contenedor y para que el codificador se pase un poco.
  const seconds = Math.max(1, durationSeconds || 15);
  let bitrate = Math.min(VIDEO_MAX_BITRATE, Math.floor((maxBytes * 8 * 0.8) / seconds));
  const sides = [VIDEO_MAX_SIDE, 540, 400];

  for (const [index, maxSide] of sides.entries()) {
    const blob = await recordOnce(file, {
      maxSide,
      bitrate,
      knownDuration: durationSeconds,
      // El primer intento casi siempre basta; la barra se reparte como si fuera el unico.
      onProgress: (fraction) => onProgress?.(Math.min(0.99, (index + fraction) / (index + 1))),
    });

    if (blob.size > 0 && blob.size <= maxBytes) {
      onProgress?.(1);
      const extension = blob.type === "video/mp4" ? "mp4" : "webm";
      return new File([blob], `${baseName(file.name)}.${extension}`, { type: blob.type });
    }

    // El bitrate de MediaRecorder es una meta, no un tope: con mucho detalle o movimiento el
    // codificador se pasa. Se corrige por lo que se paso de verdad, y ademas se achica la imagen.
    if (blob.size > 0) {
      bitrate = Math.max(150_000, Math.floor(bitrate * ((maxBytes * 0.8) / blob.size)));
    } else {
      bitrate = Math.floor(bitrate * 0.5);
    }
  }

  throw new Error("No se pudo dejar el video por debajo del limite.");
}
