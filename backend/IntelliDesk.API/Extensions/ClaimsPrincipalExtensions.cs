using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using IntelliDesk.Application.Exceptions;

namespace IntelliDesk.API.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static int GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        if (!int.TryParse(raw, out var userId))
            throw new UnauthorizedException("User identifier claim is missing or invalid.");

        return userId;
    }

    public static string GetUserRole(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.Role)
            ?? user.FindFirstValue("role")
            ?? throw new UnauthorizedException("User role claim is missing.");
    }

    public static string? GetClientIpAddress(this HttpRequest request, HttpContext httpContext)
    {
        var forwardedFor = request.Headers["X-Forwarded-For"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(forwardedFor))
        {
            return forwardedFor.Split(',')[0].Trim();
        }

        return httpContext.Connection.RemoteIpAddress?.ToString();
    }
}
