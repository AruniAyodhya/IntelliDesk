using IntelliDesk.Application.DTOs.Auth;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public AuthService(AppDbContext db, IJwtTokenGenerator jwtTokenGenerator)
    {
        _db = db;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<LoginResponse> LoginAsync(
        LoginRequest request,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var truncatedIp = Truncate(ipAddress, 45);

        var user = await _db.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            var reason = user is null
                ? $"Failed login attempt for unknown email '{normalizedEmail}'."
                : !user.IsActive
                    ? $"Failed login attempt for inactive user '{normalizedEmail}'."
                    : $"Failed login attempt with invalid password for '{normalizedEmail}'.";

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = user?.UserId,
                Action = "LOGIN_FAILED",
                EntityType = "User",
                EntityId = Truncate(user?.UserId.ToString() ?? normalizedEmail, 50)!,
                Details = reason,
                IpAddress = truncatedIp,
                CreatedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(cancellationToken);

            throw new UnauthorizedException("Invalid email or password.");
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = user.UserId,
            Action = "LOGIN_SUCCESS",
            EntityType = "User",
            EntityId = user.UserId.ToString(),
            Details = $"User '{user.Email}' logged in with role '{user.Role.RoleName}'.",
            IpAddress = truncatedIp,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(cancellationToken);

        var token = _jwtTokenGenerator.GenerateToken(user);

        return new LoginResponse
        {
            Token = token,
            UserId = user.UserId,
            EmployeeNo = user.EmployeeNo,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role.RoleName,
            ProfilePictureUrl = user.ProfilePictureUrl
        };
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value.Length <= maxLength ? value : value[..maxLength];
    }
}
