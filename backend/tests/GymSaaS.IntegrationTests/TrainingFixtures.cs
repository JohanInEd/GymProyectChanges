using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Lo que necesitan las pruebas del dominio de entrenamiento y que no cabe en <see cref="GymSession"/>:
/// sesiones con un rol concreto (la matriz 2.2 reparte los permisos entre cuatro roles distintos, asi
/// que casi cada endpoint necesita cuatro llamadas) y archivos de verdad para subir.
/// </summary>
internal static class TrainingFixtures
{
    private const string StaffPassword = "StaffPassword123!";
    private const string MemberPassword = "SocioPassword123!";

    /// <summary>Un cliente HTTP autenticado como personal del gimnasio con el rol pedido.</summary>
    public static async Task<HttpClient> StaffClientAsync(ApiFixture fixture, GymSession gym, string role)
    {
        var email = $"{Guid.NewGuid():N}@staff.test";
        await gym.PostAsync("/api/staff", new
        {
            name = $"{role} de prueba",
            email,
            role,
            password = StaffPassword
        });

        return await LoginAsync(fixture, email, StaffPassword, gymCode: null, what: $"staff '{role}'");
    }

    /// <summary>Un cliente HTTP autenticado como socio del gimnasio (Role.Client).</summary>
    public static async Task<HttpClient> MemberClientAsync(ApiFixture fixture, GymSession gym)
    {
        var email = $"{Guid.NewGuid():N}@socios.test";

        var member = await gym.PostAsync("/api/members", new
        {
            fullName = "Socio Entrenamiento",
            email,
            phone = "3001234567",
            gender = "F",
            age = 30,
            planName = "Mensual",
            subscriptionValue = 100_000m,
            startDate = GymDay.Today
        });

        await gym.PostAsync($"/api/members/{member.GetGuid("memberId")}/access", new { password = MemberPassword });

        // El codigo del gimnasio es obligatorio para un socio; sin el, el login lo rechaza.
        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString();
        return await LoginAsync(fixture, email, MemberPassword, code, "member");
    }

    private static async Task<HttpClient> LoginAsync(
        ApiFixture fixture,
        string email,
        string password,
        string? gymCode,
        string what)
    {
        using var anonymous = fixture.CreateAnonymousClient();
        using var login = await anonymous.PostAsJsonAsync(
            "/api/auth/login", new { email, password, gymCode }, Json.Options);

        await login.ShouldBeSuccessAsync($"logging in {what}");
        var token = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var client = fixture.Factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

/// <summary>
/// Archivos de verdad para las pruebas de multimedia. Son imagenes y animaciones minimas pero
/// validas: la validacion del servidor mira los primeros bytes, asi que un arreglo de ceros con la
/// extension correcta no serviria para probar nada.
/// </summary>
internal static class TrainingMedia
{
    /// <summary>Un PNG de 1x1 transparente, 68 bytes.</summary>
    public static byte[] Png() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8/wcAAwAB/gEqB8AAAAAASUVORK5CYII=");

    /// <summary>Un GIF de 1x1, para probar la animacion.</summary>
    public static byte[] Gif() => Convert.FromBase64String(
        "R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

    /// <summary>Un JPEG minimo: cabecera SOI + APP0 + EOI.</summary>
    public static byte[] Jpeg() => new byte[]
    {
        0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00,
        0x01, 0x01, 0x00, 0x00, 0x01, 0x00, 0x01, 0x00, 0x00, 0xFF, 0xD9
    };

    /// <summary>Un MP4 minimo: la caja ftyp, que empieza en el byte 4 y no en el 0.</summary>
    public static byte[] Mp4() => new byte[]
    {
        0x00, 0x00, 0x00, 0x18, 0x66, 0x74, 0x79, 0x70, 0x69, 0x73, 0x6F, 0x6D,
        0x00, 0x00, 0x02, 0x00, 0x69, 0x73, 0x6F, 0x6D, 0x69, 0x73, 0x6F, 0x32
    };

    /// <summary>Un WebM minimo: la firma EBML del contenedor Matroska.</summary>
    public static byte[] Webm() => new byte[]
    {
        0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01, 0x42, 0xF7, 0x81,
        0x01, 0x42, 0xF2, 0x81, 0x04, 0x42, 0xF3, 0x81, 0x08, 0x42, 0x82, 0x84,
        0x77, 0x65, 0x62, 0x6D
    };

    /// <summary>Un WebP minimo: el contenedor RIFF con el marcador WEBP en el byte 8.</summary>
    public static byte[] Webp() => new byte[]
    {
        0x52, 0x49, 0x46, 0x46, 0x1A, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50,
        0x56, 0x50, 0x38, 0x4C, 0x0D, 0x00, 0x00, 0x00, 0x2F, 0x00, 0x00, 0x00,
        0x10, 0x07, 0x10, 0x11, 0x11, 0x88, 0x88, 0xFE, 0x07, 0x00
    };

    /// <summary>Algo que no es ninguno de los seis formatos, aunque se declare como PNG.</summary>
    public static byte[] NotAnImage() => System.Text.Encoding.UTF8.GetBytes(
        "Esto no es una imagen, es texto con extension .png");

    /// <summary>Un PNG valido de <paramref name="bytes"/> bytes, para probar los topes de tamano.</summary>
    public static byte[] PngOfSize(int bytes)
    {
        var buffer = new byte[bytes];
        var header = Png();
        Array.Copy(header, buffer, Math.Min(header.Length, bytes));
        return buffer;
    }

    /// <summary>Un GIF valido de <paramref name="bytes"/> bytes.</summary>
    public static byte[] GifOfSize(int bytes)
    {
        var buffer = new byte[bytes];
        var header = Gif();
        Array.Copy(header, buffer, Math.Min(header.Length, bytes));
        return buffer;
    }

    /// <summary>
    /// El formulario de un ejercicio. Devuelve el contenido listo para POST o PUT; quien llama lo
    /// libera. La imagen se incluye por defecto porque es obligatoria al crear.
    /// </summary>
    public static MultipartFormDataContent ExerciseForm(
        string name,
        string muscleGroup = "Pecho",
        string type = "Fuerza",
        string movementPattern = "EmpujeHorizontal",
        string minimumLevel = "Principiante",
        IEnumerable<Guid>? machineIds = null,
        Guid? alternativeExerciseId = null,
        string? secondaryMuscleGroups = null,
        string? contraindications = null,
        bool includeImage = true,
        byte[]? imageBytes = null,
        string imageContentType = "image/png",
        string imageFileName = "ejercicio.png",
        byte[]? animationBytes = null,
        string animationContentType = "image/gif",
        string animationFileName = "ejercicio.gif",
        bool? isModifiable = null)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(name), "Name" },
            { new StringContent(muscleGroup), "PrimaryMuscleGroup" },
            { new StringContent(type), "Type" },
            { new StringContent(movementPattern), "MovementPattern" },
            { new StringContent(minimumLevel), "MinimumLevel" },
            { new StringContent("false"), "IsCompound" }
        };

        if (secondaryMuscleGroups is not null)
        {
            content.Add(new StringContent(secondaryMuscleGroups), "SecondaryMuscleGroups");
        }

        if (contraindications is not null)
        {
            content.Add(new StringContent(contraindications), "Contraindications");
        }

        if (isModifiable is bool modifiable)
        {
            content.Add(new StringContent(modifiable ? "true" : "false"), "IsModifiable");
        }

        if (machineIds is not null)
        {
            content.Add(new StringContent(string.Join(',', machineIds)), "MachineIds");
        }

        if (alternativeExerciseId is Guid alternative)
        {
            content.Add(new StringContent(alternative.ToString()), "AlternativeExerciseId");
        }

        if (includeImage)
        {
            content.Add(FilePart(imageBytes ?? Png(), imageContentType), "image", imageFileName);
        }

        if (animationBytes is not null)
        {
            content.Add(FilePart(animationBytes, animationContentType), "animation", animationFileName);
        }

        return content;
    }

    public static MultipartFormDataContent MediaOnly(
        byte[]? imageBytes = null,
        string imageContentType = "image/png",
        byte[]? animationBytes = null,
        string animationContentType = "image/gif")
    {
        var content = new MultipartFormDataContent();

        if (imageBytes is not null)
        {
            content.Add(FilePart(imageBytes, imageContentType), "image", "imagen.png");
        }

        if (animationBytes is not null)
        {
            content.Add(FilePart(animationBytes, animationContentType), "animation", "animacion.gif");
        }

        return content;
    }

    private static ByteArrayContent FilePart(byte[] bytes, string contentType)
    {
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return part;
    }
}
