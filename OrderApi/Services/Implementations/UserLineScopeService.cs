using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class UserLineScopeService : IUserLineScopeService
{
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IMemoryCache _cache;
    private readonly IConfiguration _configuration;

    public UserLineScopeService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IMemoryCache cache,
        IConfiguration configuration)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _cache = cache;
        _configuration = configuration;
    }

    public Task<bool> IsEnabledAsync()
    {
        return Task.FromResult(_configuration.GetValue("Authorization:LineScopeEnabled", false));
    }

    public async Task<bool> IsScopeBypassedAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsEnabledAsync())
        {
            return true;
        }

        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        return HasAdminRole(user);
    }

    public async Task<IReadOnlyCollection<string>> GetAccessibleLinesAsync(CancellationToken cancellationToken = default)
    {
        if (await IsScopeBypassedAsync(cancellationToken))
        {
            return Array.Empty<string>();
        }

        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return Array.Empty<string>();
        }

        var cacheKey = BuildCacheKey(authUserKey);
        if (_cache.TryGetValue(cacheKey, out string[]? cachedLines) && cachedLines != null)
        {
            return cachedLines;
        }

        var lines = await _context.UserLineAccesses
            .AsNoTracking()
            .Where(x => x.AppUser != null &&
                        x.AppUser.AuthUserKey == authUserKey &&
                        x.CanView &&
                        x.AppLine != null &&
                        x.AppUser.IsActive)
            .Select(x => x.AppLine!.LineName)
            .Distinct()
            .ToListAsync(cancellationToken);

        var materialized = lines
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeLineKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        _cache.Set(cacheKey, materialized, CacheTtl);
        return materialized;
    }

    public async Task<bool> CanAccessLineAsync(string line, CancellationToken cancellationToken = default)
    {
        if (await IsScopeBypassedAsync(cancellationToken))
        {
            return true;
        }

        var normalizedLine = NormalizeLineKey(line);
        if (string.IsNullOrWhiteSpace(normalizedLine))
        {
            return false;
        }

        var accessibleLines = await GetAccessibleLinesAsync(cancellationToken);
        return accessibleLines.Contains(normalizedLine);
    }

    public async Task<bool> IsCurrentUserManageableLineAsync(string line, CancellationToken cancellationToken = default)
    {
        if (await IsScopeBypassedAsync(cancellationToken))
        {
            return true;
        }

        var normalizedLine = NormalizeLineKey(line);
        if (string.IsNullOrWhiteSpace(normalizedLine))
        {
            return false;
        }

        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return false;
        }

        var manageableLines = await _context.UserLineAccesses
            .AsNoTracking()
            .Where(x => x.AppUser != null &&
                        x.AppUser.AuthUserKey == authUserKey &&
                        x.CanManage &&
                        x.AppLine != null &&
                        x.AppUser.IsActive)
            .Select(x => x.AppLine!.LineName)
            .ToListAsync(cancellationToken);

        return manageableLines
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeLineKey)
            .Any(x => x == normalizedLine);
    }

    private string? ResolveAuthUserKey()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");
    }

    private static bool HasAdminRole(ClaimsPrincipal user)
    {
        return user.IsInRole("Admin") ||
               user.IsInRole("SuperAdmin") ||
               user.IsInRole("SystemAdmin") ||
               user.Claims.Any(c =>
                   c.Type is ClaimTypes.Role or "role" or "roles" &&
                   string.Equals(c.Value, "Admin", StringComparison.OrdinalIgnoreCase));
    }

    private static string BuildCacheKey(string authUserKey)
        => $"user-line-scope:{authUserKey.Trim().ToLowerInvariant()}";

    private static string NormalizeLineKey(string? value)
        => LineNameNormalizer.NormalizeKey(value);

    private async Task<IReadOnlyCollection<string>> GetAllLinesAsync(CancellationToken cancellationToken)
    {
        var cacheKey = "user-line-scope:all-lines";
        if (_cache.TryGetValue(cacheKey, out string[]? cachedLines) && cachedLines != null)
        {
            return cachedLines;
        }

        var lines = await _context.AppLines
            .AsNoTracking()
            .Select(x => x.LineName)
            .Distinct()
            .ToListAsync(cancellationToken);

        var materialized = lines
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeLineKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        _cache.Set(cacheKey, materialized, CacheTtl);
        return materialized;
    }

    private static string? GetFirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private async Task<AppUser?> GetCurrentUserProfileAsync(CancellationToken cancellationToken)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);
    }
}
