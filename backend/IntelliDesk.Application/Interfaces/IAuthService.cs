using IntelliDesk.Application.DTOs.Auth;

namespace IntelliDesk.Application.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken cancellationToken = default);
}
