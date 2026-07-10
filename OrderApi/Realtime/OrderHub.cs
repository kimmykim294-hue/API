using Microsoft.AspNetCore.SignalR;

namespace OrderApi.Realtime;

public class OrderHub : Hub
{
    private readonly IRealtimeAudienceResolver _audienceResolver;
    private readonly ILogger<OrderHub> _logger;

    public OrderHub(
        IRealtimeAudienceResolver audienceResolver,
        ILogger<OrderHub> logger)
    {
        _audienceResolver = audienceResolver;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user?.Identity?.IsAuthenticated == true)
        {
            var groups = await _audienceResolver.ResolveConnectionGroupsAsync(user, Context.ConnectionAborted);
            foreach (var group in groups)
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, group, Context.ConnectionAborted);
            }
        }
        else
        {
            _logger.LogWarning("SignalR connection attempted without an authenticated user.");
        }

        await base.OnConnectedAsync();
    }
}
