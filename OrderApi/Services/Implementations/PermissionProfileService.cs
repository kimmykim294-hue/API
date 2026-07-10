using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class PermissionProfileService : IPermissionProfileService
{
    private readonly AppDbContext _context;

    public PermissionProfileService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PermissionUserResponseDto> SyncProfileAsync(
        string authUserKey,
        string displayName,
        string roleName,
        CancellationToken cancellationToken = default)
    {
        var profile = await _context.AppUsers
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey, cancellationToken);

        if (profile == null)
        {
            profile = new AppUser
            {
                AuthUserKey = authUserKey,
                DisplayName = displayName,
                RoleName = roleName,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.AppUsers.Add(profile);
        }
        else
        {
            profile.DisplayName = displayName;
            profile.RoleName = roleName;
            profile.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);

        var scopeRequestStatus = await GetLatestScopeRequestStatusAsync(authUserKey, cancellationToken);
        return MapProfile(profile, scopeRequestStatus);
    }

    public async Task<PermissionUserResponseDto?> GetProfileAsync(
        string authUserKey,
        CancellationToken cancellationToken = default)
    {
        var profile = await _context.AppUsers
            .AsNoTracking()
            .Where(x => x.AuthUserKey == authUserKey)
            .Select(x => new PermissionUserResponseDto
            {
                Id = x.Id,
                AuthUserKey = x.AuthUserKey,
                DisplayName = x.DisplayName,
                RoleName = x.RoleName,
                ScopeRequestStatus = null,
                IsActive = x.IsActive,
                CreatedAt = x.CreatedAt,
                UpdatedAt = x.UpdatedAt,
                LineAccesses = x.LineAccesses
                    .OrderBy(a => a.AppLine!.LineName)
                    .Select(a => new PermissionUserLineAccessDto
                    {
                        LineId = a.AppLineId,
                        LineName = a.AppLine != null ? a.AppLine.LineName : string.Empty,
                        CanView = a.CanView,
                        CanManage = a.CanManage
                    })
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (profile == null)
        {
            return null;
        }

        var scopeRequestStatus = await GetLatestScopeRequestStatusAsync(authUserKey, cancellationToken);
        profile.ScopeRequestStatus = scopeRequestStatus;
        return profile;
    }

    public async Task<List<PermissionUserLineAccessDto>> GetLineAccessesAsync(
        string authUserKey,
        CancellationToken cancellationToken = default)
    {
        return await _context.UserLineAccesses
            .AsNoTracking()
            .Where(x => x.AppUser != null &&
                        x.AppUser.AuthUserKey == authUserKey &&
                        x.CanView &&
                        x.AppLine != null &&
                        x.AppUser.IsActive)
            .OrderBy(x => x.AppLine!.LineName)
            .Select(x => new PermissionUserLineAccessDto
            {
                LineId = x.AppLineId,
                LineName = x.AppLine != null ? x.AppLine.LineName : string.Empty,
                CanView = x.CanView,
                CanManage = x.CanManage
            })
            .ToListAsync(cancellationToken);
    }

    private static PermissionUserResponseDto MapProfile(AppUser profile)
        => MapProfile(profile, null);

    private static PermissionUserResponseDto MapProfile(AppUser profile, string? scopeRequestStatus)
    {
        return new PermissionUserResponseDto
        {
            Id = profile.Id,
            AuthUserKey = profile.AuthUserKey,
            DisplayName = profile.DisplayName,
            RoleName = profile.RoleName,
            ScopeRequestStatus = scopeRequestStatus,
            IsActive = profile.IsActive,
            CreatedAt = profile.CreatedAt,
            UpdatedAt = profile.UpdatedAt,
            LineAccesses = profile.LineAccesses
                .Select(x => new PermissionUserLineAccessDto
                {
                    LineId = x.AppLineId,
                    LineName = x.AppLine?.LineName ?? string.Empty,
                    CanView = x.CanView,
                    CanManage = x.CanManage
                })
                .OrderBy(x => x.LineName)
                .ToList()
        };
    }

    private async Task<string?> GetLatestScopeRequestStatusAsync(
        string authUserKey,
        CancellationToken cancellationToken)
    {
        return await _context.Set<PermissionScopeRequest>()
            .AsNoTracking()
            .Where(x => x.RequestedByAuthUserKey == authUserKey)
            .OrderByDescending(x => x.CreatedAt)
            .Select(x => x.Status)
            .FirstOrDefaultAsync(cancellationToken);
    }
}
