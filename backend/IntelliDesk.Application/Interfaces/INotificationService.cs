using IntelliDesk.Application.DTOs.Notifications;

namespace IntelliDesk.Application.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetUserNotificationsAsync(
        int currentUserId,
        CancellationToken cancellationToken = default);

    Task<NotificationDto> MarkAsReadAsync(
        long notificationId,
        int currentUserId,
        CancellationToken cancellationToken = default);
}
