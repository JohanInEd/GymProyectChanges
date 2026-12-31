using System.Security.Cryptography;
using GymSaaS.Application.Abstractions;
using GymSaaS.Application.DTOs.Gym;
using GymSaaS.Domain.Common;
using GymSaaS.Domain.Entities;
using GymSaaS.Domain.Enums;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GymSaaS.API.Controllers;

[ApiController]
[Route("api/gym")]
[Authorize(Policy = "TenantStaff")]
public sealed class GymProfileController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;
    private readonly ITenantProvider _tenantProvider;
    private readonly ISubscriptionAccessService _accessService;

    public GymProfileController(
        GymSaaSDbContext dbContext,
        ITenantProvider tenantProvider,
        ISubscriptionAccessService accessService)
    {
        _dbContext = dbContext;
        _tenantProvider = tenantProvider;
        _accessService = accessService;
    }

    [HttpGet]
    public async Task<ActionResult<GymProfileDto>> Get(CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;
        var gym = await _dbContext.Gyms
            .AsNoTracking()
            .SingleOrDefaultAsync(g => g.Id == tenantId, cancellationToken);
        if (gym is null)
        {
            return NotFound();
        }

        var owner = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.TenantId == tenantId && u.Role == Role.Owner)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var logoHash = await _dbContext.GymLogos
            .AsNoTracking()
            .Where(l => l.GymId == tenantId)
            .Select(l => l.ContentHash)
            .SingleOrDefaultAsync(cancellationToken);

        var access = await _accessService.GetAccessAsync(tenantId, cancellationToken);
        return Ok(ToDto(gym, owner?.FullName, owner?.Email, owner?.Role, access, logoHash));
    }

    [HttpPut]
    [Authorize(Policy = "GymAdmin")]
    public async Task<ActionResult<GymProfileDto>> Update(UpdateGymProfileRequest request, CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;
        var gym = await _dbContext.Gyms.SingleOrDefaultAsync(g => g.Id == tenantId, cancellationToken);
        if (gym is null)
        {
            return NotFound();
        }

        if (!string.IsNullOrWhiteSpace(request.GymName)) gym.Name = request.GymName.Trim();
        if (request.Country is not null) gym.Country = string.IsNullOrWhiteSpace(request.Country) ? null : request.Country.Trim();
        if (request.City is not null) gym.City = string.IsNullOrWhiteSpace(request.City) ? null : request.City.Trim();
        if (request.Phone is not null) gym.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();

        var owner = await _dbContext.Users
            .Where(u => u.TenantId == tenantId && u.Role == Role.Owner)
            .OrderBy(u => u.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (owner is not null && !string.IsNullOrWhiteSpace(request.AdminName))
        {
            owner.FullName = request.AdminName.Trim();
        }

        await _dbContext.SaveChangesAsync(cancellationToken);

        var logoHash = await _dbContext.GymLogos
            .AsNoTracking()
            .Where(l => l.GymId == tenantId)
            .Select(l => l.ContentHash)
            .SingleOrDefaultAsync(cancellationToken);

        var access = await _accessService.GetAccessAsync(tenantId, cancellationToken);
        return Ok(ToDto(gym, owner?.FullName, owner?.Email, owner?.Role, access, logoHash));
    }

    [HttpPut("logo")]
    [Authorize(Policy = "GymAdmin")]
    [RequestSizeLimit(GymLogoRules.MaxRequestBytes)]
    public async Task<ActionResult<GymLogoResponse>> UploadLogo(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest("Selecciona una imagen para el logo.");
        }

        if (file.Length > GymLogoRules.MaxBytes)
        {
            return BadRequest($"El logo no puede superar {GymLogoRules.MaxBytes / 1024} KB. Formatos: JPG, PNG, WebP.");
        }

        var tenantId = _tenantProvider.CurrentTenantId;
        var gymCode = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Id == tenantId)
            .Select(g => g.Code)
            .SingleOrDefaultAsync(cancellationToken);
        if (gymCode is null)
        {
            return NotFound();
        }

        await using var stream = new MemoryStream((int)Math.Min(file.Length, GymLogoRules.MaxBytes));
        await file.CopyToAsync(stream, cancellationToken);
        var bytes = stream.ToArray();

        var error = GymLogoRules.Validate(file.ContentType, bytes);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var contentType = ExerciseMediaRules.NormalizeContentType(file.ContentType)!;
        var contentHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var now = DateTimeOffset.UtcNow;

        var existing = await _dbContext.GymLogos
            .SingleOrDefaultAsync(l => l.GymId == tenantId, cancellationToken);

        if (existing is null)
        {
            _dbContext.GymLogos.Add(new GymLogo
            {
                GymId = tenantId,
                ContentType = contentType,
                ContentHash = contentHash,
                Bytes = bytes,
                UpdatedAt = now
            });
        }
        else
        {
            existing.ContentType = contentType;
            existing.ContentHash = contentHash;
            existing.Bytes = bytes;
            existing.UpdatedAt = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return Ok(new GymLogoResponse(GymLogoRules.PublicUrl(gymCode, contentHash)));
    }

    [HttpDelete("logo")]
    [Authorize(Policy = "GymAdmin")]
    public async Task<IActionResult> DeleteLogo(CancellationToken cancellationToken)
    {
        var tenantId = _tenantProvider.CurrentTenantId;
        await _dbContext.GymLogos
            .Where(l => l.GymId == tenantId)
            .ExecuteDeleteAsync(cancellationToken);

        return NoContent();
    }

    private static GymProfileDto ToDto(
        Domain.Entities.Gym gym,
        string? adminName,
        string? adminEmail,
        Role? adminRole,
        TenantAccess access,
        string? logoHash) =>
        new(
            gym.Name,
            gym.Code,
            gym.Country,
            gym.City,
            gym.Phone,
            gym.Email,
            gym.SubscriptionPlan,
            gym.ApprovalStatus.ToString(),
            gym.TrialEndsAt,
            gym.EmailVerified,
            adminName ?? string.Empty,
            adminEmail ?? string.Empty,
            (adminRole ?? Role.Owner).ToString().ToLowerInvariant(),
            access.IsReadOnly ? "readOnly" : "full",
            access.Reason,
            access.EndDate,
            GymLogoRules.PublicUrl(gym.Code, logoHash));
}
