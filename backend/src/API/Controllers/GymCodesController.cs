using GymSaaS.Application.DTOs.Gym;
using GymSaaS.Domain.Common;
using GymSaaS.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace GymSaaS.API.Controllers;

/// <summary>
/// Validacion publica del codigo de gimnasio, el paso previo al login del socio.
/// Anonimo por necesidad (ocurre antes de que exista sesion o tenant) y limitado por IP con la
/// misma politica que el login y los codigos de invitacion: sin ese limite, recorrer los 10.000
/// codigos posibles y quedarse con el directorio de gimnasios de la plataforma seria cuestion de
/// minutos. El codigo esta pensado para estar pegado en la recepcion, asi que no es un secreto,
/// pero eso no es razon para regalar la lista completa.
/// </summary>
[ApiController]
[Route("api/gym-codes")]
[AllowAnonymous]
[EnableRateLimiting("auth")]
public sealed class GymCodesController : ControllerBase
{
    private readonly GymSaaSDbContext _dbContext;

    public GymCodesController(GymSaaSDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("{code}")]
    public async Task<ActionResult<ValidateGymCodeResponse>> Validate(string code, CancellationToken cancellationToken)
    {
        var normalized = GymCodeRules.Normalize(code);
        if (normalized is null)
        {
            return Ok(new ValidateGymCodeResponse(false, null, null));
        }

        // Proyeccion sin Bytes: solo lee el hash del logo para armar la URL versionada.
        var gym = await _dbContext.Gyms
            .AsNoTracking()
            .Where(g => g.Code == normalized && g.IsActive)
            .Select(g => new
            {
                g.Name,
                g.City,
                g.Code,
                LogoHash = _dbContext.GymLogos
                    .Where(l => l.GymId == g.Id)
                    .Select(l => l.ContentHash)
                    .SingleOrDefault()
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (gym is null)
        {
            return Ok(new ValidateGymCodeResponse(false, null, null));
        }

        // Solo nombre, ciudad y URL del logo: lo justo para que el socio confirme que es su gimnasio.
        return Ok(new ValidateGymCodeResponse(
            true,
            gym.Name,
            gym.City,
            GymLogoRules.PublicUrl(gym.Code, gym.LogoHash)));
    }

    [HttpGet("{code}/logo")]
    public async Task<IActionResult> Logo(string code, [FromQuery] string? v, CancellationToken cancellationToken)
    {
        var normalized = GymCodeRules.Normalize(code);
        if (normalized is null)
        {
            return NotFound();
        }

        var logo = await _dbContext.GymLogos
            .AsNoTracking()
            .Where(l => l.Gym.Code == normalized && l.Gym.IsActive)
            .Select(l => new { l.Bytes, l.ContentType, l.ContentHash })
            .SingleOrDefaultAsync(cancellationToken);

        if (logo is null)
        {
            return NotFound();
        }

        // Con ?v= coincidente se cachea un ano como inmutable; sin version se permite revalidar por ETag
        // para que un cambio de logo nunca quede congelado en el navegador.
        Response.Headers.CacheControl = string.Equals(v, logo.ContentHash, StringComparison.OrdinalIgnoreCase)
            ? "public, max-age=31536000, immutable"
            : "public, max-age=300, must-revalidate";

        return File(
            logo.Bytes,
            logo.ContentType,
            lastModified: null,
            entityTag: new EntityTagHeaderValue($"\"{logo.ContentHash}\""));
    }
}
