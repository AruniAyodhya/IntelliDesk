using IntelliDesk.Application.DTOs.Notifications;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Services;

public class NotificationService : INotificationService
{
    private readonly AppDbContext _db;

    public NotificationService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetUserNotificationsAsync(
        int currentUserId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == currentUserId)
            .OrderByDescending(n => n.CreatedAt)
            .Select(n => new NotificationDto
            {
                NotificationId = n.NotificationId,
                TicketId = n.TicketId,
                Type = n.Type,
                Message = n.Message,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt,
                ReadAt = n.ReadAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<NotificationDto> MarkAsReadAsync(
        long notificationId,
        int currentUserId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId, cancellationToken)
            ?? throw new NotFoundException($"Notification with ID {notificationId} was not found.");

        if (notification.UserId != currentUserId)
            throw new ForbiddenException("You do not have permission to update this notification.");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return new NotificationDto
        {
            NotificationId = notification.NotificationId,
            TicketId = notification.TicketId,
            Type = notification.Type,
            Message = notification.Message,
            IsRead = notification.IsRead,
            CreatedAt = notification.CreatedAt,
            ReadAt = notification.ReadAt
        };
    }
}
