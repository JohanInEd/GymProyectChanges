using System.Security.Claims;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Staff;
using GymSaaS.Application.Email;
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
[Route("api/staff")]
[Authorize(Policy = "TenantStaff")]
public sealed class StaffController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;
    private readonly ILogger<StaffController> _logger;

    public StaffController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        IPasswordHasher<User> passwordHasher,
        IEmailSender emailSender,
        IConfiguration configuration,
        ILogger<StaffController> logger)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _passwordHasher = passwordHasher;
        _emailSender = emailSender;
        _configuration = configuration;
        _logger = logger;
    }

    private Guid CurrentUserId =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    private bool CurrentUserCanManage =>
        User.IsInRole(Role.Owner.ToString()) || User.IsInRole(Role.Admin.ToString());

    /// <summary>El propietario maneja cualquier rol; el administrador solo recepcion y entrenadores.</summary>
    private bool CanManageRole(Role role) =>
        User.IsInRole(Role.Owner.ToString()) || role is Role.Reception or Role.Trainer;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StaffUserDto>>> GetAll(CancellationToken cancellationToken)
    {
        // Users are intentionally not tenant-query-filtered (login resolves tenant from email),
        // so scope the listing to the caller's tenant explicitly.
        // Solo personal: las cuentas de socio viven en la misma tabla, pero se gestionan desde la
        // ficha del cliente. Sin este filtro la pantalla de Usuarios acabaria listando a todos los
        // socios del gimnasio junto al personal, y ademas ofreciendo desactivarlos desde ahi.
        var tenantId = _tenantProvider.CurrentTenantId;
        var users = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.Role != Role.Client)
            .OrderBy(u => u.FullName)
            .Select(u => new StaffUserDto(u.Id, u.FullName, u.Email, u.Role.ToString().ToLowerInvariant(), u.IsActive))
            .ToListAsync(cancellationToken);

        return Ok(users);
    }

    [HttpPost]
    public async Task<ActionResult<StaffUserDto>> Create(CreateStaffRequest request, CancellationToken cancellationToken)
    {
        if (!CurrentUserCanManage)
        {
            return Forbid();
        }

        var name = (request.Name ?? string.Empty).Trim();
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest("El nombre es obligatorio.");
        }

        if (!Enum.TryParse<Role>(request.Role, ignoreCase: true, out var role))
        {
            return BadRequest("El rol no es valido.");
        }

        // Esta pantalla crea personal del gimnasio. Role.Client no se acepta aqui: una cuenta de
        // socio tiene que quedar apuntando a su ficha (User.MemberId), y creada desde aca quedaria
        // sin ninguna, es decir alguien que entra a la app y no tiene mensualidad, pagos ni
        // progreso que mostrar. El acceso del socio se habilita en POST /api/members/{id}/access.
        // Enum.TryParse tambien acepta el numero ("4"), asi que el filtro va sobre el valor ya
        // convertido, no sobre el texto recibido.
        if (role == Role.Client)
        {
            return BadRequest("El acceso de los socios se habilita desde su ficha, no desde Usuarios.");
        }

        // Solo el propietario crea propietarios y administradores. Un administrador que pudiera crear
        // un Owner podia luego desactivar al dueño real y quedarse con el gimnasio.
        if (!CanManageRole(role))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Solo el propietario puede crear cuentas de propietario o administrador.");
        }

        if (string.IsNullOrEmpty(request.Password) || request.Password.Length < 8)
        {
            return BadRequest("La contrasena debe tener al menos 8 caracteres.");
        }

        var emailTaken = await _dbContext.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (emailTaken)
        {
            return Conflict("Ya existe una cuenta con este correo.");
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            TenantId = _tenantProvider.CurrentTenantId,
            Email = email,
            FullName = name,
            Role = role,
            IsActive = true,
            PasswordHash = string.Empty
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        _dbContext.Users.Add(user);
        await _dbContext.SaveChangesAsync(cancellationToken);

        var gymName = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Id == user.TenantId)
            .Select(g => g.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "Tu gimnasio";

        var roleLabelEs = role switch
        {
            Role.Owner => "Propietario",
            Role.Admin => "Administrador",
            Role.Reception => "Recepción",
            Role.Trainer => "Entrenador",
            _ => role.ToString()
        };

        var baseUrl = (_configuration["Frontend:BaseUrl"] ?? string.Empty).TrimEnd('/');
        var loginUrl = string.IsNullOrWhiteSpace(baseUrl) ? "https://gymassist.online/app" : baseUrl;
        var rendered = GymEmailTemplates.BuildStaffWelcome(user.FullName, roleLabelEs, gymName, loginUrl);

        try
        {
            await _emailSender.SendAsync(
                new EmailMessage(
                    user.Email,
                    rendered.Subject,
                    rendered.HtmlBody,
                    rendered.TextBody,
                    IdempotencyKey: $"staff-welcome-{user.Id:N}"),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "No se pudo enviar el correo de bienvenida al miembro del equipo {UserId} ({Email}).",
                user.Id,
                user.Email);
        }

        return Ok(new StaffUserDto(user.Id, user.FullName, user.Email, user.Role.ToString().ToLowerInvariant(), user.IsActive));
    }

    [HttpPost("{id:guid}/toggle")]
    public async Task<ActionResult<StaffUserDto>> Toggle(Guid id, CancellationToken cancellationToken)
    {
        if (!CurrentUserCanManage)
        {
            return Forbid();
        }

        if (id == CurrentUserId)
        {
            return Conflict("No puedes desactivar tu propia cuenta.");
        }

        // Igual que en GetAll, las cuentas de socio quedan fuera: se ven y se manejan desde la
        // ficha del cliente. Sin este filtro seguirian siendo alcanzables por id aunque ya no
        // aparezcan en la lista.
        var tenantId = _tenantProvider.CurrentTenantId;
        var user = await _dbContext.Users.SingleOrDefaultAsync(
            u => u.Id == id && u.TenantId == tenantId && u.Role != Role.Client,
            cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        if (!CanManageRole(user.Role))
        {
            return StatusCode(StatusCodes.Status403Forbidden, "Solo el propietario puede activar o desactivar a un propietario o administrador.");
        }

        user.IsActive = !user.IsActive;
        // Desactivar tiene que cerrar la sesion abierta ya, no 12 horas despues cuando venza el token.
        user.SessionVersion++;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return Ok(new StaffUserDto(user.Id, user.FullName, user.Email, user.Role.ToString().ToLowerInvariant(), user.IsActive));
    }
}
