using GymSaaS.Domain.Enums;

namespace GymSaaS.Domain.Common;

/// <summary>
/// Un ejercicio del catalogo sugerido: la ficha ya escrita de un ejercicio que existe en cualquier
/// gimnasio, lista para copiarse a la biblioteca de uno.
/// </summary>
/// <param name="Key">Identificador estable del catalogo. Es lo que la pantalla envia al importar, y no
/// el nombre, para que corregir una tilde o un nombre no rompa una peticion en vuelo.</param>
/// <param name="SuggestedMachine">
/// El nombre de la maquina que suele usarse. Al importar se busca una maquina del gimnasio que se llame
/// asi y, si existe, se asocia; si no, el ejercicio queda sin maquina. Nunca se crea la maquina: el
/// inventario dice que hay en la sala, y un catalogo generico no puede saberlo.
/// </param>
public sealed record ExercisePreset(
    string Key,
    string Name,
    MuscleGroup PrimaryMuscleGroup,
    IReadOnlyList<MuscleGroup> SecondaryMuscleGroups,
    ExerciseType Type,
    MovementPattern MovementPattern,
    TrainingLevel MinimumLevel,
    bool IsCompound,
    string Instructions,
    string CommonMistakes,
    IReadOnlyList<string> Contraindications,
    string? SuggestedMachine)
{
    /// <summary>Con que material se hace. Es el filtro "material" de la biblioteca.</summary>
    public EquipmentCategory Equipment { get; init; } = EquipmentCategory.Otro;

    /// <summary>
    /// Los musculos concretos para el mapa corporal. Sin ellos el mapa pinta el grupo entero, y una
    /// elevacion de gemelos colorea toda la pierna.
    /// </summary>
    public IReadOnlyList<Muscle> PrimaryMuscles { get; init; } = Array.Empty<Muscle>();

    public IReadOnlyList<Muscle> SecondaryMuscles { get; init; } = Array.Empty<Muscle>();

    /// <summary>
    /// La clave de la ficha que se sugiere cuando la maquina de esta no esta disponible (HU-14). Se
    /// pone en los ejercicios que dependen de una maquina o una polea; uno con mancuernas o con el
    /// peso del cuerpo no la necesita.
    /// </summary>
    public string? AlternativeKey { get; init; }

    /// <summary>
    /// True cuando el ejercicio admite adaptacion segura (menor carga, rango parcial o agarre neutro)
    /// aunque coincida con una zona lesionada del socio.
    /// </summary>
    public bool IsModifiable { get; init; }
}

/// <summary>
/// El catalogo sugerido de ejercicios (los "que ya existen" en cualquier gimnasio), para que una
/// biblioteca nueva no empiece en cero y el entrenador pueda armar una rutina el primer dia.
/// <para>
/// Es una constante del codigo y no filas de la base a proposito. Es el mismo catalogo para todos los
/// gimnasios, no lo administra nadie desde la aplicacion y no tiene dueno: como filas necesitaria un
/// concepto de super admin que este proyecto no tiene (ver el comentario de <c>Exercise.TenantId</c>).
/// Importar <b>copia</b> la ficha a la biblioteca del gimnasio, que se edita como cualquier otra. La
/// copia queda ligada por <see cref="ExercisePreset.Key"/>: mientras el gimnasio no la edite, corregir
/// aqui la ficha la actualiza en el siguiente arranque (ver <see cref="ExerciseCatalogSync"/>). Por eso
/// <b>una clave no se cambia nunca</b>: cambiarla desliga todas las copias y duplica el ejercicio.
/// </para>
/// <para>
/// Estas fichas <b>no traen imagen</b>: no hay ninguna foto honesta que meter en un catalogo generico
/// — cualquier imagen de relleno seria la maquina de otro gimnasio, y HU-10 existe para que el socio
/// vea el movimiento que va a hacer, no un adorno. Lo que se importa (o se siembra al crear el
/// gimnasio) queda marcado como "sin foto" hasta que alguien suba la del gimnasio, un pendiente
/// visible en lugar de un dato inventado. Crear un ejercicio a mano sin imagen tambien vale desde el
/// 1 de agosto de 2026 (ver CONTEXT.md).
/// </para>
/// </summary>
public static class ExercisePresets
{
    private static readonly string[] None = Array.Empty<string>();

    public static readonly IReadOnlyList<ExercisePreset> All = new[]
    {
        // ---- Pecho ----------------------------------------------------------------------------
        new ExercisePreset(
            "press-banca-barra", "Press de banca con barra",
            MuscleGroup.Pecho, new[] { MuscleGroup.Triceps, MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.EmpujeHorizontal, TrainingLevel.Intermedio, true,
            "Acostado en el banco, barra a la altura del pecho con las escapulas juntas. Baja controlado hasta rozar el esternon y empuja hasta extender los codos sin bloquearlos de golpe.",
            "Rebotar la barra en el pecho, levantar la cadera del banco y abrir los codos a 90 grados.",
            new[] { "hombro", "codo", "muneca" }, "Banco de press")
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.Triceps, Muscle.DeltoidesAnterior },
            AlternativeKey = "press-banca-mancuernas"
        },
        new ExercisePreset(
            "press-inclinado-mancuernas", "Press inclinado con mancuernas",
            MuscleGroup.Pecho, new[] { MuscleGroup.Hombro, MuscleGroup.Triceps },
            ExerciseType.Fuerza, MovementPattern.EmpujeHorizontal, TrainingLevel.Principiante, true,
            "Banco a 30-45 grados. Sube las mancuernas juntandolas ligeramente arriba y baja hasta sentir el estiramiento del pectoral, sin perder el apoyo de la espalda.",
            "Inclinar el banco demasiado, con lo que el trabajo se va al hombro, y chocar las mancuernas arriba.",
            new[] { "hombro", "codo" }, "Banco inclinado")
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior, Muscle.Triceps },
            IsModifiable = true
        },
        new ExercisePreset(
            "aperturas-polea", "Aperturas en polea",
            MuscleGroup.Pecho, new[] { MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie entre las poleas, codos ligeramente flexionados y fijos. Junta las manos al frente describiendo un arco y vuelve controlando la apertura.",
            "Convertirlo en un press flexionando y extendiendo el codo, y usar el peso del cuerpo para lanzar el movimiento.",
            new[] { "hombro" }, "Polea")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior },
            AlternativeKey = "contractor-pec-deck",
            IsModifiable = true
        },
        new ExercisePreset(
            "flexiones", "Flexiones de pecho",
            MuscleGroup.Pecho, new[] { MuscleGroup.Triceps, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.EmpujeHorizontal, TrainingLevel.Principiante, true,
            "Manos algo mas anchas que los hombros, cuerpo en linea recta desde la cabeza hasta los talones. Baja hasta que el pecho quede a un puno del suelo y sube sin perder la linea.",
            "Dejar caer la cadera, adelantar la cabeza y no completar el recorrido.",
            new[] { "muneca", "hombro", "codo" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.Triceps, Muscle.DeltoidesAnterior, Muscle.Abdominal },
            IsModifiable = true
        },
        new ExercisePreset(
            "press-pecho-maquina", "Press de pecho en maquina",
            MuscleGroup.Pecho, new[] { MuscleGroup.Triceps, MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.EmpujeHorizontal, TrainingLevel.Principiante, true,
            "Ajusta el asiento para que las manijas queden a la altura del pecho medio. Empuja hasta casi extender los codos y vuelve controlando, sin que las placas choquen.",
            "Asiento muy bajo o muy alto, que pasa el trabajo al hombro, y despegar la espalda del respaldo al empujar.",
            new[] { "hombro", "codo" }, "Press de pecho")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.Triceps, Muscle.DeltoidesAnterior },
            AlternativeKey = "press-banca-mancuernas",
            IsModifiable = true
        },
        new ExercisePreset(
            "contractor-pec-deck", "Contractor (pec deck)",
            MuscleGroup.Pecho, new[] { MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Sentado con la espalda apoyada y los codos a la altura de los hombros. Junta los brazos al frente apretando el pecho y abre despacio hasta sentir el estiramiento.",
            "Abrir mas alla de la linea del cuerpo, que fuerza el hombro, y empujar con las manos en lugar de con los codos.",
            new[] { "hombro" }, "Contractor")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior },
            AlternativeKey = "aperturas-polea",
            IsModifiable = true
        },
        new ExercisePreset(
            "press-banca-mancuernas", "Press de banca con mancuernas",
            MuscleGroup.Pecho, new[] { MuscleGroup.Triceps, MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.EmpujeHorizontal, TrainingLevel.Principiante, true,
            "Acostado en el banco plano con una mancuerna en cada mano a la altura del pecho y las escapulas juntas. Empuja hacia arriba acercando ligeramente las mancuernas y baja controlado hasta sentir el estiramiento.",
            "Bajar demasiado con los codos muy abiertos y perder la estabilidad de los hombros al final de la serie.",
            new[] { "hombro", "codo" }, "Banco plano")
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.Triceps, Muscle.DeltoidesAnterior },
            AlternativeKey = "flexiones",
            IsModifiable = true
        },

        // ---- Espalda --------------------------------------------------------------------------
        new ExercisePreset(
            "dominadas", "Dominadas",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.TraccionVertical, TrainingLevel.Avanzado, true,
            "Agarre prono algo mas ancho que los hombros. Tira de los codos hacia el suelo llevando el pecho a la barra y baja hasta extender los brazos sin soltar la tension.",
            "Balancearse para subir y no bajar del todo, con lo que la espalda apenas trabaja.",
            new[] { "hombro", "codo" }, "Barra de dominadas")
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Biceps, Muscle.Trapecio, Muscle.Antebrazo },
            AlternativeKey = "dominadas-asistidas"
        },
        new ExercisePreset(
            "jalon-al-pecho", "Jalon al pecho",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps },
            ExerciseType.Fuerza, MovementPattern.TraccionVertical, TrainingLevel.Principiante, true,
            "Sentado con los muslos fijos, lleva la barra al pecho bajando los codos y juntando las escapulas. Sube controlando, sin dejar que el peso levante los hombros.",
            "Pasar la barra por detras de la cabeza y echar el tronco muy atras para tirar con el peso del cuerpo.",
            new[] { "hombro", "codo" }, "Polea alta")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Biceps, Muscle.DeltoidesPosterior },
            AlternativeKey = "remo-mancuerna-unilateral",
            IsModifiable = true
        },
        new ExercisePreset(
            "remo-barra", "Remo con barra",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.TraccionHorizontal, TrainingLevel.Intermedio, true,
            "Tronco inclinado unos 45 grados con la espalda neutra. Lleva la barra hacia el abdomen bajo y baja controlado manteniendo la inclinacion.",
            "Redondear la espalda baja y subir el tronco a la vez que la barra, convirtiendolo en un peso muerto.",
            new[] { "espalda_baja", "codo" }, null)
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Trapecio, Muscle.DeltoidesPosterior, Muscle.Biceps, Muscle.Lumbar }
        },
        new ExercisePreset(
            "remo-sentado-polea", "Remo sentado en polea",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps },
            ExerciseType.Fuerza, MovementPattern.TraccionHorizontal, TrainingLevel.Principiante, true,
            "Sentado con las rodillas algo flexionadas y la espalda recta. Tira del agarre al abdomen juntando las escapulas y vuelve sin dejar que el tronco se vaya adelante.",
            "Mecer el tronco atras y adelante, y encoger los hombros en lugar de juntar las escapulas.",
            new[] { "espalda_baja", "codo" }, "Remo sentado")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Trapecio, Muscle.Biceps },
            AlternativeKey = "remo-mancuerna-unilateral",
            IsModifiable = true
        },
        new ExercisePreset(
            "peso-muerto", "Peso muerto convencional",
            MuscleGroup.Espalda, new[] { MuscleGroup.Pierna, MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteCadera, TrainingLevel.Avanzado, true,
            "Barra sobre el medio del pie, espalda neutra y pecho alto. Empuja el suelo con las piernas manteniendo la barra pegada a las piernas y termina extendiendo la cadera.",
            "Empezar el tiro con la espalda en lugar de las piernas, alejar la barra del cuerpo e hiperextender la espalda arriba.",
            new[] { "espalda_baja", "cadera", "rodilla" }, null)
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Gluteo, Muscle.Isquiotibial, Muscle.Lumbar },
            SecondaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Trapecio, Muscle.Dorsal, Muscle.Antebrazo }
        },
        new ExercisePreset(
            "remo-mancuerna-unilateral", "Remo con mancuerna a una mano",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps },
            ExerciseType.Fuerza, MovementPattern.TraccionHorizontal, TrainingLevel.Principiante, true,
            "Una rodilla y una mano apoyadas en el banco, espalda plana. Tira de la mancuerna hacia la cadera llevando el codo atras y baja hasta extender el brazo sin girar el tronco.",
            "Girar el tronco para subir mas peso y tirar hacia el hombro en lugar de hacia la cadera.",
            new[] { "espalda_baja", "codo" }, "Banco plano")
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Biceps, Muscle.DeltoidesPosterior, Muscle.Trapecio },
            IsModifiable = true
        },
        new ExercisePreset(
            "jalon-agarre-estrecho", "Jalon con agarre estrecho",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps },
            ExerciseType.Fuerza, MovementPattern.TraccionVertical, TrainingLevel.Principiante, true,
            "Sentado con los muslos fijos y un agarre estrecho o neutro. Lleva el agarre al pecho bajando los codos pegados al cuerpo y sube controlando hasta estirar los brazos.",
            "Echar el tronco muy atras para usar el peso del cuerpo y no estirar los brazos arriba.",
            new[] { "hombro", "codo" }, "Polea alta")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Biceps, Muscle.Antebrazo },
            AlternativeKey = "remo-mancuerna-unilateral",
            IsModifiable = true
        },
        new ExercisePreset(
            "dominadas-asistidas", "Dominadas asistidas en maquina",
            MuscleGroup.Espalda, new[] { MuscleGroup.Biceps },
            ExerciseType.Fuerza, MovementPattern.TraccionVertical, TrainingLevel.Principiante, true,
            "Elige un contrapeso que te permita completar las repeticiones. Con las rodillas o los pies en la plataforma, sube llevando el pecho a la barra y baja hasta estirar los brazos.",
            "Poner tanta asistencia que el ejercicio no cuesta, y bajar de golpe sin controlar.",
            new[] { "hombro", "codo" }, "Dominadas asistidas")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Dorsal },
            SecondaryMuscles = new[] { Muscle.Biceps, Muscle.DeltoidesPosterior },
            AlternativeKey = "jalon-al-pecho",
            IsModifiable = true
        },
        new ExercisePreset(
            "hiperextensiones", "Hiperextensiones lumbares",
            MuscleGroup.Espalda, new[] { MuscleGroup.Gluteo, MuscleGroup.Pierna },
            ExerciseType.Fuerza, MovementPattern.DominanteCadera, TrainingLevel.Principiante, false,
            "Con la cadera en el borde del apoyo y los pies sujetos, baja el tronco con la espalda neutra y sube hasta quedar en linea con las piernas, apretando los gluteos.",
            "Subir mas alla de la linea del cuerpo arqueando la zona lumbar y hacerlo con impulso.",
            new[] { "espalda_baja" }, "Banco de hiperextensiones")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Lumbar, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Isquiotibial },
            AlternativeKey = "puente-gluteo",
            IsModifiable = true
        },

        // ---- Pierna ---------------------------------------------------------------------------
        new ExercisePreset(
            "sentadilla-barra", "Sentadilla con barra",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Intermedio, true,
            "Barra apoyada en la parte alta de la espalda, pies al ancho de los hombros. Baja llevando la cadera atras y abajo hasta que el muslo pase la paralela, y sube empujando el suelo.",
            "Juntar las rodillas al subir, levantar los talones y redondear la espalda baja en el fondo.",
            new[] { "rodilla", "espalda_baja", "cadera", "tobillo" }, "Rack de sentadilla")
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Aductor, Muscle.Lumbar, Muscle.Abdominal },
            AlternativeKey = "sentadilla-goblet"
        },
        new ExercisePreset(
            "prensa-piernas", "Prensa de piernas",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Principiante, true,
            "Espalda y cadera pegadas al respaldo, pies a la altura de los hombros. Baja hasta unos 90 grados de rodilla y empuja sin bloquear del todo la rodilla arriba.",
            "Bajar tanto que la cadera se despegue del respaldo, y bloquear la rodilla de golpe al final.",
            new[] { "rodilla", "cadera" }, "Prensa de piernas")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Aductor, Muscle.Isquiotibial },
            AlternativeKey = "sentadilla-goblet",
            IsModifiable = true
        },
        new ExercisePreset(
            "zancadas", "Zancadas con mancuernas",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Principiante, true,
            "Da un paso largo y baja hasta que la rodilla de atras casi toque el suelo, con el tronco vertical. Empuja con la pierna de adelante para volver.",
            "Pasos demasiado cortos, que llevan la rodilla por delante del pie, e inclinar el tronco adelante.",
            new[] { "rodilla", "tobillo", "pie" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Isquiotibial, Muscle.Aductor }
        },
        new ExercisePreset(
            "curl-femoral", "Curl femoral en maquina",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Tumbado o sentado segun la maquina, con el rodillo sobre el tendon de Aquiles. Flexiona la rodilla llevando el talon al gluteo y vuelve controlando la bajada.",
            "Levantar la cadera para ayudarse y soltar el peso de golpe en la vuelta.",
            new[] { "rodilla" }, "Curl femoral")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Isquiotibial },
            SecondaryMuscles = new[] { Muscle.Gemelo },
            AlternativeKey = "peso-muerto-rumano",
            IsModifiable = true
        },
        new ExercisePreset(
            "extension-cuadriceps", "Extension de cuadriceps",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Sentado con la espalda apoyada y el rodillo sobre el empeine. Extiende la rodilla hasta arriba, manten un instante y baja controlado.",
            "Lanzar el peso con un tiron inicial y dejar caer la ultima parte del recorrido.",
            new[] { "rodilla" }, "Extension de cuadriceps")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Cuadriceps },
            AlternativeKey = "sentadilla-goblet",
            IsModifiable = true
        },
        new ExercisePreset(
            "elevacion-gemelos", "Elevacion de gemelos de pie",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie con la punta del pie en el escalon. Sube lo mas alto posible sobre los metatarsos y baja hasta sentir el estiramiento del gemelo.",
            "Hacer rebotes cortos sin recorrido completo y flexionar la rodilla para ayudarse.",
            new[] { "tobillo", "pie" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Gemelo },
            IsModifiable = true
        },
        new ExercisePreset(
            "sentadilla-goblet", "Sentadilla goblet",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Principiante, true,
            "Sujeta una mancuerna o pesa rusa contra el pecho, pies algo mas abiertos que la cadera. Baja sentandote entre las piernas con el pecho alto y sube empujando el suelo.",
            "Dejar que las rodillas se cierren hacia adentro y despegar los talones del suelo.",
            new[] { "rodilla", "tobillo" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Aductor, Muscle.Abdominal },
            IsModifiable = true
        },
        new ExercisePreset(
            "sentadilla-hack", "Sentadilla hack",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Intermedio, true,
            "Espalda y hombros apoyados en el respaldo, pies a la anchura de la cadera en el centro de la plataforma. Baja controlado hasta que los muslos queden paralelos y sube sin bloquear las rodillas.",
            "Despegar la espalda del respaldo y bajar tan rapido que se rebota abajo.",
            new[] { "rodilla", "tobillo" }, "Sentadilla hack")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Cuadriceps },
            SecondaryMuscles = new[] { Muscle.Gluteo, Muscle.Aductor },
            AlternativeKey = "prensa-piernas"
        },
        new ExercisePreset(
            "sentadilla-smith", "Sentadilla en maquina Smith",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteRodilla, TrainingLevel.Principiante, true,
            "Barra sobre la parte alta de la espalda y pies un poco adelantados respecto a la barra. Baja con el tronco firme hasta los paralelos y sube empujando con toda la planta.",
            "Poner los pies justo debajo de la barra, que carga la rodilla, y redondear la espalda al bajar.",
            new[] { "rodilla", "espalda_baja" }, "Maquina Smith")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Aductor, Muscle.Lumbar },
            AlternativeKey = "sentadilla-goblet",
            IsModifiable = true
        },
        new ExercisePreset(
            "aductores-maquina", "Aductores en maquina",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Sentado con la espalda apoyada y las almohadillas por dentro de las rodillas. Cierra las piernas apretando la cara interna del muslo y abre controlando hasta un estiramiento comodo.",
            "Abrir mas de lo que permite la cadera y cerrar de golpe con impulso.",
            new[] { "cadera" }, "Aductores")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Aductor },
            AlternativeKey = "sentadilla-goblet",
            IsModifiable = true
        },

        // ---- Gluteo ---------------------------------------------------------------------------
        new ExercisePreset(
            "hip-thrust", "Hip thrust con barra",
            MuscleGroup.Gluteo, new[] { MuscleGroup.Pierna, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteCadera, TrainingLevel.Intermedio, true,
            "Espalda alta apoyada en el banco y barra sobre la cadera. Empuja la cadera arriba hasta alinear tronco y muslos, apretando el gluteo, y baja controlado.",
            "Extender la espalda baja en lugar de la cadera, y apoyar los pies demasiado lejos.",
            new[] { "espalda_baja", "cadera" }, "Banco de press")
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Isquiotibial, Muscle.Cuadriceps },
            AlternativeKey = "puente-gluteo"
        },
        new ExercisePreset(
            "peso-muerto-rumano", "Peso muerto rumano",
            MuscleGroup.Gluteo, new[] { MuscleGroup.Pierna, MuscleGroup.Espalda },
            ExerciseType.Fuerza, MovementPattern.DominanteCadera, TrainingLevel.Intermedio, true,
            "De pie con la barra pegada a los muslos y rodillas casi rectas. Lleva la cadera atras bajando la barra por la pierna hasta media espinilla y vuelve empujando la cadera adelante.",
            "Flexionar la rodilla como en una sentadilla y redondear la espalda al bajar.",
            new[] { "espalda_baja", "cadera" }, null)
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Isquiotibial, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Lumbar, Muscle.Antebrazo }
        },
        new ExercisePreset(
            "patada-gluteo-polea", "Patada de gluteo en polea",
            MuscleGroup.Gluteo, new[] { MuscleGroup.Pierna },
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Tobillera en la polea baja, tronco ligeramente inclinado y apoyado. Lleva la pierna atras extendiendo la cadera y vuelve sin dejar que el peso tire.",
            "Arquear la espalda baja para llegar mas atras y girar la cadera.",
            new[] { "espalda_baja", "cadera", "tobillo" }, "Polea")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Isquiotibial },
            AlternativeKey = "puente-gluteo",
            IsModifiable = true
        },
        new ExercisePreset(
            "abductores-maquina", "Abductores en maquina",
            MuscleGroup.Gluteo, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Sentado con la espalda apoyada y las almohadillas por fuera de las rodillas. Abre las piernas empujando con la parte externa del muslo y vuelve despacio sin dejar que el peso caiga.",
            "Usar impulso y dejar que las placas choquen al volver, perdiendo la tension.",
            new[] { "cadera" }, "Abductores")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.Gluteo },
            AlternativeKey = "puente-gluteo",
            IsModifiable = true
        },
        new ExercisePreset(
            "puente-gluteo", "Puente de gluteo",
            MuscleGroup.Gluteo, new[] { MuscleGroup.Pierna, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.DominanteCadera, TrainingLevel.Principiante, false,
            "Acostado boca arriba con las rodillas flexionadas y los pies apoyados. Sube la cadera apretando los gluteos hasta formar una linea de rodillas a hombros y baja sin apoyar del todo.",
            "Arquear la espalda baja en lugar de extender la cadera y empujar con las puntas de los pies.",
            None, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Isquiotibial, Muscle.Lumbar }
        },

        // ---- Hombro ---------------------------------------------------------------------------
        new ExercisePreset(
            "press-militar", "Press militar con barra",
            MuscleGroup.Hombro, new[] { MuscleGroup.Triceps, MuscleGroup.Core },
            ExerciseType.Fuerza, MovementPattern.EmpujeVertical, TrainingLevel.Intermedio, true,
            "De pie con la barra a la altura de las claviculas y el abdomen firme. Empuja arriba pasando la cabeza hacia adelante al final y baja controlado a las claviculas.",
            "Arquear la espalda baja para empujar y quedarse con la barra por delante de la cabeza.",
            new[] { "hombro", "espalda_baja", "cuello" }, null)
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.DeltoidesAnterior },
            SecondaryMuscles = new[] { Muscle.DeltoidesLateral, Muscle.Triceps, Muscle.Abdominal },
            AlternativeKey = "press-hombro-mancuernas"
        },
        new ExercisePreset(
            "press-hombro-mancuernas", "Press de hombro con mancuernas",
            MuscleGroup.Hombro, new[] { MuscleGroup.Triceps },
            ExerciseType.Fuerza, MovementPattern.EmpujeVertical, TrainingLevel.Principiante, true,
            "Sentado con respaldo, mancuernas a la altura de las orejas y codos algo adelantados. Empuja arriba sin chocarlas y baja hasta los 90 grados de codo.",
            "Bajar mas de lo que el hombro permite y empujar con la espalda separada del respaldo.",
            new[] { "hombro", "cuello", "codo" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.DeltoidesAnterior },
            SecondaryMuscles = new[] { Muscle.DeltoidesLateral, Muscle.Triceps },
            IsModifiable = true
        },
        new ExercisePreset(
            "elevaciones-laterales", "Elevaciones laterales",
            MuscleGroup.Hombro, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie con mancuernas a los lados y codos ligeramente flexionados. Sube los brazos hasta la altura del hombro liderando con el codo y baja controlado.",
            "Subir por encima del hombro, encoger el trapecio y usar impulso de cadera.",
            new[] { "hombro", "cuello" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.DeltoidesLateral },
            SecondaryMuscles = new[] { Muscle.Trapecio },
            IsModifiable = true
        },
        new ExercisePreset(
            "pajaro-posterior", "Pajaro para deltoides posterior",
            MuscleGroup.Hombro, new[] { MuscleGroup.Espalda },
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Tronco inclinado adelante con la espalda neutra. Abre los brazos a los lados hasta la altura del hombro y vuelve sin juntar las manos del todo.",
            "Levantar el tronco al abrir y tirar con el biceps flexionando el codo.",
            new[] { "hombro" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.DeltoidesPosterior },
            SecondaryMuscles = new[] { Muscle.Trapecio },
            IsModifiable = true
        },
        new ExercisePreset(
            "elevaciones-frontales", "Elevaciones frontales",
            MuscleGroup.Hombro, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie con una mancuerna en cada mano delante de los muslos. Sube los brazos al frente con los codos algo flexionados hasta la altura de los hombros y baja controlado.",
            "Balancear el tronco para subir y pasar de la altura de los hombros.",
            new[] { "hombro" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.DeltoidesAnterior },
            IsModifiable = true
        },
        new ExercisePreset(
            "face-pull", "Face pull",
            MuscleGroup.Hombro, new[] { MuscleGroup.Espalda },
            ExerciseType.Fuerza, MovementPattern.TraccionHorizontal, TrainingLevel.Principiante, false,
            "Polea a la altura de la cara con cuerda. Tira hacia la frente separando las manos y llevando los codos altos y atras, y vuelve controlando.",
            "Bajar los codos y convertirlo en un remo, y echar el cuerpo atras para tirar.",
            new[] { "hombro", "cuello" }, "Polea")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.DeltoidesPosterior },
            SecondaryMuscles = new[] { Muscle.Trapecio },
            AlternativeKey = "pajaro-posterior",
            IsModifiable = true
        },
        new ExercisePreset(
            "press-hombro-maquina", "Press de hombro en maquina",
            MuscleGroup.Hombro, new[] { MuscleGroup.Triceps },
            ExerciseType.Fuerza, MovementPattern.EmpujeVertical, TrainingLevel.Principiante, true,
            "Ajusta el asiento para que las manijas queden a la altura de los hombros. Empuja hacia arriba sin bloquear los codos y baja controlado hasta la altura de la barbilla.",
            "Arquear la espalda despegandola del respaldo y bajar demasiado rapido.",
            new[] { "hombro", "cuello", "codo" }, "Press de hombro")
        {
            Equipment = EquipmentCategory.Maquina,
            PrimaryMuscles = new[] { Muscle.DeltoidesAnterior },
            SecondaryMuscles = new[] { Muscle.DeltoidesLateral, Muscle.Triceps },
            AlternativeKey = "press-hombro-mancuernas",
            IsModifiable = true
        },

        // ---- Biceps ---------------------------------------------------------------------------
        new ExercisePreset(
            "curl-barra", "Curl de biceps con barra",
            MuscleGroup.Biceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie con la barra en agarre supino y codos pegados al tronco. Flexiona hasta arriba sin mover el codo de sitio y baja controlando toda la bajada.",
            "Balancear el tronco para subir y adelantar el codo, que pasa el trabajo al hombro.",
            new[] { "muneca", "codo" }, null)
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Biceps },
            SecondaryMuscles = new[] { Muscle.Antebrazo }
        },
        new ExercisePreset(
            "curl-mancuernas-alterno", "Curl alterno con mancuernas",
            MuscleGroup.Biceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie o sentado, sube una mancuerna a la vez girando la palma hacia arriba al final del recorrido y baja controlado antes de cambiar de brazo.",
            "Girar la muneca antes de empezar a subir y dejar caer el peso en la bajada.",
            new[] { "muneca", "codo" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Biceps },
            SecondaryMuscles = new[] { Muscle.Antebrazo },
            IsModifiable = true
        },
        new ExercisePreset(
            "curl-martillo", "Curl martillo",
            MuscleGroup.Biceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Mancuernas con las palmas enfrentadas todo el recorrido. Flexiona el codo manteniendolo pegado al tronco y baja controlado.",
            "Rotar la muneca a mitad del movimiento y ayudarse con el hombro.",
            new[] { "muneca", "codo" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Biceps, Muscle.Antebrazo },
            IsModifiable = true
        },
        new ExercisePreset(
            "curl-banco-scott", "Curl en banco Scott",
            MuscleGroup.Biceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Brazos apoyados en el atril del banco Scott, agarre por debajo. Sube la barra flexionando los codos y baja despacio hasta casi estirar los brazos.",
            "Despegar los codos del atril y soltar la barra de golpe abajo, que fuerza el codo.",
            new[] { "codo", "muneca" }, "Banco Scott")
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Biceps },
            SecondaryMuscles = new[] { Muscle.Antebrazo },
            AlternativeKey = "curl-barra"
        },
        new ExercisePreset(
            "curl-polea", "Curl de biceps en polea",
            MuscleGroup.Biceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie frente a la polea baja con una barra o cuerda, codos pegados al cuerpo. Sube flexionando los codos y baja controlando sin dejar que el peso tire.",
            "Adelantar los codos al subir y balancear el tronco.",
            new[] { "codo", "muneca" }, "Polea")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Biceps },
            SecondaryMuscles = new[] { Muscle.Antebrazo },
            AlternativeKey = "curl-mancuernas-alterno",
            IsModifiable = true
        },

        // ---- Triceps --------------------------------------------------------------------------
        new ExercisePreset(
            "fondos-paralelas", "Fondos en paralelas",
            MuscleGroup.Triceps, new[] { MuscleGroup.Pecho, MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.EmpujeVertical, TrainingLevel.Intermedio, true,
            "Suspendido en las paralelas con el tronco vertical. Baja hasta unos 90 grados de codo y empuja arriba sin bloquear de golpe.",
            "Bajar mas de lo que el hombro tolera e inclinar el tronco, que lo convierte en un ejercicio de pecho.",
            new[] { "hombro", "codo", "muneca" }, "Paralelas")
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Triceps, Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior },
            AlternativeKey = "fondos-banco"
        },
        new ExercisePreset(
            "extension-triceps-polea", "Extension de triceps en polea",
            MuscleGroup.Triceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "De pie frente a la polea alta con los codos pegados al tronco. Extiende el codo hasta abajo y vuelve dejando que la polea suba solo hasta los 90 grados.",
            "Separar el codo del cuerpo y empujar con el peso del tronco.",
            new[] { "codo", "muneca" }, "Polea alta")
        {
            Equipment = EquipmentCategory.Polea,
            PrimaryMuscles = new[] { Muscle.Triceps },
            AlternativeKey = "extension-triceps-sobre-cabeza",
            IsModifiable = true
        },
        new ExercisePreset(
            "press-frances", "Press frances",
            MuscleGroup.Triceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Intermedio, false,
            "Acostado con la barra sobre la frente y el codo apuntando al techo. Extiende el codo sin mover el brazo y baja controlado hasta cerca de la frente.",
            "Abrir los codos y mover el hombro, que quita todo el trabajo al triceps.",
            new[] { "codo", "hombro", "muneca" }, "Banco de press")
        {
            Equipment = EquipmentCategory.Barra,
            PrimaryMuscles = new[] { Muscle.Triceps }
        },
        new ExercisePreset(
            "extension-triceps-sobre-cabeza", "Extension de triceps sobre la cabeza",
            MuscleGroup.Triceps, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Aislamiento, TrainingLevel.Principiante, false,
            "Sentado o de pie, sujeta una mancuerna con las dos manos por encima de la cabeza. Baja la mancuerna detras de la cabeza flexionando los codos y sube hasta extenderlos.",
            "Abrir mucho los codos y arquear la espalda baja para ayudarse.",
            new[] { "hombro", "codo" }, null)
        {
            Equipment = EquipmentCategory.Mancuerna,
            PrimaryMuscles = new[] { Muscle.Triceps },
            IsModifiable = true
        },
        new ExercisePreset(
            "fondos-banco", "Fondos en banco",
            MuscleGroup.Triceps, new[] { MuscleGroup.Pecho, MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.EmpujeVertical, TrainingLevel.Principiante, true,
            "Manos en el borde del banco a la anchura de los hombros y piernas al frente. Baja flexionando los codos hasta unos 90 grados y sube empujando sin encoger los hombros.",
            "Bajar demasiado, que fuerza el hombro, y alejar la espalda del banco.",
            new[] { "hombro", "codo", "muneca" }, "Banco plano")
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Triceps },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior, Muscle.Pectoral },
            AlternativeKey = "extension-triceps-polea"
        },

        // ---- Core -----------------------------------------------------------------------------
        new ExercisePreset(
            "plancha", "Plancha abdominal",
            MuscleGroup.Core, new[] { MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "Apoyado en antebrazos y puntas de los pies, cuerpo en linea recta. Aprieta abdomen y gluteo y respira sin perder la posicion.",
            "Subir la cadera para descansar y dejarla caer, que carga la espalda baja.",
            new[] { "espalda_baja", "hombro" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            SecondaryMuscles = new[] { Muscle.Oblicuo, Muscle.DeltoidesAnterior },
            IsModifiable = true
        },
        new ExercisePreset(
            "elevacion-piernas-colgado", "Elevacion de piernas colgado",
            MuscleGroup.Core, new[] { MuscleGroup.Espalda },
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Avanzado, false,
            "Colgado de la barra sin balancearte, lleva las piernas rectas o con rodillas flexionadas hasta la altura de la cadera y baja controlado.",
            "Coger impulso balanceando el cuerpo y tirar solo con la flexion de la cadera.",
            new[] { "espalda_baja", "hombro" }, "Barra de dominadas")
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            SecondaryMuscles = new[] { Muscle.Oblicuo, Muscle.Antebrazo },
            AlternativeKey = "elevacion-piernas-acostado"
        },
        new ExercisePreset(
            "crunch-abdominal", "Crunch abdominal",
            MuscleGroup.Core, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "Tumbado con las rodillas flexionadas, despega los omoplatos acercando las costillas a la cadera y baja sin apoyar la cabeza de golpe.",
            "Tirar del cuello con las manos y subir todo el tronco, que es trabajo de flexor de cadera.",
            new[] { "espalda_baja", "cuello" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            IsModifiable = true
        },
        new ExercisePreset(
            "russian-twist", "Giro ruso con balon",
            MuscleGroup.Core, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "Sentado con el tronco inclinado atras y los pies apoyados. Gira el tronco llevando el balon de un lado al otro sin mover la cadera.",
            "Mover solo los brazos y redondear la espalda baja.",
            new[] { "espalda_baja" }, null)
        {
            Equipment = EquipmentCategory.Balon,
            PrimaryMuscles = new[] { Muscle.Oblicuo },
            SecondaryMuscles = new[] { Muscle.Abdominal },
            IsModifiable = true
        },
        new ExercisePreset(
            "plancha-lateral", "Plancha lateral",
            MuscleGroup.Core, new[] { MuscleGroup.Hombro },
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "De lado, apoyado en el antebrazo con el codo bajo el hombro y las piernas extendidas. Sube la cadera hasta formar una linea recta y mantenla sin dejarla caer.",
            "Dejar caer la cadera y adelantar el hombro de apoyo.",
            new[] { "hombro", "codo" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Oblicuo },
            SecondaryMuscles = new[] { Muscle.Abdominal, Muscle.DeltoidesLateral },
            IsModifiable = true
        },
        new ExercisePreset(
            "elevacion-piernas-acostado", "Elevacion de piernas acostado",
            MuscleGroup.Core, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "Acostado boca arriba con las manos bajo los gluteos. Sube las piernas juntas hasta la vertical y baja despacio sin que la espalda baja se despegue del suelo.",
            "Arquear la zona lumbar al bajar y hacerlo con impulso.",
            new[] { "espalda_baja" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            SecondaryMuscles = new[] { Muscle.Oblicuo },
            IsModifiable = true
        },
        new ExercisePreset(
            "escaladores", "Escaladores (mountain climbers)",
            MuscleGroup.Core, new[] { MuscleGroup.Hombro, MuscleGroup.Pierna },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, true,
            "En posicion de plancha alta con las manos bajo los hombros. Lleva una rodilla al pecho y alterna rapido manteniendo la cadera a la altura de los hombros.",
            "Subir la cadera y apoyar el peso atras en lugar de sobre las manos.",
            new[] { "muneca", "hombro", "tobillo" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior, Muscle.Cuadriceps }
        },
        new ExercisePreset(
            "dead-bug", "Dead bug",
            MuscleGroup.Core, Array.Empty<MuscleGroup>(),
            ExerciseType.Fuerza, MovementPattern.Core, TrainingLevel.Principiante, false,
            "Boca arriba con los brazos hacia el techo y las rodillas a 90 grados. Estira un brazo y la pierna contraria a la vez sin despegar la espalda baja y vuelve al centro.",
            "Despegar la zona lumbar del suelo y moverse rapido sin control.",
            None, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Abdominal },
            SecondaryMuscles = new[] { Muscle.Oblicuo }
        },

        // ---- Cuerpo completo, cardio y movilidad ----------------------------------------------
        new ExercisePreset(
            "burpees", "Burpees",
            MuscleGroup.FullBody, new[] { MuscleGroup.Pierna, MuscleGroup.Pecho, MuscleGroup.Core },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Intermedio, true,
            "Desde de pie, baja a plancha, haz una flexion, recoge los pies y salta. Cae con la rodilla flexionada para amortiguar.",
            "Dejar caer la cadera en la plancha y aterrizar con la rodilla rigida.",
            new[] { "rodilla", "muneca", "espalda_baja", "tobillo", "pie" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.Abdominal, Muscle.DeltoidesAnterior, Muscle.Triceps }
        },
        new ExercisePreset(
            "caminadora", "Caminadora",
            MuscleGroup.FullBody, new[] { MuscleGroup.Pierna },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, false,
            "Ajusta velocidad e inclinacion al objetivo de la sesion. Mantente en el centro de la banda, con la mirada al frente y sin agarrarte de las barras.",
            "Sostenerse de las barras, que quita casi todo el gasto, e inclinar el tronco adelante.",
            new[] { "rodilla", "tobillo", "pie" }, "Caminadora")
        {
            Equipment = EquipmentCategory.Cardio,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gemelo },
            SecondaryMuscles = new[] { Muscle.Gluteo, Muscle.Isquiotibial },
            AlternativeKey = "eliptica",
            IsModifiable = true
        },
        new ExercisePreset(
            "bicicleta-estatica", "Bicicleta estatica",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, false,
            "Ajusta el sillin a la altura de la cadera: la rodilla debe quedar algo flexionada abajo. Pedalea redondo, sin balancear la cadera.",
            "Sillin demasiado bajo, que carga la rodilla, y pedalear de pie sin necesidad.",
            new[] { "rodilla" }, "Bicicleta estatica")
        {
            Equipment = EquipmentCategory.Cardio,
            PrimaryMuscles = new[] { Muscle.Cuadriceps },
            SecondaryMuscles = new[] { Muscle.Gluteo, Muscle.Gemelo },
            AlternativeKey = "eliptica",
            IsModifiable = true
        },
        new ExercisePreset(
            "remo-maquina-cardio", "Remo indoor",
            MuscleGroup.FullBody, new[] { MuscleGroup.Espalda, MuscleGroup.Pierna },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Intermedio, true,
            "El orden es piernas, tronco, brazos al tirar, y brazos, tronco, piernas al volver. Espalda neutra en todo el recorrido.",
            "Tirar primero con los brazos y redondear la espalda al llegar adelante.",
            new[] { "espalda_baja", "rodilla" }, "Remo indoor")
        {
            Equipment = EquipmentCategory.Cardio,
            PrimaryMuscles = new[] { Muscle.Dorsal, Muscle.Cuadriceps },
            SecondaryMuscles = new[] { Muscle.Gluteo, Muscle.Biceps, Muscle.Lumbar },
            AlternativeKey = "eliptica",
            IsModifiable = true
        },
        new ExercisePreset(
            "movilidad-cadera", "Movilidad de cadera 90/90",
            MuscleGroup.Pierna, new[] { MuscleGroup.Gluteo, MuscleGroup.Core },
            ExerciseType.Movilidad, MovementPattern.DominanteCadera, TrainingLevel.Principiante, false,
            "Sentado con las dos rodillas a 90 grados, una al frente y otra al lado. Gira de un lado al otro sin ayudarte con las manos y manten el tronco alto.",
            "Empujar con las manos para llegar mas lejos y dejar caer el tronco.",
            new[] { "cadera", "rodilla" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Aductor },
            IsModifiable = true
        },
        new ExercisePreset(
            "estiramiento-isquiotibial", "Estiramiento de isquiotibiales",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Movilidad, MovementPattern.DominanteCadera, TrainingLevel.Principiante, false,
            "Una pierna extendida con el talon apoyado y la otra flexionada. Lleva la cadera atras manteniendo la espalda recta hasta notar tension, sin dolor.",
            "Redondear la espalda para llegar mas abajo y rebotar en el estiramiento.",
            new[] { "espalda_baja" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Isquiotibial },
            IsModifiable = true
        },
        new ExercisePreset(
            "gato-camello", "Gato-camello",
            MuscleGroup.Core, new[] { MuscleGroup.Espalda },
            ExerciseType.Movilidad, MovementPattern.Core, TrainingLevel.Principiante, false,
            "A cuatro apoyos, alterna redondear la espalda mirando al ombligo y arquearla mirando al frente, acompanando con la respiracion.",
            "Hacerlo rapido y mover solo la zona lumbar en lugar de toda la columna.",
            new[] { "muneca", "cuello" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Lumbar },
            SecondaryMuscles = new[] { Muscle.Abdominal },
            IsModifiable = true
        },
        new ExercisePreset(
            "eliptica", "Eliptica",
            MuscleGroup.FullBody, new[] { MuscleGroup.Pierna },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, false,
            "Pies completos en los pedales y espalda recta. Pedalea con un ritmo constante acompanando con los brazos y ajusta la resistencia segun el objetivo de la sesion.",
            "Apoyar todo el peso en las manijas y pisar solo con la punta del pie.",
            new[] { "tobillo", "pie" }, "Eliptica")
        {
            Equipment = EquipmentCategory.Cardio,
            PrimaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Gluteo },
            SecondaryMuscles = new[] { Muscle.Gemelo, Muscle.Isquiotibial },
            AlternativeKey = "bicicleta-estatica",
            IsModifiable = true
        },
        new ExercisePreset(
            "saltar-cuerda", "Saltar la cuerda",
            MuscleGroup.FullBody, new[] { MuscleGroup.Pierna },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, false,
            "Codos cerca del cuerpo y giro de la cuerda con las munecas. Salta lo justo para que pase la cuerda, cayendo suave sobre la parte delantera del pie.",
            "Saltar demasiado alto y girar la cuerda con los brazos enteros.",
            new[] { "rodilla", "tobillo", "pie" }, null)
        {
            Equipment = EquipmentCategory.Otro,
            PrimaryMuscles = new[] { Muscle.Gemelo },
            SecondaryMuscles = new[] { Muscle.Cuadriceps, Muscle.Antebrazo }
        },
        new ExercisePreset(
            "jumping-jacks", "Jumping jacks",
            MuscleGroup.FullBody, new[] { MuscleGroup.Pierna, MuscleGroup.Hombro },
            ExerciseType.Cardio, MovementPattern.Cardio, TrainingLevel.Principiante, false,
            "De pie con los pies juntos. Salta abriendo las piernas y subiendo los brazos por encima de la cabeza, y vuelve saltando a la posicion inicial.",
            "Caer con las rodillas rigidas y perder el ritmo de brazos y piernas.",
            new[] { "rodilla", "tobillo", "pie", "hombro" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Gemelo, Muscle.Cuadriceps },
            SecondaryMuscles = new[] { Muscle.DeltoidesLateral }
        },
        new ExercisePreset(
            "estiramiento-cuadriceps", "Estiramiento de cuadriceps de pie",
            MuscleGroup.Pierna, Array.Empty<MuscleGroup>(),
            ExerciseType.Movilidad, MovementPattern.DominanteRodilla, TrainingLevel.Principiante, false,
            "De pie, sujeta el empeine con la mano del mismo lado y lleva el talon al gluteo con las rodillas juntas. Manten de 20 a 30 segundos por pierna.",
            "Separar la rodilla hacia adelante y arquear la espalda.",
            new[] { "rodilla", "tobillo" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Cuadriceps },
            IsModifiable = true
        },
        new ExercisePreset(
            "estiramiento-pectoral", "Estiramiento de pectoral en pared",
            MuscleGroup.Pecho, new[] { MuscleGroup.Hombro },
            ExerciseType.Movilidad, MovementPattern.EmpujeHorizontal, TrainingLevel.Principiante, false,
            "Antebrazo apoyado en una pared o marco de puerta con el codo a la altura del hombro. Gira el cuerpo hacia el lado contrario hasta sentir el estiramiento y manten de 20 a 30 segundos.",
            "Subir el codo por encima del hombro y forzar el estiramiento hasta sentir dolor.",
            new[] { "hombro" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Pectoral },
            SecondaryMuscles = new[] { Muscle.DeltoidesAnterior },
            IsModifiable = true
        },
        new ExercisePreset(
            "estiramiento-flexor-cadera", "Estiramiento de flexor de cadera",
            MuscleGroup.Pierna, new[] { MuscleGroup.Core },
            ExerciseType.Movilidad, MovementPattern.DominanteCadera, TrainingLevel.Principiante, false,
            "Una rodilla en el suelo y el otro pie adelante. Aprieta el gluteo de la pierna de atras y lleva la cadera hacia adelante sin arquear la espalda. Manten de 20 a 30 segundos por lado.",
            "Arquear la zona lumbar en lugar de mover la cadera y adelantar demasiado la rodilla de delante.",
            new[] { "rodilla", "cadera" }, null)
        {
            Equipment = EquipmentCategory.PesoCorporal,
            PrimaryMuscles = new[] { Muscle.Cuadriceps },
            SecondaryMuscles = new[] { Muscle.Abdominal },
            IsModifiable = true
        }
    };

    /// <summary>Las fichas pedidas por clave, en el orden del catalogo. Las claves que no existen se ignoran.</summary>
    public static IReadOnlyList<ExercisePreset> Pick(IEnumerable<string>? keys)
    {
        if (keys is null)
        {
            return Array.Empty<ExercisePreset>();
        }

        var wanted = new HashSet<string>(
            keys.Where(key => !string.IsNullOrWhiteSpace(key)).Select(key => key.Trim()),
            StringComparer.OrdinalIgnoreCase);

        return All.Where(preset => wanted.Contains(preset.Key)).ToList();
    }
}
