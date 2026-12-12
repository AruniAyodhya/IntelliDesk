using IntelliDesk.Domain.Entities;

namespace IntelliDesk.Application.Interfaces;

public interface IJwtTokenGenerator
{
    string GenerateToken(User user);
}
