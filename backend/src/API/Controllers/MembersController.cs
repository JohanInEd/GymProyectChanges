using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Gym;
using GymSaaS.Application.DTOs.Members;
using GymSaaS.Application.Email;
using GymSaaS.Application.Services;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GymSaaS.API.Controllers;

[ApiController]
[Route("api/members")]
[Authorize(Policy = "TenantStaff")]
public sealed class MembersController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IMembershipStatusService _membershipStatusService;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IGymClock _gymClock;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MembersController> _logger;

    public MembersController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        IMembershipStatusService membershipStatusService,
        IPasswordHasher<User> passwordHasher,
        IGymClock gymClock,
        IEmailSender emailSender,
        IConfiguration configuration,
        ILogger<MembersController> logger)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _membershipStatusService = membershipStatusService;
        _passwordHasher = passwordHasher;
        _gymClock = gymClock;
        _emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    private string CurrentUserName => User.FindFirst(ClaimTypes.Name)?.Value ?? "Sistema";

    private Guid? CurrentTrainerId =>
        User.IsInRole(nameof(Role.Trainer)) && Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
            ? id
            : null;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> GetAll(CancellationToken cancellationToken)
    {
        var today = _gymClock.Today;
        var query = _dbContext.Members
            .AsNoTracking()
            .Where(member => member.IsActive);

        if (CurrentTrainerId is Guid trainerId)
        {
            query = query.Where(member => member.TrainerId == trainerId);
        }

        var members = await query
            .Include(member => member.Subscriptions)
                .ThenInclude(subscription => subscription.Plan)
            .OrderBy(member => member.FirstName)
            .ThenBy(member => member.LastName)
            .ToListAsync(cancellationToken);

        var trainers = await TrainerNamesAsync(cancellationToken);
        var dtos = members
            .Select(member => ToDto(member, LatestSubscription(member), today, trainers))
            .ToList();
        return Ok(dtos);
    }

    [HttpPost]
    public async Task<ActionResult<MemberDto>> Create(CreateMemberRequest request, CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        var fullName = (request.FullName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return BadRequest("El nombre del miembro es obligatorio.");
        }

        var tenantId = _tenantProvider.CurrentTenantId;
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();

        // Reintento de una inscripcion que ya entro (doble clic, red lenta): se devuelve el mismo socio.
        var requestedId = request.MemberId is Guid candidateId && candidateId != Guid.Empty ? candidateId : (Guid?)null;
        if (requestedId is Guid existingId)
        {
            var existing = await _dbContext.Members
                .Include(m => m.Subscriptions).ThenInclude(s => s.Plan)
                .SingleOrDefaultAsync(m => m.Id == existingId, cancellationToken);

            if (existing is not null)
            {
                return Ok(ToDto(existing, LatestSubscription(existing), _gymClock.Today, await TrainerNamesAsync(cancellationToken)));
            }
        }

        // El cobro se valida antes de crear nada, para no dejar a medias un miembro
        // cuyo pago va a ser rechazado.
        PaymentStatus? paymentStatus = null;
        var paymentAmount = 0m;
        if (!string.IsNullOrWhiteSpace(request.PaymentStatus))
        {
            if (string.IsNullOrWhiteSpace(request.PlanName))
            {
                return BadRequest("No se puede registrar un pago sin un plan asignado.");
            }

            if (!TryParsePaymentStatus(request.PaymentStatus, out var parsedStatus))
            {
                return BadRequest("El estado del pago debe ser 'Paid' o 'Pending'.");
            }

            paymentAmount = request.PaymentAmount ?? request.SubscriptionValue ?? 0m;
            if (paymentAmount <= 0m)
            {
                return BadRequest("El monto del pago debe ser mayor a cero.");
            }

            paymentStatus = parsedStatus;
        }

        if (email is not null)
        {
            var duplicate = await _dbContext.Members.AnyAsync(member => member.Email != null && member.Email.ToLower() == email, cancellationToken);
            if (duplicate)
            {
                return Conflict("Ya existe un miembro con este correo en este gimnasio.");
            }
        }

        var (firstName, lastName) = SplitName(fullName);
        var member = new Member
        {
            Id = requestedId ?? Guid.NewGuid(),
            TenantId = tenantId,
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Phone = Clean(request.Phone),
            Gender = Clean(request.Gender),
            BirthDate = request.BirthDate,
            Age = request.Age,
            HeightCm = request.HeightCm,
            WeightKg = request.WeightKg,
            ChestCm = request.ChestCm,
            ArmCm = request.ArmCm,
            WaistCm = request.WaistCm,
            HipCm = request.HipCm,
            LegCm = request.LegCm
        };
        _dbContext.Members.Add(member);

        // La biometria de la inscripcion es la primera medicion del cliente, no solo un dato
        // suelto en su ficha: sin este registro la pestana Progreso arrancaba vacia aunque
        // recepcion acabara de tomarle las medidas. Va en el mismo SaveChanges que el miembro.
        // La altura no entra: no es una medida que cambie con el entrenamiento.
        if (request.WeightKg.HasValue || request.ChestCm.HasValue || request.ArmCm.HasValue
            || request.WaistCm.HasValue || request.HipCm.HasValue || request.LegCm.HasValue)
        {
            _dbContext.ProgressRecords.Add(new ProgressRecord
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                MemberId = member.Id,
                Date = _gymClock.Today,
                WeightKg = request.WeightKg,
                ChestCm = request.ChestCm,
                ArmCm = request.ArmCm,
                WaistCm = request.WaistCm,
                HipCm = request.HipCm,
                LegCm = request.LegCm,
                RecordedBy = CurrentUserName
            });
        }

        Subscription? subscription = null;
        if (!string.IsNullOrWhiteSpace(request.PlanName))
        {
            var plan = await ResolvePlanAsync(tenantId, request.PlanName.Trim(), request.SubscriptionValue, cancellationToken);
            if (plan is null)
            {
                return BadRequest($"El plan \"{request.PlanName.Trim()}\" no existe. Crealo primero en Configuracion.");
            }

            var start = request.StartDate ?? _gymClock.Today;
            subscription = new Subscription
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                MemberId = member.Id,
                PlanId = plan.Id,
                StartDate = start,
                EndDate = start.AddDays(plan.DurationDays),
                Status = SubscriptionStatus.Active,
                ActivatedAt = DateTimeOffset.UtcNow,
                Plan = plan
            };
            _dbContext.Subscriptions.Add(subscription);
        }

        // La inscripcion cobra en el mismo paso: sin esto el valor asignado al cliente
        // no era ingreso en ninguna parte y habia que volver a capturarlo en Finanzas.
        // Va en el mismo SaveChanges que el miembro y la mensualidad, asi que o queda
        // todo o no queda nada.
        if (paymentStatus is PaymentStatus status && subscription is not null)
        {
            _dbContext.Payments.Add(new Payment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                MemberId = member.Id,
                SubscriptionId = subscription.Id,
                Amount = paymentAmount,
                Currency = subscription.Plan?.Currency ?? "COP",
                Status = status,
                Provider = Clean(request.PaymentMethod),
                PaidAt = status == PaymentStatus.Paid ? DateTimeOffset.UtcNow : null
            });
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var today = _gymClock.Today;
        return Ok(ToDto(member, subscription, today, await TrainerNamesAsync(cancellationToken)));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MemberDto>> Update(Guid id, UpdateMemberRequest request, CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        var member = await _dbContext.Members
            .Include(m => m.Subscriptions)
                .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(m => m.Id == id && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrWhiteSpace(request.FullName))
        {
            var (firstName, lastName) = SplitName(request.FullName.Trim());
            member.FirstName = firstName;
            member.LastName = lastName;
        }

        if (request.Email is not null)
        {
            var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant();
            if (email is not null && (member.Email == null || email != member.Email.ToLowerInvariant()))
            {
                var duplicate = await _dbContext.Members.AnyAsync(m => m.Email != null && m.Email.ToLower() == email && m.Id != id, cancellationToken);
                if (duplicate)
                {
                    return Conflict("Ya existe un miembro con este correo en este gimnasio.");
                }
            }

            member.Email = email;
        }

        if (request.Phone is not null) member.Phone = Clean(request.Phone);
        if (request.Gender is not null) member.Gender = Clean(request.Gender);
        if (request.BirthDate.HasValue) member.BirthDate = request.BirthDate;
        if (request.Age.HasValue) member.Age = request.Age;
        if (request.HeightCm.HasValue) member.HeightCm = request.HeightCm;

        await _dbContext.SaveChangesAsync(cancellationToken);

        var today = _gymClock.Today;
        return Ok(ToDto(member, LatestSubscription(member), today, await TrainerNamesAsync(cancellationToken)));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        var member = await _dbContext.Members.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (member is null)
        {
            return NotFound();
        }

        // Soft delete: keep financial/attendance history intact, drop the member from listings.
        member.IsActive = false;

        // La cuenta de la app se da de baja con la ficha. Sin esto no habia forma de cerrarla: nada
        // en el backend ponia IsActive = false en una cuenta Role.Client — StaffController.Toggle las
        // excluye a proposito — asi que un socio dado de baja seguia entrando a la app y viendo sus
        // rutinas, y la unica cura era SQL a mano. GrantAccess vuelve a ponerla en true si se le
        // devuelve el acceso.
        var account = await _dbContext.Users.SingleOrDefaultAsync(
            u => u.MemberId == member.Id && u.TenantId == _tenantProvider.CurrentTenantId,
            cancellationToken);

        if (account is not null)
        {
            account.IsActive = false;
            // Y la sesion que tenga abierta en el telefono se cierra ya, no cuando venza el token.
            account.SessionVersion++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:guid}/membership")]
    public async Task<ActionResult<MemberDto>> UpdateMembership(Guid id, UpdateMembershipRequest request, CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        if (request.EndDate < request.StartDate)
        {
            return BadRequest("La fecha de fin no puede ser anterior a la de inicio.");
        }

        var member = await _dbContext.Members
            .Include(m => m.Subscriptions)
                .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(m => m.Id == id && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound();
        }

        var subscription = LatestSubscription(member);
        if (subscription is null)
        {
            return Conflict("El miembro no tiene una mensualidad registrada.");
        }

        var today = _gymClock.Today;

        // Renewing may also switch the member to a different plan.
        if (!string.IsNullOrWhiteSpace(request.PlanName) &&
            !string.Equals(subscription.Plan?.Name, request.PlanName.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            var plan = await ResolvePlanAsync(_tenantProvider.CurrentTenantId, request.PlanName.Trim(), null, cancellationToken);
            if (plan is null)
            {
                return BadRequest($"El plan \"{request.PlanName.Trim()}\" no existe o esta inactivo.");
            }

            subscription.PlanId = plan.Id;
            subscription.Plan = plan;
        }

        subscription.StartDate = request.StartDate;
        subscription.EndDate = request.EndDate;
        if (subscription.Status is not SubscriptionStatus.Suspended and not SubscriptionStatus.Cancelled)
        {
            subscription.Status = subscription.EndDate >= today ? SubscriptionStatus.Active : SubscriptionStatus.Expired;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(ToDto(member, subscription, today, await TrainerNamesAsync(cancellationToken)));
    }

    [HttpPost("{id:guid}/suspend")]
    public async Task<ActionResult<MemberDto>> ToggleSuspend(Guid id, CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        var member = await _dbContext.Members
            .Include(m => m.Subscriptions)
                .ThenInclude(subscription => subscription.Plan)
            .SingleOrDefaultAsync(m => m.Id == id && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound();
        }

        var subscription = LatestSubscription(member);
        if (subscription is null)
        {
            return Conflict("El miembro no tiene una mensualidad registrada.");
        }

        var today = _gymClock.Today;
        if (subscription.Status == SubscriptionStatus.Suspended)
        {
            subscription.Status = subscription.EndDate >= today ? SubscriptionStatus.Active : SubscriptionStatus.Expired;
        }
        else
        {
            subscription.Status = SubscriptionStatus.Suspended;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(ToDto(member, subscription, today, await TrainerNamesAsync(cancellationToken)));
    }

    /// <summary>
    /// Asigna un entrenador a varios socios de una vez, o los deja sin entrenador si
    /// <c>trainerId</c> llega nulo. Es lo que hace el bloque "Asignacion de entrenadores".
    /// <para>
    /// Solo propietario y administrador (politica GymAdmin, mas estricta que el TenantStaff del
    /// controlador; las dos tienen que pasar). El entrenador ve la reparticion en la pantalla pero no
    /// la cambia: repartir la cartera de clientes es una decision de administracion, y dejar que un
    /// entrenador se asigne clientes a si mismo es un permiso que nadie pidio.
    /// </para>
    /// </summary>
    [HttpPost("trainer")]
    [Authorize(Policy = "GymAdmin")]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> AssignTrainer(
        AssignTrainerRequest request,
        CancellationToken cancellationToken)
    {
        var memberIds = (request.MemberIds ?? Array.Empty<Guid>()).Distinct().ToList();
        if (memberIds.Count == 0)
        {
            return BadRequest("Selecciona al menos un miembro.");
        }

        var tenantId = _tenantProvider.CurrentTenantId;

        // El entrenador tiene que ser del mismo gimnasio y tener rol Trainer. Users no tiene filtro
        // por tenant, asi que el TenantId va en la condicion a mano: sin el, un id copiado de otro
        // gimnasio quedaria guardado en esta columna.
        if (request.TrainerId is Guid trainerId)
        {
            var isTrainer = await _dbContext.Users.AnyAsync(
                u => u.Id == trainerId && u.TenantId == tenantId && u.Role == Role.Trainer && u.IsActive,
                cancellationToken);

            if (!isTrainer)
            {
                return BadRequest("El entrenador no existe en este gimnasio o no esta activo.");
            }
        }

        // El filtro por tenant hace el resto: un id de otro gimnasio simplemente no aparece, y la
        // cuenta que no cuadra se responde antes de escribir nada.
        var members = await _dbContext.Members
            .Where(m => memberIds.Contains(m.Id) && m.IsActive)
            .Include(m => m.Subscriptions)
                .ThenInclude(s => s.Plan)
            .ToListAsync(cancellationToken);

        if (members.Count != memberIds.Count)
        {
            return NotFound("Alguno de los miembros seleccionados ya no existe.");
        }

        foreach (var member in members)
        {
            member.TrainerId = request.TrainerId;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var today = _gymClock.Today;
        var trainers = await TrainerNamesAsync(cancellationToken);
        return Ok(members
            .OrderBy(m => m.FirstName)
            .ThenBy(m => m.LastName)
            .Select(m => ToDto(m, LatestSubscription(m), today, trainers))
            .ToList());
    }

    /// <summary>
    /// Habilita (o reestablece) el acceso del socio a la app. Recepcion lo hace desde su ficha y le
    /// dicta el codigo del gimnasio, su correo y la contrasena que acaba de escribir.
    /// <para>
    /// Es recepcion quien crea la cuenta y no el socio por su cuenta a proposito. El auto-registro
    /// de HU-01 necesita poder mandar un correo de confirmacion, y hoy IEmailSender solo escribe en
    /// el log: sin eso, un formulario publico de "activar mi cuenta" seria a la vez inutilizable y
    /// una forma de preguntarle a la API si un correo cualquiera es socio de un gimnasio. Aqui
    /// quien pregunta ya esta autenticado dentro de ese gimnasio, asi que no averigua nada nuevo.
    /// </para>
    /// <para>
    /// Es idempotente: llamarlo de nuevo sobre un socio que ya tiene acceso le cambia la contrasena
    /// y le quita cualquier bloqueo por intentos fallidos. Es la via para el socio que la olvido,
    /// que hoy no tiene otra: los correos de recuperacion tampoco se entregan.
    /// </para>
    /// </summary>
    [HttpPost("{id:guid}/access")]
    public async Task<ActionResult<MemberAccessResponse>> GrantAccess(
        Guid id,
        MemberAccessRequest request,
        CancellationToken cancellationToken)
    {
        if (CurrentTrainerId.HasValue)
        {
            return Forbid();
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
        {
            return BadRequest("La contrasena debe tener al menos 8 caracteres.");
        }

        var member = await _dbContext.Members
            .SingleOrDefaultAsync(m => m.Id == id && m.IsActive, cancellationToken);

        if (member is null)
        {
            return NotFound();
        }

        // El correo es opcional en la ficha del socio, pero es con lo que entra: sin el no hay
        // cuenta posible.
        var email = Clean(member.Email)?.ToLowerInvariant();
        if (email is null)
        {
            return Conflict("Este socio no tiene correo registrado y el correo es con lo que entra a la app. Agregalo en su ficha primero.");
        }

        var tenantId = _tenantProvider.CurrentTenantId;
        var gym = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Id == tenantId)
            .Select(g => new { g.Code, g.Name })
            .SingleOrDefaultAsync(cancellationToken);

        var gymCode = gym?.Code;
        if (gymCode is null)
        {
            return Conflict("Este gimnasio todavia no tiene codigo asignado. Contacta al soporte de Gym Assist.");
        }

        var account = await _dbContext.Users
            .SingleOrDefaultAsync(u => u.MemberId == member.Id, cancellationToken);

        var created = account is null;

        // Users.Email es unico en toda la plataforma, no por gimnasio, asi que el choque hay que
        // detectarlo aqui y explicarlo. Si no, SaveChangesAsync revienta con un error de indice
        // que no le dice nada a recepcion.
        // Guid.Empty nunca es el id de una cuenta real (todas salen de Guid.NewGuid), asi que
        // cuando todavia no hay cuenta la condicion se reduce a "?este correo ya esta tomado?".
        var accountId = account?.Id ?? Guid.Empty;
        var emailTaken = await _dbContext.Users
            .AnyAsync(u => u.Email == email && u.Id != accountId, cancellationToken);

        if (emailTaken)
        {
            return Conflict("Ya existe una cuenta con este correo. Si el socio tambien es parte del personal, usa un correo distinto para su ficha de socio.");
        }

        if (account is null)
        {
            account = new User
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                MemberId = member.Id,
                Email = email,
                FullName = member.FullName,
                Role = Role.Client,
                PasswordHash = string.Empty
            };
            _dbContext.Users.Add(account);
        }
        else
        {
            // La ficha manda: si cambiaron el correo o el nombre del socio, la cuenta los sigue.
            account.Email = email;
            account.FullName = member.FullName;
        }

        account.IsActive = true;
        account.FailedLoginAttempts = 0;
        account.LockoutEndsAt = null;
        account.PasswordHash = _passwordHasher.HashPassword(account, request.Password);
        // Contrasena nueva: cualquier sesion abierta con la anterior queda cerrada.
        if (!created)
        {
            account.SessionVersion++;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var baseUrl = (_configuration["Frontend:BaseUrl"] ?? string.Empty).TrimEnd('/');
        var loginUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://gymassist.online/app" : baseUrl;
        var rendered = GymEmailTemplates.BuildMemberAccessActivated(
            member.FullName,
            gym!.Name,
            gymCode,
            loginUrl,
            isReset: !created);

        try
        {
            await _emailSender.SendAsync(
                new EmailMessage(
                    email,
                    rendered.Subject,
                    rendered.HtmlBody,
                    rendered.TextBody),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "No se pudo enviar el correo de activacion de acceso al socio {MemberId} ({Email}).",
                member.Id,
                email);
        }

        return Ok(new MemberAccessResponse(email, gymCode, created));
    }

    /// <summary>
    /// Los nombres del personal del gimnasio, para resolver el entrenador de cada socio en una sola
    /// consulta en lugar de una por fila. No se filtra a rol Trainer: si a alguien le cambiaran el rol
    /// despues de haberle asignado clientes, la etiqueta seguiria diciendo quien es en lugar de
    /// quedarse en blanco. Las cuentas de socio quedan fuera porque pueden ser cientos y ninguna puede
    /// ser entrenador de nadie.
    /// </summary>
    private async Task<Dictionary<Guid, string>> TrainerNamesAsync(CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;
        return await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.Role != Role.Client)
            .ToDictionaryAsync(u => u.Id, u => u.FullName, cancellationToken);
    }

    private static Subscription? LatestSubscription(Member member) =>
        member.Subscriptions
            .OrderByDescending(subscription => subscription.EndDate)
            .ThenByDescending(subscription => subscription.CreatedAt)
            .FirstOrDefault();

    /// <summary>
    /// El plan por nombre, sin distinguir mayusculas. Si no existe solo se crea cuando llega un precio:
    /// antes cualquier nombre mal escrito ("Mensaul") creaba un plan real a $0 que aparecia en la lista
    /// de todos. Sin precio (cambio de plan desde la mensualidad) devuelve null y el llamador responde 400.
    /// </summary>
    private async Task<Plan?> ResolvePlanAsync(Guid tenantId, string planName, decimal? price, CancellationToken cancellationToken)
    {
        var lowered = planName.ToLower();
        var plan = await _dbContext.Plans
            .Where(p => p.Name.ToLower() == lowered)
            .OrderByDescending(p => p.IsActive)
            .FirstOrDefaultAsync(cancellationToken);

        if (plan is null)
        {
            if (price is not decimal listPrice || listPrice <= 0m)
            {
                return null;
            }

            plan = new Plan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = planName,
                Price = listPrice,
                Currency = "COP",
                DurationDays = DurationForPlanName(planName),
                IsActive = true
            };
            _dbContext.Plans.Add(plan);
        }
        else if (price is decimal value && value > 0m && plan.Price == 0m)
        {
            plan.Price = value;
        }

        return plan;
    }

    private static bool TryParsePaymentStatus(string value, out PaymentStatus status)
    {
        switch (value.Trim().ToLowerInvariant())
        {
            case "paid":
                status = PaymentStatus.Paid;
                return true;
            case "pending":
                status = PaymentStatus.Pending;
                return true;
            default:
                status = PaymentStatus.Pending;
                return false;
        }
    }

    private static int DurationForPlanName(string name) => name.Trim().ToLowerInvariant() switch
    {
        "diario" => 1,
        "semanal" => 7,
        "quincenal" => 15,
        "mensual" => 30,
        "trimestral" => 90,
        "semestral" => 180,
        "anual" => 365,
        "vip" => 30,
        _ => 30
    };

    private static (string FirstName, string LastName) SplitName(string fullName)
    {
        var parts = fullName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            >= 2 => (parts[0], parts[1]),
            1 => (parts[0], string.Empty),
            _ => (fullName, string.Empty)
        };
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private MemberDto ToDto(
        Member member,
        Subscription? subscription,
        DateOnly today,
        IReadOnlyDictionary<Guid, string> trainers)
    {
        var bodyMetrics = new MemberBodyMetricsDto(
            member.HeightCm, member.WeightKg, member.ChestCm, member.ArmCm, member.WaistCm, member.HipCm, member.LegCm);

        var trainerName = member.TrainerId is Guid trainerId && trainers.TryGetValue(trainerId, out var name)
            ? name
            : null;

        if (subscription is null)
        {
            return new MemberDto(
                member.Id, member.FullName, member.Email, member.Phone, member.Gender,
                member.BirthDate, member.Age,
                null, null, null, null, 0,
                MemberStatus.Pending.ToString(),
                _membershipStatusService.GetVisualColor(MemberStatus.Pending),
                _membershipStatusService.GetTailwindClass(MemberStatus.Pending),
                bodyMetrics,
                member.TrainerId, trainerName, member.CreatedAt);
        }

        var status = _membershipStatusService.GetStatus(subscription.EndDate, today, subscription.Status);
        var daysToExpire = _membershipStatusService.GetDaysToExpire(subscription.EndDate, today);

        return new MemberDto(
            member.Id, member.FullName, member.Email, member.Phone, member.Gender,
            member.BirthDate, member.Age,
            subscription.PlanId, subscription.Plan?.Name,
            subscription.StartDate, subscription.EndDate, daysToExpire,
            status.ToString(),
            _membershipStatusService.GetVisualColor(status),
            _membershipStatusService.GetTailwindClass(status),
            bodyMetrics,
            member.TrainerId, trainerName, member.CreatedAt);
    }
}
