using Fms.Notifications.Data;
using Fms.Notifications.Endpoints;
using Fms.Shared.Interfaces;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Fms.Notifications;

public static class NotificationsModule
{
    public static void AddNotifications(this IServiceCollection services)
    {
        services.AddSingleton<INotificationSender, NotificationSender>();
        services.AddSingleton<NotificationAccess>();
        services.AddSingleton<NotificationReader>();
        services.AddSingleton<NotificationReadStore>();
    }

    public static void MapNotifications(this IEndpointRouteBuilder routes) => routes.MapNotificationEndpoints();
}
