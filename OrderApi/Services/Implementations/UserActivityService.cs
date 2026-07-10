using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class UserActivityService : IUserActivityService
{
    private static readonly TimeSpan ActivityTouchInterval = TimeSpan.FromMinutes(1);
    private readonly AppDbContext _context;
    private readonly ILogger<UserActivityService> _logger;

    public UserActivityService(AppDbContext context, ILogger<UserActivityService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<UserActivityCheckResult> CheckAndTouchAsync(
        string authUserKey,
        string tokenFingerprint,
        TimeSpan inactivityTimeout,
        CancellationToken cancellationToken = default)
    {
        var normalizedAuthUserKey = authUserKey?.Trim();
        var normalizedTokenFingerprint = tokenFingerprint?.Trim();
        if (string.IsNullOrWhiteSpace(normalizedAuthUserKey))
        {
            return UserActivityCheckResult.InvalidUser;
        }

        if (string.IsNullOrWhiteSpace(normalizedTokenFingerprint))
        {
            return UserActivityCheckResult.InvalidUser;
        }

        var now = DateTime.UtcNow;
        var threshold = now.Subtract(inactivityTimeout);

        var state = await _context.UserActivityStates
            .FirstOrDefaultAsync(x => x.AuthUserKey == normalizedAuthUserKey, cancellationToken);

        if (state == null)
        {
            _context.UserActivityStates.Add(new UserActivityState
            {
                AuthUserKey = normalizedAuthUserKey,
                TokenId = normalizedTokenFingerprint,
                LastActivityAt = now,
                UpdatedAt = now
            });

            await _context.SaveChangesAsync(cancellationToken);
            return UserActivityCheckResult.Allowed;
        }

        if (!string.Equals(state.TokenId, normalizedTokenFingerprint, StringComparison.OrdinalIgnoreCase))
        {
            state.TokenId = normalizedTokenFingerprint;
            state.LastActivityAt = now;
            state.UpdatedAt = now;
            await _context.SaveChangesAsync(cancellationToken);
            return UserActivityCheckResult.Allowed;
        }

        if (state.LastActivityAt < threshold)
        {
            _logger.LogInformation(
                "User {AuthUserKey} session expired due to inactivity. LastActivityAt={LastActivityAt}, Threshold={Threshold}",
                normalizedAuthUserKey,
                state.LastActivityAt,
                threshold);

            return UserActivityCheckResult.Expired;
        }

        if (state.LastActivityAt >= now.Subtract(ActivityTouchInterval))
        {
            return UserActivityCheckResult.Allowed;
        }

        state.LastActivityAt = now;
        state.UpdatedAt = now;
        await _context.SaveChangesAsync(cancellationToken);

        return UserActivityCheckResult.Allowed;
    }
}
