using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class OrderNotificationsEndpoints
{
    public static void MapOrderNotificationsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/notifications")
            .WithTags("Notifications")
            .RequireAuthorization();

        group.MapGet("/me", async (
            bool? unreadOnly,
            string? search,
            IOrderNotificationService notificationService) =>
        {
            var result = await notificationService.GetMyNotificationsAsync(unreadOnly, search);

            return result.IsSuccess
                ? Results.Ok(result.Data)
                : Results.BadRequest(result.ErrorMessage);
        });

        group.MapGet("/me/count", async (
            bool? unreadOnly,
            IOrderNotificationService notificationService) =>
        {
            var result = await notificationService.GetMyNotificationCountAsync(unreadOnly);
            return result.IsSuccess
                ? Results.Ok(new { count = result.Data })
                : Results.BadRequest(result.ErrorMessage);
        });

        group.MapPost("/{id:int}/read", async (int id, IOrderNotificationService notificationService) =>
        {
            var result = await notificationService.MarkAsReadAsync(id);
            return result.Type switch
            {
                ServiceResultType.Success => Results.Ok("Success"),
                ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                _ => Results.BadRequest(result.ErrorMessage)
            };
        });
    }
}
