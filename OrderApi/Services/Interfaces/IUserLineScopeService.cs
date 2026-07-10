namespace OrderApi.Services.Interfaces;

public interface IUserLineScopeService
{
    Task<bool> IsEnabledAsync();
    Task<bool> IsScopeBypassedAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<string>> GetAccessibleLinesAsync(CancellationToken cancellationToken = default);
    Task<bool> CanAccessLineAsync(string line, CancellationToken cancellationToken = default);
    Task<bool> IsCurrentUserManageableLineAsync(string line, CancellationToken cancellationToken = default);
}
