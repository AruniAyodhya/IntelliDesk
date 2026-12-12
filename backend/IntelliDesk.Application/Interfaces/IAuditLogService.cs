using IntelliDesk.Application.DTOs.Audit;
using IntelliDesk.Application.DTOs.Common;

namespace IntelliDesk.Application.Interfaces;

public interface IAuditLogService
{
    Task<PagedResult<AuditLogDto>> GetAuditLogsAsync(
        AuditLogQuery query,
        CancellationToken cancellationToken = default);
}
