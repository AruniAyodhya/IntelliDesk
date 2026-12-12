using IntelliDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly AppDbContext _db;

    public UsersController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet("support-agents")]
    [Authorize(Roles = "IT_Support,Admin")]
    public async Task<IActionResult> GetSupportAgents(CancellationToken cancellationToken)
    {
        var agents = await _db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Where(u => u.IsActive && (u.Role.RoleName == "IT_Support" || u.Role.RoleName == "Admin"))
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.UserId,
                u.FullName,
                u.Email,
                RoleName = u.Role.RoleName
            })
            .ToListAsync(cancellationToken);

        return Ok(agents);
    }
}
