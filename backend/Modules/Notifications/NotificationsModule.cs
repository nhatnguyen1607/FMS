using Fms.Notifications.Data;
using Fms.Shared.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Notifications;

public static class NotificationsModule
{
    public static void AddNotifications(this IServiceCollection services) =>
        services.AddSingleton<INotificationSender, NotificationSender>();
}
