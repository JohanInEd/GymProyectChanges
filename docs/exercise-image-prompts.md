# Prompts para las imágenes del catálogo

Un prompt por cada uno de los 30 ejercicios que se agregaron al catálogo el 31 de octubre de 2026. El
estilo copia la imagen de referencia del peso muerto: lámina anatómica en lápiz, figura gris, músculos
trabajados en rojo anaranjado, dos posiciones lado a lado y leyenda abajo a la izquierda.

## Cómo usarlos

1. **Adjunta la imagen de referencia** junto con el prompt cuando el generador lo permita (ChatGPT y
   Gemini aceptan imágenes; en Midjourney úsala como `--sref`). Es lo que más ayuda a que las 30
   salgan con el mismo estilo y la misma modelo.
2. **Genera primero 2 o 3 y revísalas** antes de hacer el resto. Si el estilo es el correcto, usa la
   mejor como referencia para las siguientes.
3. **Revisa cada imagen** antes de subirla:
   - la postura coincide con las instrucciones de la ficha (un entrenador debería verlas);
   - los músculos pintados son los de la leyenda y ninguno más;
   - manos con cinco dedos, máquina que tiene sentido, equipo completo;
   - la leyenda está bien escrita, con tildes. Los generadores fallan seguido con el texto: si sale
     mal, vuelve a generar o corrígela en un editor.
4. **Guárdala como `<clave>.webp`** (por ejemplo `sentadilla-goblet.webp`), 1536 x 1024. La clave es
   la del catálogo y es lo que servirá para ligar la imagen a todas las copias del ejercicio. La app
   la comprime al subirla, pero conviene que no pase de 2 MB.

**Colores:** principal #E5482F (el de la referencia). Los secundarios van en salmón claro
(#F4A28C), igual que en el mapa de músculos de la app, que pinta el secundario más suave. Si
prefieres un solo color como en la referencia, borra la frase "Secondary muscles…" y cambia
"light salmon square" por "solid red-orange square" en la leyenda.

**Sin leyenda:** si el texto da muchos problemas, cambia el párrafo "Legend…" por `No text anywhere
in the image.` La app ya muestra el nombre de cada músculo debajo del mapa.

**Antes de usarlas en el producto:**
- revisa que los términos del generador permitan uso comercial de las imágenes;
- las máquinas son genéricas, así que la foto real de la máquina del gimnasio sigue siendo mejor
  cuando la tengan.

## Índice

| # | Ejercicio | Clave | Músculos resaltados |
|---|---|---|---|
| 1 | Press de pecho en máquina | `press-pecho-maquina` | Pectoral mayor, Tríceps (sec.), Deltoides anterior (sec.) |
| 2 | Contractor (pec deck) | `contractor-pec-deck` | Pectoral mayor, Deltoides anterior (sec.) |
| 3 | Press de banca con mancuernas | `press-banca-mancuernas` | Pectoral mayor, Tríceps (sec.), Deltoides anterior (sec.) |
| 4 | Remo con mancuerna a una mano | `remo-mancuerna-unilateral` | Dorsal ancho, Bíceps (sec.), Deltoides posterior (sec.), Trapecio (sec.) |
| 5 | Jalón con agarre estrecho | `jalon-agarre-estrecho` | Dorsal ancho, Bíceps (sec.), Antebrazo (sec.) |
| 6 | Dominadas asistidas en máquina | `dominadas-asistidas` | Dorsal ancho, Bíceps (sec.), Deltoides posterior (sec.) |
| 7 | Hiperextensiones lumbares | `hiperextensiones` | Erectores espinales, Glúteo mayor, Isquiotibiales (sec.) |
| 8 | Sentadilla goblet | `sentadilla-goblet` | Cuádriceps, Glúteo mayor, Aductores (sec.), Abdominales (sec.) |
| 9 | Sentadilla hack | `sentadilla-hack` | Cuádriceps, Glúteo mayor (sec.), Aductores (sec.) |
| 10 | Sentadilla en máquina Smith | `sentadilla-smith` | Cuádriceps, Glúteo mayor, Aductores (sec.), Erectores espinales (sec.) |
| 11 | Aductores en máquina | `aductores-maquina` | Aductores |
| 12 | Abductores en máquina | `abductores-maquina` | Glúteo medio |
| 13 | Puente de glúteo | `puente-gluteo` | Glúteo mayor, Isquiotibiales (sec.), Erectores espinales (sec.) |
| 14 | Elevaciones frontales | `elevaciones-frontales` | Deltoides anterior |
| 15 | Face pull | `face-pull` | Deltoides posterior, Trapecio (sec.) |
| 16 | Press de hombro en máquina | `press-hombro-maquina` | Deltoides anterior, Deltoides lateral (sec.), Tríceps (sec.) |
| 17 | Curl en banco Scott | `curl-banco-scott` | Bíceps, Antebrazo (sec.) |
| 18 | Curl de bíceps en polea | `curl-polea` | Bíceps, Antebrazo (sec.) |
| 19 | Extensión de tríceps sobre la cabeza | `extension-triceps-sobre-cabeza` | Tríceps |
| 20 | Fondos en banco | `fondos-banco` | Tríceps, Deltoides anterior (sec.), Pectoral mayor (sec.) |
| 21 | Plancha lateral | `plancha-lateral` | Oblicuos, Abdominales (sec.), Deltoides lateral (sec.) |
| 22 | Elevación de piernas acostado | `elevacion-piernas-acostado` | Abdominales, Oblicuos (sec.) |
| 23 | Escaladores (mountain climbers) | `escaladores` | Abdominales, Deltoides anterior (sec.), Cuádriceps (sec.) |
| 24 | Dead bug | `dead-bug` | Abdominales, Oblicuos (sec.) |
| 25 | Elíptica | `eliptica` | Cuádriceps, Glúteo mayor, Gemelos (sec.), Isquiotibiales (sec.) |
| 26 | Saltar la cuerda | `saltar-cuerda` | Gemelos, Cuádriceps (sec.), Antebrazo (sec.) |
| 27 | Jumping jacks | `jumping-jacks` | Gemelos, Cuádriceps, Deltoides lateral (sec.) |
| 28 | Estiramiento de cuádriceps de pie | `estiramiento-cuadriceps` | Cuádriceps |
| 29 | Estiramiento de pectoral en pared | `estiramiento-pectoral` | Pectoral mayor, Deltoides anterior (sec.) |
| 30 | Estiramiento de flexor de cadera | `estiramiento-flexor-cadera` | Flexores de cadera, Recto femoral, Abdominales (sec.) |

## 1. Press de pecho en máquina

Archivo: `press-pecho-maquina.webp` · Principal: Pectoral mayor · Secundarios: Tríceps, Deltoides anterior

```text
Anatomical fitness illustration of the exercise "Press de pecho en máquina".
Scene: Seated chest press machine with a vertical back pad and two horizontal handles at mid-chest height.
Start position (left figure): seated upright with the back against the pad, hands on the handles beside the chest, elbows bent and slightly below shoulder height.
End position (right figure): arms pushed forward almost fully extended at chest height, elbows not locked, back still against the pad.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (pectoralis major) in vivid red-orange (#E5482F). Secondary muscles (triceps brachii, anterior deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Pectoral mayor"; a light salmon square followed by "Tríceps"; a light salmon square followed by "Deltoides anterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 2. Contractor (pec deck)

Archivo: `contractor-pec-deck.webp` · Principal: Pectoral mayor · Secundarios: Deltoides anterior

```text
Anatomical fitness illustration of the exercise "Contractor (pec deck)".
Scene: Pec deck machine: seated, back against a vertical pad, forearms resting on two vertical padded arms.
Start position (left figure): arms opened wide to the sides at shoulder height, elbows bent about 90 degrees, chest open and stretched.
End position (right figure): the padded arms brought together in front of the chest, elbows at shoulder height, chest squeezed.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (pectoralis major) in vivid red-orange (#E5482F). Secondary muscles (anterior deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the front, the woman facing the viewer: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Pectoral mayor"; a light salmon square followed by "Deltoides anterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 3. Press de banca con mancuernas

Archivo: `press-banca-mancuernas.webp` · Principal: Pectoral mayor · Secundarios: Tríceps, Deltoides anterior

```text
Anatomical fitness illustration of the exercise "Press de banca con mancuernas".
Scene: Flat weight bench, one dumbbell in each hand, feet flat on the floor.
Start position (left figure): lying on the bench with the dumbbells lowered beside the chest, elbows bent below bench level, shoulder blades pulled together.
End position (right figure): dumbbells pressed straight up above the chest, arms almost fully extended, dumbbells slightly closer together.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (pectoralis major) in vivid red-orange (#E5482F). Secondary muscles (triceps brachii, anterior deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Pectoral mayor"; a light salmon square followed by "Tríceps"; a light salmon square followed by "Deltoides anterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 4. Remo con mancuerna a una mano

Archivo: `remo-mancuerna-unilateral.webp` · Principal: Dorsal ancho · Secundarios: Bíceps, Deltoides posterior, Trapecio

```text
Anatomical fitness illustration of the exercise "Remo con mancuerna a una mano".
Scene: Flat bench; one knee and the same-side hand rest on the bench, the other foot on the floor, the free hand holds a dumbbell.
Start position (left figure): back flat and parallel to the floor, the dumbbell hanging straight down with the arm fully extended.
End position (right figure): the dumbbell pulled up to the hip, elbow driven back above the torso, back still flat and not rotated.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (latissimus dorsi) in vivid red-orange (#E5482F). Secondary muscles (biceps brachii, posterior deltoid, trapezius) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Dorsal ancho"; a light salmon square followed by "Bíceps"; a light salmon square followed by "Deltoides posterior"; a light salmon square followed by "Trapecio". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 5. Jalón con agarre estrecho

Archivo: `jalon-agarre-estrecho.webp` · Principal: Dorsal ancho · Secundarios: Bíceps, Antebrazo

```text
Anatomical fitness illustration of the exercise "Jalón con agarre estrecho".
Scene: Lat pulldown machine with thigh pads and a close neutral-grip (V) handle hanging from the high pulley cable.
Start position (left figure): seated with thighs under the pads, arms fully extended overhead holding the V handle, torso upright.
End position (right figure): the V handle pulled down to the upper chest, elbows tucked close to the body and pointing down, chest up.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (latissimus dorsi) in vivid red-orange (#E5482F). Secondary muscles (biceps brachii, forearm flexors) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter rear angle so the back muscles are visible: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Dorsal ancho"; a light salmon square followed by "Bíceps"; a light salmon square followed by "Antebrazo". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 6. Dominadas asistidas en máquina

Archivo: `dominadas-asistidas.webp` · Principal: Dorsal ancho · Secundarios: Bíceps, Deltoides posterior

```text
Anatomical fitness illustration of the exercise "Dominadas asistidas en máquina".
Scene: Assisted pull-up machine with a kneeling platform and high handles.
Start position (left figure): kneeling on the assist platform, hanging from the handles with arms fully extended overhead.
End position (right figure): body pulled up until the chin is above the handles, elbows down and back, chest toward the handles.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (latissimus dorsi) in vivid red-orange (#E5482F). Secondary muscles (biceps brachii, posterior deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter rear angle so the back muscles are visible: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Dorsal ancho"; a light salmon square followed by "Bíceps"; a light salmon square followed by "Deltoides posterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 7. Hiperextensiones lumbares

Archivo: `hiperextensiones.webp` · Principal: Erectores espinales, Glúteo mayor · Secundarios: Isquiotibiales

```text
Anatomical fitness illustration of the exercise "Hiperextensiones lumbares".
Scene: 45-degree hyperextension bench: hips on the front pad, ankles locked under the rear pads, arms crossed over the chest.
Start position (left figure): torso lowered forward and down with a neutral spine, hips flexed.
End position (right figure): torso raised until the body forms one straight line from head to heels, glutes squeezed, no arching past neutral.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (erector spinae (lower back), gluteus maximus) in vivid red-orange (#E5482F). Secondary muscles (hamstrings) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Erectores espinales"; a solid red-orange square followed by "Glúteo mayor"; a light salmon square followed by "Isquiotibiales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 8. Sentadilla goblet

Archivo: `sentadilla-goblet.webp` · Principal: Cuádriceps, Glúteo mayor · Secundarios: Aductores, Abdominales

```text
Anatomical fitness illustration of the exercise "Sentadilla goblet".
Scene: One dumbbell held vertically against the chest with both hands cupping the top end.
Start position (left figure): standing tall, feet slightly wider than hip width, toes slightly out, dumbbell at the chest.
End position (right figure): deep squat with thighs below parallel, chest up, elbows inside the knees, heels on the floor.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (quadriceps, gluteus maximus) in vivid red-orange (#E5482F). Secondary muscles (hip adductors (inner thigh), rectus abdominis) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter front angle: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Cuádriceps"; a solid red-orange square followed by "Glúteo mayor"; a light salmon square followed by "Aductores"; a light salmon square followed by "Abdominales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 9. Sentadilla hack

Archivo: `sentadilla-hack.webp` · Principal: Cuádriceps · Secundarios: Glúteo mayor, Aductores

```text
Anatomical fitness illustration of the exercise "Sentadilla hack".
Scene: Hack squat machine: angled back pad, shoulder pads, angled foot platform.
Start position (left figure): standing in the machine with back and shoulders against the pads, knees slightly bent, feet hip-width in the middle of the platform.
End position (right figure): squatted down until the thighs are parallel to the platform, back still flat against the pad.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (quadriceps) in vivid red-orange (#E5482F). Secondary muscles (gluteus maximus, hip adductors (inner thigh)) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Cuádriceps"; a light salmon square followed by "Glúteo mayor"; a light salmon square followed by "Aductores". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 10. Sentadilla en máquina Smith

Archivo: `sentadilla-smith.webp` · Principal: Cuádriceps, Glúteo mayor · Secundarios: Aductores, Erectores espinales

```text
Anatomical fitness illustration of the exercise "Sentadilla en máquina Smith".
Scene: Smith machine: barbell fixed on vertical rails, resting on the upper back.
Start position (left figure): standing tall under the bar, feet slightly in front of the bar, hands holding the bar beside the shoulders.
End position (right figure): squatted down to thighs parallel to the floor, torso firm and upright, heels down.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (quadriceps, gluteus maximus) in vivid red-orange (#E5482F). Secondary muscles (hip adductors (inner thigh), erector spinae (lower back)) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Cuádriceps"; a solid red-orange square followed by "Glúteo mayor"; a light salmon square followed by "Aductores"; a light salmon square followed by "Erectores espinales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 11. Aductores en máquina

Archivo: `aductores-maquina.webp` · Principal: Aductores

```text
Anatomical fitness illustration of the exercise "Aductores en máquina".
Scene: Seated hip adduction machine, back against the pad, pads on the inside of the knees.
Start position (left figure): legs opened wide to a comfortable stretch, inner thighs against the pads.
End position (right figure): legs squeezed together, knees almost touching.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (hip adductors (inner thigh)) in vivid red-orange (#E5482F). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the front, the woman facing the viewer: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Aductores". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 12. Abductores en máquina

Archivo: `abductores-maquina.webp` · Principal: Glúteo medio

```text
Anatomical fitness illustration of the exercise "Abductores en máquina".
Scene: Seated hip abduction machine, back against the pad, pads on the outside of the knees.
Start position (left figure): legs together, outer thighs against the pads.
End position (right figure): legs pushed open wide against the pads.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (gluteus medius (upper outer hip)) in vivid red-orange (#E5482F). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter rear angle so the side of the hips is visible: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Glúteo medio". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 13. Puente de glúteo

Archivo: `puente-gluteo.webp` · Principal: Glúteo mayor · Secundarios: Isquiotibiales, Erectores espinales

```text
Anatomical fitness illustration of the exercise "Puente de glúteo".
Scene: Exercise mat on the floor, no equipment.
Start position (left figure): lying on the back, knees bent, feet flat on the floor hip-width apart, arms along the body, hips just above the floor.
End position (right figure): hips raised until knees, hips and shoulders form a straight line, glutes squeezed.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (gluteus maximus) in vivid red-orange (#E5482F). Secondary muscles (hamstrings, erector spinae (lower back)) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Glúteo mayor"; a light salmon square followed by "Isquiotibiales"; a light salmon square followed by "Erectores espinales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 14. Elevaciones frontales

Archivo: `elevaciones-frontales.webp` · Principal: Deltoides anterior

```text
Anatomical fitness illustration of the exercise "Elevaciones frontales".
Scene: One dumbbell in each hand, standing.
Start position (left figure): standing tall, dumbbells in front of the thighs, palms facing the thighs.
End position (right figure): both arms raised straight forward to shoulder height, elbows slightly bent.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (anterior deltoid) in vivid red-orange (#E5482F). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Deltoides anterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 15. Face pull

Archivo: `face-pull.webp` · Principal: Deltoides posterior · Secundarios: Trapecio

```text
Anatomical fitness illustration of the exercise "Face pull".
Scene: Cable machine with a rope attachment set at face height.
Start position (left figure): standing facing the cable, arms extended forward holding the rope ends, slight lean back.
End position (right figure): rope pulled toward the forehead with the hands apart beside the ears, elbows high and back.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (posterior deltoid) in vivid red-orange (#E5482F). Secondary muscles (trapezius) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter rear angle so the rear shoulders are visible: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Deltoides posterior"; a light salmon square followed by "Trapecio". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 16. Press de hombro en máquina

Archivo: `press-hombro-maquina.webp` · Principal: Deltoides anterior · Secundarios: Deltoides lateral, Tríceps

```text
Anatomical fitness illustration of the exercise "Press de hombro en máquina".
Scene: Seated shoulder press machine with a vertical back pad and handles at shoulder height.
Start position (left figure): seated with the back against the pad, hands on the handles at chin height, elbows bent below the hands.
End position (right figure): handles pressed overhead, arms almost fully extended, elbows not locked.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (anterior deltoid) in vivid red-orange (#E5482F). Secondary muscles (lateral deltoid, triceps brachii) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Deltoides anterior"; a light salmon square followed by "Deltoides lateral"; a light salmon square followed by "Tríceps". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 17. Curl en banco Scott

Archivo: `curl-banco-scott.webp` · Principal: Bíceps · Secundarios: Antebrazo

```text
Anatomical fitness illustration of the exercise "Curl en banco Scott".
Scene: Preacher curl bench with an angled arm pad and an EZ curl bar.
Start position (left figure): seated, back of the upper arms resting on the pad, arms almost straight holding the bar with an underhand grip.
End position (right figure): bar curled up toward the shoulders, elbows still on the pad.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (biceps brachii) in vivid red-orange (#E5482F). Secondary muscles (forearm flexors) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Bíceps"; a light salmon square followed by "Antebrazo". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 18. Curl de bíceps en polea

Archivo: `curl-polea.webp` · Principal: Bíceps · Secundarios: Antebrazo

```text
Anatomical fitness illustration of the exercise "Curl de bíceps en polea".
Scene: Cable machine with a straight bar on the low pulley.
Start position (left figure): standing facing the pulley, arms extended down holding the bar with an underhand grip, elbows at the sides.
End position (right figure): bar curled up to chest height, elbows still pinned to the sides.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (biceps brachii) in vivid red-orange (#E5482F). Secondary muscles (forearm flexors) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Bíceps"; a light salmon square followed by "Antebrazo". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 19. Extensión de tríceps sobre la cabeza

Archivo: `extension-triceps-sobre-cabeza.webp` · Principal: Tríceps

```text
Anatomical fitness illustration of the exercise "Extensión de tríceps sobre la cabeza".
Scene: One dumbbell held with both hands, seated on a bench with back support.
Start position (left figure): dumbbell lowered behind the head, elbows bent and pointing up, upper arms beside the head.
End position (right figure): arms fully extended overhead holding the dumbbell, upper arms still vertical.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (triceps brachii) in vivid red-orange (#E5482F). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Tríceps". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 20. Fondos en banco

Archivo: `fondos-banco.webp` · Principal: Tríceps · Secundarios: Deltoides anterior, Pectoral mayor

```text
Anatomical fitness illustration of the exercise "Fondos en banco".
Scene: Flat bench behind the woman; hands on its edge, legs extended forward, heels on the floor.
Start position (left figure): arms straight supporting the body, hips just in front of the bench.
End position (right figure): body lowered by bending the elbows to about 90 degrees, shoulders down, back close to the bench.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (triceps brachii) in vivid red-orange (#E5482F). Secondary muscles (anterior deltoid, pectoralis major) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Tríceps"; a light salmon square followed by "Deltoides anterior"; a light salmon square followed by "Pectoral mayor". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 21. Plancha lateral

Archivo: `plancha-lateral.webp` · Principal: Oblicuos · Secundarios: Abdominales, Deltoides lateral

```text
Anatomical fitness illustration of the exercise "Plancha lateral".
Scene: Exercise mat on the floor, no equipment.
Start position (left figure): lying on one side propped on the forearm, elbow under the shoulder, legs stacked, hips resting on the mat.
End position (right figure): hips lifted until the body forms a straight line from head to feet, free hand on the hip, held position.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (obliques) in vivid red-orange (#E5482F). Secondary muscles (rectus abdominis, lateral deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the front, the torso facing the viewer: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Oblicuos"; a light salmon square followed by "Abdominales"; a light salmon square followed by "Deltoides lateral". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 22. Elevación de piernas acostado

Archivo: `elevacion-piernas-acostado.webp` · Principal: Abdominales · Secundarios: Oblicuos

```text
Anatomical fitness illustration of the exercise "Elevación de piernas acostado".
Scene: Exercise mat on the floor, hands under the glutes.
Start position (left figure): lying on the back, legs straight and together, heels just above the floor, lower back on the mat.
End position (right figure): straight legs raised to vertical, lower back still pressed to the mat.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (rectus abdominis) in vivid red-orange (#E5482F). Secondary muscles (obliques) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Abdominales"; a light salmon square followed by "Oblicuos". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 23. Escaladores (mountain climbers)

Archivo: `escaladores.webp` · Principal: Abdominales · Secundarios: Deltoides anterior, Cuádriceps

```text
Anatomical fitness illustration of the exercise "Escaladores (mountain climbers)".
Scene: Exercise mat on the floor, high plank position, hands under the shoulders.
Start position (left figure): high plank with the right knee driven toward the chest, left leg extended behind.
End position (right figure): legs switched: left knee driven toward the chest, right leg extended behind, hips at shoulder height.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (rectus abdominis) in vivid red-orange (#E5482F). Secondary muscles (anterior deltoid, quadriceps) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Abdominales"; a light salmon square followed by "Deltoides anterior"; a light salmon square followed by "Cuádriceps". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 24. Dead bug

Archivo: `dead-bug.webp` · Principal: Abdominales · Secundarios: Oblicuos

```text
Anatomical fitness illustration of the exercise "Dead bug".
Scene: Exercise mat on the floor, no equipment.
Start position (left figure): lying on the back, both arms pointing straight up to the ceiling, hips and knees bent at 90 degrees, lower back pressed to the mat.
End position (right figure): right arm extended overhead and left leg extended straight just above the floor at the same time, the other arm and leg unchanged.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (rectus abdominis) in vivid red-orange (#E5482F). Secondary muscles (obliques) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side and slightly above: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Abdominales"; a light salmon square followed by "Oblicuos". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 25. Elíptica

Archivo: `eliptica.webp` · Principal: Cuádriceps, Glúteo mayor · Secundarios: Gemelos, Isquiotibiales

```text
Anatomical fitness illustration of the exercise "Elíptica".
Scene: Elliptical trainer with moving handles and foot pedals.
Start position (left figure): upright posture, right pedal forward and left pedal back, left hand pushing and right hand pulling the moving handles.
End position (right figure): opposite phase: left pedal forward and right pedal back, arms switched.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (quadriceps, gluteus maximus) in vivid red-orange (#E5482F). Secondary muscles (calves (gastrocnemius), hamstrings) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Cuádriceps"; a solid red-orange square followed by "Glúteo mayor"; a light salmon square followed by "Gemelos"; a light salmon square followed by "Isquiotibiales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 26. Saltar la cuerda

Archivo: `saltar-cuerda.webp` · Principal: Gemelos · Secundarios: Cuádriceps, Antebrazo

```text
Anatomical fitness illustration of the exercise "Saltar la cuerda".
Scene: Jump rope held at both handles.
Start position (left figure): standing on the balls of the feet, elbows close to the body, rope passing overhead.
End position (right figure): mid-jump a few centimeters off the floor, rope passing under the feet, wrists turning the rope.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (calves (gastrocnemius)) in vivid red-orange (#E5482F). Secondary muscles (quadriceps, forearm flexors) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the front, the woman facing the viewer: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Gemelos"; a light salmon square followed by "Cuádriceps"; a light salmon square followed by "Antebrazo". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 27. Jumping jacks

Archivo: `jumping-jacks.webp` · Principal: Gemelos, Cuádriceps · Secundarios: Deltoides lateral

```text
Anatomical fitness illustration of the exercise "Jumping jacks".
Scene: No equipment.
Start position (left figure): standing with feet together and arms at the sides.
End position (right figure): feet jumped wide apart and arms raised overhead with hands nearly touching.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (calves (gastrocnemius), quadriceps) in vivid red-orange (#E5482F). Secondary muscles (lateral deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the front, the woman facing the viewer: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Gemelos"; a solid red-orange square followed by "Cuádriceps"; a light salmon square followed by "Deltoides lateral". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 28. Estiramiento de cuádriceps de pie

Archivo: `estiramiento-cuadriceps.webp` · Principal: Cuádriceps

```text
Anatomical fitness illustration of the exercise "Estiramiento de cuádriceps de pie".
Scene: No equipment.
Start position (left figure): standing tall on both feet, arms relaxed.
End position (right figure): standing on one leg, the other heel pulled to the glute with the same-side hand on the instep, knees together, held stretch.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (quadriceps) in vivid red-orange (#E5482F). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Cuádriceps". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 29. Estiramiento de pectoral en pared

Archivo: `estiramiento-pectoral.webp` · Principal: Pectoral mayor · Secundarios: Deltoides anterior

```text
Anatomical fitness illustration of the exercise "Estiramiento de pectoral en pared".
Scene: A plain vertical wall edge or door frame drawn in light gray.
Start position (left figure): standing beside the wall, forearm placed vertically on the wall with the elbow at shoulder height.
End position (right figure): body turned away from the arm until the chest and front shoulder are stretched, forearm still on the wall, held stretch.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (pectoralis major) in vivid red-orange (#E5482F). Secondary muscles (anterior deltoid) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from a three-quarter front angle so the chest is visible: LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Pectoral mayor"; a light salmon square followed by "Deltoides anterior". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```

## 30. Estiramiento de flexor de cadera

Archivo: `estiramiento-flexor-cadera.webp` · Principal: Flexores de cadera, Recto femoral · Secundarios: Abdominales

```text
Anatomical fitness illustration of the exercise "Estiramiento de flexor de cadera".
Scene: Exercise mat on the floor.
Start position (left figure): half-kneeling: back knee on the mat, front foot flat ahead with the knee at 90 degrees, torso upright.
End position (right figure): hips shifted forward while squeezing the back glute, torso upright, front of the back hip stretched, held stretch.
Style: highly detailed anatomical fitness illustration in the style of a graphite pencil anatomy chart. The skin is rendered in light gray tones with visible muscle fiber striations and defined muscle separations. Only the target muscles are colored: primary muscles (hip flexors (iliopsoas), rectus femoris) in vivid red-orange (#E5482F). Secondary muscles (rectus abdominis) are colored light salmon (#F4A28C). Everything else stays grayscale.
Model: the same athletic woman in both figures, dark brown hair in a high ponytail, black sports bra, black fitted shorts, black sneakers with white soles.
Composition: pure white background, no floor line, only a faint contact shadow. Two full-body figures side by side at the same scale, seen from the side (lateral profile): LEFT figure shows the start position, RIGHT figure shows the end position. Equipment is drawn realistically in black and dark gray.
Legend in the bottom-left corner, clean black sans-serif text, one row per item: a solid red-orange square followed by "Flexores de cadera"; a solid red-orange square followed by "Recto femoral"; a light salmon square followed by "Abdominales". Spell the labels exactly as written, with accents. No other text, no title, no logos, no watermark.
Format: landscape 3:2, 1536x1024.
```
