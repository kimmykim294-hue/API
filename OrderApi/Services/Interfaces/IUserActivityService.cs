namespace OrderApi.Services.Interfaces;

public enum UserActivityCheckResult
{
    Allowed,
    Expired,
    InvalidUser
}

public interface IUserActivityService
{
    Task<UserActivityCheckResult> CheckAndTouchAsync(
        string authUserKey,
        string tokenFingerprint,
        TimeSpan inactivityTimeout,
        CancellationToken cancellationToken = default);
}
