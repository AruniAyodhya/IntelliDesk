using IntelliDesk.API.Extensions;
using IntelliDesk.Application.DTOs.Profile;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ProfileController : ControllerBase
{
    private const long MaxAvatarBytes = 2 * 1024 * 1024; // 2 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public ProfileController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfileDto>> GetProfile(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("User profile not found.");

        return Ok(MapToDto(user));
    }

    [HttpPut]
    [ProducesResponseType(typeof(ProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProfileDto>> UpdateProfile(
        [FromBody] UpdateProfileRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var user = await _db.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("User profile not found.");

        var trimmedName = request.FullName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
            throw new BusinessRuleException("Full name is required.");

        user.FullName = trimmedName;

        if (!string.IsNullOrWhiteSpace(request.NewPassword))
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword))
                throw new BusinessRuleException("Current password is required to set a new password.");

            if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
                throw new BusinessRuleException("Current password is incorrect.");

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user.UserId,
            Action = "PROFILE_UPDATED",
            EntityType = "User",
            EntityId = user.UserId.ToString(),
            Details = $"User '{user.Email}' updated their profile.",
            IpAddress = Request.GetClientIpAddress(HttpContext),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(MapToDto(user));
    }

    [HttpPost("avatar")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UploadAvatar(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            throw new BusinessRuleException("Please select an image file to upload.");

        if (file.Length > MaxAvatarBytes)
            throw new BusinessRuleException("Profile photo size must not exceed 2 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            throw new BusinessRuleException("Invalid image format. Allowed formats: .jpg, .jpeg, .png, .webp.");

        var userId = User.GetUserId();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException("User profile not found.");

        var webRoot = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
        var avatarsDir = Path.Combine(webRoot, "uploads", "avatars");
        Directory.CreateDirectory(avatarsDir);

        var fileName = $"{userId}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var physicalPath = Path.Combine(avatarsDir, fileName);

        await using (var stream = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream, cancellationToken);
        }

        user.ProfilePictureUrl = $"/uploads/avatars/{fileName}";

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user.UserId,
            Action = "AVATAR_UPDATED",
            EntityType = "User",
            EntityId = user.UserId.ToString(),
            Details = $"User '{user.Email}' updated their profile picture.",
            IpAddress = Request.GetClientIpAddress(HttpContext),
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new { profilePictureUrl = user.ProfilePictureUrl });
    }

    private static ProfileDto MapToDto(User user) => new()
    {
        UserId = user.UserId,
        EmployeeNo = user.EmployeeNo,
        FullName = user.FullName,
        Email = user.Email,
        Role = user.Role.RoleName,
        DepartmentName = user.Department.Name,
        ProfilePictureUrl = user.ProfilePictureUrl
    };
}
