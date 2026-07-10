using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using OrderApi.Services.Interfaces;

namespace OrderApi.Middleware;

public class InactivityTimeoutMiddleware
{
    private const string OrderHubPath = "/hubs/order";
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(20);
    private readonly RequestDelegate _next;
    private readonly TimeSpan _inactivityTimeout;

    public InactivityTimeoutMiddleware(RequestDelegate next, IConfiguration configuration)
    {
        _next = next;
        var timeoutMinutes = Math.Max(1, configuration.GetValue("Authorization:IdleTimeoutMinutes", 20));
        _inactivityTimeout = TimeSpan.FromMinutes(timeoutMinutes);
    }

    public async Task InvokeAsync(HttpContext context, IUserActivityService userActivityService)
    {
        if (context.GetEndpoint() == null)
        {
            await _next(context);
            return;
        }

        if (context.User?.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var authUserKey = ResolveAuthUserKey(context.User);
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            await WriteUnauthorizedAsync(context, "Authenticated user key was not found.");
            return;
        }

        var tokenFingerprint = ResolveTokenFingerprint(context);
        if (string.IsNullOrWhiteSpace(tokenFingerprint))
        {
            await WriteUnauthorizedAsync(context, "Authenticated token fingerprint was not found.");
            return;
        }

        var result = await userActivityService.CheckAndTouchAsync(
            authUserKey,
            tokenFingerprint,
            _inactivityTimeout,
            context.RequestAborted);
        if (result == UserActivityCheckResult.Expired)
        {
            await WriteUnauthorizedAsync(context, "Session expired due to inactivity.");
            return;
        }

        if (result == UserActivityCheckResult.InvalidUser)
        {
            await WriteUnauthorizedAsync(context, "Authenticated user key was invalid.");
            return;
        }

        await _next(context);
    }

    private static string? ResolveAuthUserKey(ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value
            ?? user.FindFirst("preferred_username")?.Value
            ?? user.FindFirst("unique_name")?.Value
            ?? user.FindFirst(ClaimTypes.Name)?.Value
            ?? user.FindFirst("name")?.Value;
    }

    private static string? ResolveTokenFingerprint(HttpContext context)
    {
        var token = ResolveBearerToken(context);
        return string.IsNullOrWhiteSpace(token)
            ? null
            : ComputeSha256Hex(token);
    }

    private static string? ResolveBearerToken(HttpContext context)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        if (!string.IsNullOrWhiteSpace(authorization) &&
            authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization["Bearer ".Length..].Trim();
            if (!string.IsNullOrWhiteSpace(token))
            {
                return token;
            }
        }

        if (context.Request.Path.StartsWithSegments(OrderHubPath, StringComparison.OrdinalIgnoreCase))
        {
            var accessToken = context.Request.Query["access_token"].ToString();
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                return accessToken.Trim();
            }
        }

        return null;
    }

    private static string ComputeSha256Hex(string value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(hash);
    }

    private static async Task WriteUnauthorizedAsync(HttpContext context, string detail)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new
        {
            error = "session_expired",
            detail
        });
    }
}
