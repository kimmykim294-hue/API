namespace OrderApi.Middleware;

public class RejectUnmatchedApiRequestsMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RejectUnmatchedApiRequestsMiddleware> _logger;

    public RejectUnmatchedApiRequestsMiddleware(
        RequestDelegate next,
        ILogger<RejectUnmatchedApiRequestsMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) &&
            context.GetEndpoint() == null)
        {
            _logger.LogWarning(
                "Rejected unmatched API request before auth. Method={Method}, Path={Path}, RemoteIp={RemoteIp}, ForwardedFor={ForwardedFor}, Origin={Origin}, Referer={Referer}, UserAgent={UserAgent}, TraceId={TraceId}",
                context.Request.Method,
                context.Request.Path,
                context.Connection.RemoteIpAddress?.ToString() ?? "(unknown)",
                context.Request.Headers["X-Forwarded-For"].ToString(),
                context.Request.Headers.Origin.ToString(),
                context.Request.Headers.Referer.ToString(),
                context.Request.Headers.UserAgent.ToString(),
                context.TraceIdentifier);

            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                error = "endpoint_not_found",
                detail = $"No API endpoint matches {context.Request.Method} {context.Request.Path}.",
                traceId = context.TraceIdentifier
            });
            return;
        }

        await _next(context);
    }
}
