using System.Net.Mail;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Auth;
using GymSaaS.Application.Email;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Auth;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GymSaaS.API.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
[EnableRateLimiting("auth")]
public sealed class AuthController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly IInviteCodeService _inviteCodeService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly IExerciseLibrarySeeder _librarySeeder;
    private readonly ILogger<AuthController> _logger;
    private readonly AccountLockoutOptions _lockoutOptions;
    private readonly IGymClock _gymClock;

    public AuthController(
        GymSaaSDbContext dbContext,
        IInviteCodeService inviteCodeService,
        IJwtTokenService jwtTokenService,
        IPasswordHasher<User> passwordHasher,
        IEmailSender emailSender,
        IConfiguration configuration,
        IExerciseLibrarySeeder librarySeeder,
        ILogger<AuthController> logger,
        IOptions<AccountLockoutOptions> lockoutOptions,
        IGymClock gymClock)
    {
        _dbContext = dbContext;
        _inviteCodeService = inviteCodeService;
        _jwtTokenService = jwtTokenService;
        _passwordHasher = passwordHasher;
        _emailSender = emailSender;
        _configuration = configuration;
        _librarySeeder = librarySeeder;
        _logger = logger;
        _lockoutOptions = lockoutOptions.Value;
        _gymClock = gymClock;
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var normalizedEmail = (request.Email ?? string.Empty).Trim().ToLowerInvariant();

        var user = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive)
        {
            // Same generic answer for "no such account" and "wrong password" so login cannot be
            // used to discover which emails are registered.
            return Unauthorized("Correo o contrasena incorrectos.");
        }

        // El codigo del gimnasio se valida antes que la contrasena, y a proposito no cuenta como
        // intento fallido: equivocarse de gimnasio no es adivinar una credencial.
        // El socio esta obligado a mandarlo; el personal puede omitirlo y entra como siempre. Todos
        // los rechazos usan el mismo mensaje generico, para no convertir esto en una forma de
        // preguntar "?este correo pertenece a este gimnasio?".
        if (!await GymCodeMatchesAsync(request.GymCode, user, cancellationToken))
        {
            return Unauthorized("Correo o contrasena incorrectos.");
        }

        // Account lockout is per-account (persisted on the user row), independent of the IP-based
        // rate limiter in Program.cs. If the account is currently locked, reject before checking the
        // password so that even a correct guess during the window still fails.
        var now = DateTimeOffset.UtcNow;
        if (_lockoutOptions.Enabled && user.LockoutEndsAt is { } lockedUntil && lockedUntil > now)
        {
            var minutesLeft = (int)Math.Ceiling((lockedUntil - now).TotalMinutes);
            return Unauthorized($"Demasiados intentos fallidos. Intenta de nuevo en {minutesLeft} minuto(s).");
        }

        var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? string.Empty);
        if (verification == PasswordVerificationResult.Failed)
        {
            if (_lockoutOptions.Enabled)
            {
                user.FailedLoginAttempts++;
                if (user.FailedLoginAttempts >= _lockoutOptions.MaxFailedAttempts)
                {
                    // Threshold hit: lock the account and reset the counter (the timestamp governs now).
                    user.LockoutEndsAt = now.AddMinutes(_lockoutOptions.LockoutMinutes);
                    user.FailedLoginAttempts = 0;
                    await _dbContext.SaveChangesAsync(cancellationToken);
                    return Unauthorized(
                        $"Demasiados intentos fallidos. Tu cuenta quedo bloqueada por {_lockoutOptions.LockoutMinutes} minutos.");
                }

                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return Unauthorized("Correo o contrasena incorrectos.");
        }

        // A successful login clears any accumulated failures and any expired lock still on the row.
        if (_lockoutOptions.Enabled && (user.FailedLoginAttempts != 0 || user.LockoutEndsAt is not null))
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEndsAt = null;
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return Ok(new AuthResponse(_jwtTokenService.CreateToken(user), ToDto(user)));
    }

    [HttpGet("me")]
    [Authorize]
    [DisableRateLimiting]
    public async Task<ActionResult<AuthUserDto>> Me(CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        var user = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.IsActive)
        {
            return Unauthorized();
        }

        return Ok(ToDto(user));
    }

    [HttpPost("register-gym")]
    public async Task<ActionResult<AuthResponse>> RegisterGym(
        RegisterGymRequest request,
        CancellationToken cancellationToken)
    {
        var gymName = (request.GymName ?? string.Empty).Trim();
        var country = (request.Country ?? string.Empty).Trim();
        var city = (request.City ?? string.Empty).Trim();
        var phone = (request.Phone ?? string.Empty).Trim();
        var ownerName = (request.OwnerName ?? string.Empty).Trim();
        var normalizedEmail = (request.Email ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(gymName) || string.IsNullOrWhiteSpace(country) ||
            string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(phone) ||
            string.IsNullOrWhiteSpace(ownerName))
        {
            return BadRequest("Todos los campos del gimnasio y el propietario son obligatorios.");
        }

        if (!IsValidEmail(normalizedEmail))
        {
            return BadRequest("El correo no es valido.");
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
        {
            return BadRequest("La contrasena debe tener al menos 8 caracteres.");
        }

        if (!request.AcceptTerms)
        {
            return BadRequest("Debes aceptar los terminos para continuar.");
        }

        if (string.IsNullOrWhiteSpace(request.InviteCode))
        {
            return BadRequest("Falta el codigo de invitacion.");
        }

        var emailTaken = await _dbContext.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (emailTaken)
        {
            return Conflict("Ya existe una cuenta con este correo.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

        var redemption = await _inviteCodeService.RedeemAsync(request.InviteCode, cancellationToken);
        if (!redemption.Success)
        {
            return Conflict(redemption.Message ?? "El codigo de invitacion no es valido.");
        }

        var slug = await GenerateUniqueSlugAsync(gymName, cancellationToken);
        var gymCode = await GenerateUniqueGymCodeAsync(cancellationToken);

        var planType = string.IsNullOrWhiteSpace(request.SubscriptionPlan)
            ? "trial"
            : request.SubscriptionPlan.Trim();

        var gym = new Gym
        {
            Id = Guid.NewGuid(),
            Name = gymName,
            Slug = slug,
            Code = gymCode,
            Country = country,
            City = city,
            Phone = phone,
            Email = normalizedEmail,
            SubscriptionPlan = planType,
            ApprovalStatus = GymApprovalStatus.Pending,
            TrialEndsAt = DateTimeOffset.UtcNow.AddDays(14),
            EmailVerified = false
        };

        var owner = new User
        {
            Id = Guid.NewGuid(),
            TenantId = gym.Id,
            Email = normalizedEmail,
            FullName = ownerName,
            Role = Role.Owner,
            PasswordHash = string.Empty
        };
        owner.PasswordHash = _passwordHasher.HashPassword(owner, request.Password);

        var (rawVerifyToken, verifyTokenHash) = GenerateToken();
        var trialStart = _gymClock.Today;

        var verifyTokenId = Guid.NewGuid();
        _dbContext.Gyms.Add(gym);
        _dbContext.Users.Add(owner);
        _dbContext.UserTokens.Add(new UserToken
        {
            Id = verifyTokenId,
            UserId = owner.Id,
            TokenHash = verifyTokenHash,
            Purpose = UserTokenPurpose.EmailVerification,
            ExpiresAt = DateTimeOffset.UtcNow.AddDays(3)
        });
        _dbContext.SaasSubscriptions.Add(new SaasSubscription
        {
            Id = Guid.NewGuid(),
            TenantId = gym.Id,
            PlanType = planType,
            StartDate = trialStart,
            EndDate = trialStart.AddDays(14),
            Status = SaasSubscriptionStatus.Trial
        });
        await _dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // Side effect after the transaction commits (never inside it, and never blocking registration).
        await SendVerificationEmailAsync(gym, owner, rawVerifyToken, verifyTokenId, cancellationToken);

        // Biblioteca inicial: el gimnasio arranca con el catalogo estandar de ejercicios para que el
        // entrenador tenga que asignar desde el primer dia y rara vez tenga que crear uno a mano. Se
        // siembra despues del commit y fuera de la transaccion a proposito: un fallo aqui nunca debe
        // tumbar un registro que ya es valido; si falla, el gimnasio queda sin ejercicios y el arranque
        // lo rellena en el proximo inicio. Detras del flag Seed:ExerciseLibrary (kill switch).
        if (_configuration.GetValue("Seed:ExerciseLibrary", true))
        {
            try
            {
                await _librarySeeder.SeedAsync(gym.Id, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo sembrar la biblioteca del gimnasio {GymId}.", gym.Id);
            }
        }

        return Ok(new AuthResponse(_jwtTokenService.CreateToken(owner), ToDto(owner)));
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var user = await _dbContext.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is not null && user.IsActive)
        {
            var resetTokenId = Guid.NewGuid();
            var (rawToken, tokenHash) = GenerateToken();
            _dbContext.UserTokens.Add(new UserToken
            {
                Id = resetTokenId,
                UserId = user.Id,
                TokenHash = tokenHash,
                Purpose = UserTokenPurpose.PasswordReset,
                ExpiresAt = DateTimeOffset.UtcNow.AddHours(1)
            });
            await _dbContext.SaveChangesAsync(cancellationToken);

            var gymInfo = await _dbContext.Gyms
                .AsNoTracking()
                .Where(g => g.Id == user.TenantId)
                .Select(g => new { g.Name, g.Code })
                .SingleOrDefaultAsync(cancellationToken);

            var baseUrl = FrontendBaseUrl();
            var link = $"{baseUrl}/?reset={rawToken}";
            var rendered = GymEmailTemplates.BuildPasswordReset(
                user.FullName,
                link,
                gymInfo?.Name,
                gymInfo?.Code,
                isMember: user.Role == Role.Client);

            try
            {
                await _emailSender.SendAsync(
                    new EmailMessage(
                        user.Email,
                        rendered.Subject,
                        rendered.HtmlBody,
                        rendered.TextBody,
                        IdempotencyKey: $"pwd-reset-{resetTokenId:N}"),
                    cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "No se pudo enviar el correo de restablecimiento al usuario {UserId}.", user.Id);
            }
        }

        // Always the same response so this cannot be used to discover which emails exist.
        return Ok(new { message = "Si el correo esta registrado, enviaremos instrucciones para restablecer la contrasena." });
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
        {
            return BadRequest("La contrasena debe tener al menos 8 caracteres.");
        }

        var rawToken = (request.Token ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return BadRequest("El enlace no es valido.");
        }

        var tokenHash = HashToken(rawToken);
        var token = await _dbContext.UserTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash && t.Purpose == UserTokenPurpose.PasswordReset, cancellationToken);

        if (token is null || token.UsedAt is not null || token.ExpiresAt < DateTimeOffset.UtcNow || token.User is null)
        {
            return BadRequest("El enlace no es valido o ya expiro.");
        }

        token.User.PasswordHash = _passwordHasher.HashPassword(token.User, request.Password);
        token.UsedAt = DateTimeOffset.UtcNow;

        // Quien recupera su cuenta tiene que poder entrar ya: el bloqueo por intentos fallidos se
        // levanta (si no, alguien bloqueado por los intentos de un atacante resetea bien y sigue
        // afuera). Y cualquier sesion abierta con la contrasena vieja — la de quien la robo — se cierra.
        token.User.FailedLoginAttempts = 0;
        token.User.LockoutEndsAt = null;
        token.User.SessionVersion++;

        var now = DateTimeOffset.UtcNow;
        var siblings = await _dbContext.UserTokens
            .Where(t => t.UserId == token.UserId && t.Id != token.Id
                && t.Purpose == UserTokenPurpose.PasswordReset && t.UsedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var sibling in siblings)
        {
            sibling.UsedAt = now;
        }
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new { message = "Tu contrasena fue actualizada. Ya puedes iniciar sesion." });
    }

    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var rawToken = (request.Token ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return BadRequest("El enlace no es valido.");
        }

        var tokenHash = HashToken(rawToken);
        var token = await _dbContext.UserTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == tokenHash && t.Purpose == UserTokenPurpose.EmailVerification, cancellationToken);

        if (token is null || token.UsedAt is not null || token.ExpiresAt < DateTimeOffset.UtcNow || token.User is null)
        {
            return BadRequest("El enlace no es valido o ya expiro.");
        }

        token.UsedAt = DateTimeOffset.UtcNow;
        var gym = await _dbContext.Gyms.SingleOrDefaultAsync(g => g.Id == token.User.TenantId, cancellationToken);
        if (gym is not null)
        {
            gym.EmailVerified = true;
            gym.EmailVerifiedAt = DateTimeOffset.UtcNow;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new { message = "Tu correo fue verificado." });
    }

    /// <summary>
    /// Decide si el codigo recibido habilita a esta cuenta. Obligatorio para Role.Client (si no,
    /// el paso del codigo seria puro adorno: bastaria con llamar a la API sin el), opcional para el
    /// personal, que entra con correo y contrasena como siempre.
    /// </summary>
    private async Task<bool> GymCodeMatchesAsync(string? rawCode, User user, CancellationToken cancellationToken)
    {
        var code = GymCodeRules.Normalize(rawCode);

        if (code is null)
        {
            return user.Role != Role.Client;
        }

        var gymId = await _dbContext.Gyms
            .Where(g => g.Code == code && g.IsActive)
            .Select(g => (Guid?)g.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return gymId is not null && gymId == user.TenantId;
    }

    private string FrontendBaseUrl() => (_configuration["Frontend:BaseUrl"] ?? string.Empty).TrimEnd('/');

    private static (string Raw, string Hash) GenerateToken()
    {
        var raw = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        return (raw, HashToken(raw));
    }

    private static string HashToken(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();

    private async Task SendVerificationEmailAsync(
        Gym gym,
        User owner,
        string rawToken,
        Guid tokenId,
        CancellationToken cancellationToken)
    {
        var baseUrl = FrontendBaseUrl();
        var dashboardUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://gymassist.online/app" : baseUrl;
        var verifyUrl = $"{baseUrl}/?verify={rawToken}";

        var rendered = GymEmailTemplates.BuildGymWelcomeVerification(
            gym.Name,
            owner.FullName,
            gym.Code ?? "0000",
            verifyUrl,
            dashboardUrl,
            gym.City);

        try
        {
            await _emailSender.SendAsync(
                new EmailMessage(
                    owner.Email,
                    rendered.Subject,
                    rendered.HtmlBody,
                    rendered.TextBody,
                    IdempotencyKey: $"gym-welcome-{tokenId:N}"),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "No se pudo enviar el correo de bienvenida y verificacion al gimnasio {GymId} ({Email}).",
                gym.Id,
                owner.Email);
        }
    }

    private async Task<string> GenerateUniqueSlugAsync(string gymName, CancellationToken cancellationToken)
    {
        var baseSlug = Slugify(gymName);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = $"{baseSlug}-{RandomNumberGenerator.GetHexString(6, lowercase: true)}";
            var exists = await _dbContext.Gyms.AnyAsync(g => g.Slug == candidate, cancellationToken);
            if (!exists)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not generate a unique gym slug.");
    }

    private async Task<string> GenerateUniqueGymCodeAsync(CancellationToken cancellationToken)
    {
        // 4 digitos son 10.000 codigos posibles, y ese es el techo real de gimnasios que la
        // plataforma puede tener. Con pocos gimnasios los choques son raros y 20 intentos sobran;
        // cuando empiecen a fallar sera porque el espacio esta casi lleno, y ahi el codigo tendra
        // que crecer a 5 o 6 digitos.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var candidate = GymCodeRules.Random();
            var exists = await _dbContext.Gyms.AnyAsync(g => g.Code == candidate, cancellationToken);
            if (!exists)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(
            "No quedan codigos de gimnasio de 4 digitos disponibles. Hay que ampliar la longitud del codigo.");
    }

    private static string Slugify(string value)
    {
        var lowered = value.Trim().ToLowerInvariant();
        var slug = Regex.Replace(lowered, "[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrEmpty(slug) ? "gym" : slug[..Math.Min(slug.Length, 50)];
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            _ = new MailAddress(email);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static AuthUserDto ToDto(User user) =>
        new(user.Id, user.TenantId, user.FullName, user.Email, user.Role.ToString().ToLowerInvariant());
}
