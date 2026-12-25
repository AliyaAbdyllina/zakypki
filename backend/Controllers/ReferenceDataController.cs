using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class ReferenceDataController(AppDbContext db) : ControllerBase
{
    [HttpGet("materials")]
    public async Task<IActionResult> Materials(CancellationToken cancellationToken) =>
        Ok(await db.Materials.AsNoTracking().OrderBy(x => x.Id).Select(x => new { x.Id, x.Name }).ToArrayAsync(cancellationToken));

    [Authorize(Roles = UserRoles.SupplyEmployee + "," + UserRoles.SupplyManager)]
    [HttpGet("users")]
    public async Task<IActionResult> Specialists([FromQuery] string? role, CancellationToken cancellationToken)
    {
        if (role != UserRoles.PurchasingSpecialist)
            return Problem(statusCode: 400, title: "Укажите role=PurchasingSpecialist");
        return Ok(await db.Users.AsNoTracking().Where(x => x.Role == role).OrderBy(x => x.Id)
            .Select(x => new { x.Id, x.FullName }).ToArrayAsync(cancellationToken));
    }
}
