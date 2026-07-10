using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class ScopeRequestNotificationsEndpoints
{
    public static void MapScopeRequestNotificationsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/notifications/scope-requests")
            .WithTags("ScopeRequestNotifications")
            .RequireAuthorization();

        group.MapGet("/me", async (
            bool? unreadOnly,
            IScopeRequestNotificationService notificationService) =>
        {
            var notifications = await notificationService.GetMyNotificationsAsync(unreadOnly);
            return Results.Ok(notifications);
        });

        group.MapGet("/me/count", async (
            bool? unreadOnly,
            IScopeRequestNotificationService notificationService) =>
        {
            var count = await notificationService.GetMyNotificationCountAsync(unreadOnly);
            return Results.Ok(new { count });
        });

        group.MapPost("/{id:int}/read", async (
            int id,
            IScopeRequestNotificationService notificationService) =>
        {
            await notificationService.MarkScopeRequestAsReadAsync(id);
            return Results.Ok("Success");
        });
    }
}
