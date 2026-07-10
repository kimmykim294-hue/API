using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class PermissionsEndpoints
{
    public static void MapPermissionsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/permissions")
            .WithTags("Permissions")
            .RequireAuthorization();

        group.MapGet("/users", async (
            ClaimsPrincipal user,
            int page,
            int pageSize,
            string? search,
            bool? active,
            AppDbContext context,
            ICurrentUserPermissionService permissionService) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            var query = context.AppUsers
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x =>
                    EF.Functions.ILike(x.AuthUserKey, $"%{term}%") ||
                    EF.Functions.ILike(x.DisplayName, $"%{term}%") ||
                    EF.Functions.ILike(x.RoleName, $"%{term}%"));
            }

            if (active.HasValue)
            {
                query = query.Where(x => x.IsActive == active.Value);
            }

            var total = await query.CountAsync();
            var pageIndex = page <= 0 ? 1 : page;
            var safePageSize = pageSize <= 0 ? 20 : pageSize;

            var data = await query
                .OrderBy(x => x.DisplayName)
                .ThenBy(x => x.AuthUserKey)
                .Skip((pageIndex - 1) * safePageSize)
                .Take(safePageSize)
                .Select(MapProfileExpression())
                .ToListAsync();

            return Results.Ok(new PagedResultDto<PermissionUserResponseDto>
            {
                Page = pageIndex,
                PageSize = safePageSize,
                Total = total,
                TotalPages = safePageSize == 0 ? 0 : (int)Math.Ceiling(total / (double)safePageSize),
                Data = data
            });
        }).RequireAuthorization();

        group.MapGet("/lines", async (
            ClaimsPrincipal user,
            int page,
            int pageSize,
            string? search,
            AppDbContext context) =>
        {
            var query = context.AppLines
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x =>
                    EF.Functions.ILike(x.LineName, $"%{term}%"));
            }

            var total = await query.CountAsync();
            var pageIndex = page <= 0 ? 1 : page;
            var safePageSize = pageSize <= 0 ? 20 : pageSize;

            var data = await query
                .OrderBy(x => x.LineName)
                .Skip((pageIndex - 1) * safePageSize)
                .Take(safePageSize)
                .Select(x => new PermissionLineResponseDto
                {
                    Id = x.Id,
                    LineName = x.LineName,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();

            return Results.Ok(new PagedResultDto<PermissionLineResponseDto>
            {
                Page = pageIndex,
                PageSize = safePageSize,
                Total = total,
                TotalPages = safePageSize == 0 ? 0 : (int)Math.Ceiling(total / (double)safePageSize),
                Data = data
            });
        }).RequireAuthorization();

        group.MapPost("/lines", async (
            ClaimsPrincipal user,
            UpsertPermissionLineDto dto,
            AppDbContext context,
            ICurrentUserPermissionService permissionService) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            if (string.IsNullOrWhiteSpace(dto.LineName))
            {
                return Results.BadRequest("LineName is required.");
            }

            var lineName = dto.LineName.Trim();
            var exists = await context.AppLines.AnyAsync(x => x.LineName == lineName);
            if (exists)
            {
                return Results.Conflict($"Line '{lineName}' already exists.");
            }

            var line = new AppLine
            {
                LineName = lineName,
                CreatedAt = DateTime.UtcNow
            };

            context.AppLines.Add(line);
            await context.SaveChangesAsync();

            return Results.Created($"/api/permissions/lines/{line.Id}", new PermissionLineResponseDto
            {
                Id = line.Id,
                LineName = line.LineName,
                CreatedAt = line.CreatedAt,
                UpdatedAt = line.UpdatedAt
            });
        }).RequireAuthorization();

        group.MapPut("/lines/{id:int}", async (
            ClaimsPrincipal user,
            int id,
            UpsertPermissionLineDto dto,
            AppDbContext context,
            ICurrentUserPermissionService permissionService) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            if (id <= 0)
            {
                return Results.BadRequest("Id is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.LineName))
            {
                return Results.BadRequest("LineName is required.");
            }

            var line = await context.AppLines.FirstOrDefaultAsync(x => x.Id == id);
            if (line == null)
            {
                return Results.NotFound($"Line {id} not found.");
            }

            var lineName = dto.LineName.Trim();
            var exists = await context.AppLines.AnyAsync(x => x.Id != id && x.LineName == lineName);
            if (exists)
            {
                return Results.Conflict($"Line '{lineName}' already exists.");
            }

            line.LineName = lineName;
            line.UpdatedAt = DateTime.UtcNow;

            await context.SaveChangesAsync();

            return Results.Ok(new PermissionLineResponseDto
            {
                Id = line.Id,
                LineName = line.LineName,
                CreatedAt = line.CreatedAt,
                UpdatedAt = line.UpdatedAt
            });
        }).RequireAuthorization();

        group.MapPost("/scope-requests", async (
            ClaimsPrincipal user,
            CreatePermissionScopeRequestDto dto,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            try
            {
                var request = await scopeRequestService.CreateAsync(dto);
                return Results.Created($"/api/permissions/scope-requests/{request.Id}", request);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization();

        group.MapGet("/scope-requests/mine", async (
            ClaimsPrincipal user,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            var requests = await scopeRequestService.ListMineAsync();
            return Results.Ok(requests);
        }).RequireAuthorization();

        group.MapGet("/scope-requests/pending", async (
            ClaimsPrincipal user,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            var requests = await scopeRequestService.ListPendingAsync();
            return Results.Ok(requests);
        }).RequireAuthorization();

        group.MapGet("/scope-requests/{id:int}", async (
            ClaimsPrincipal user,
            int id,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            try
            {
                var request = await scopeRequestService.GetAsync(id);
                return request == null ? Results.NotFound($"Scope request {id} not found.") : Results.Ok(request);
            }
            catch (InvalidOperationException)
            {
                return Results.Forbid();
            }
        }).RequireAuthorization();

        group.MapPost("/scope-requests/{id:int}/approve", async (
            ClaimsPrincipal user,
            int id,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            try
            {
                var request = await scopeRequestService.ApproveAsync(id);
                return Results.Ok(request);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization();

        group.MapPost("/scope-requests/{id:int}/reject", async (
            ClaimsPrincipal user,
            int id,
            ReviewPermissionScopeRequestDto dto,
            IPermissionScopeRequestService scopeRequestService) =>
        {
            try
            {
                var request = await scopeRequestService.RejectAsync(id, dto.Reason);
                return Results.Ok(request);
            }
            catch (KeyNotFoundException ex)
            {
                return Results.NotFound(ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(ex.Message);
            }
        }).RequireAuthorization();

        group.MapPost("/me/sync", async (
            ClaimsPrincipal user,
            IPermissionProfileService profileService,
            CancellationToken cancellationToken) =>
        {
            var authUserKey = ResolveAuthUserKey(user);
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return Results.Unauthorized();
            }

            var displayName = ResolveDisplayName(user);
            var roleName = ResolveRoleName(user);

            var profile = await profileService.SyncProfileAsync(authUserKey, displayName, roleName, cancellationToken);
            return Results.Ok(profile);
        });

        group.MapGet("/me", async (
            ClaimsPrincipal user,
            IPermissionProfileService profileService,
            CancellationToken cancellationToken) =>
        {
            var authUserKey = ResolveAuthUserKey(user);
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return Results.Unauthorized();
            }

            var profile = await profileService.GetProfileAsync(authUserKey, cancellationToken);

            return profile == null
                ? Results.NotFound("Profile not found. Call POST /api/permissions/me/sync first.")
                : Results.Ok(profile);
        });

        group.MapGet("/me/lines", async (
            ClaimsPrincipal user,
            IPermissionProfileService profileService,
            CancellationToken cancellationToken) =>
        {
            var authUserKey = ResolveAuthUserKey(user);
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return Results.Unauthorized();
            }

            var lines = await profileService.GetLineAccessesAsync(authUserKey, cancellationToken);

            return Results.Ok(lines);
        });

        group.MapGet("/permission-definitions", (
            ClaimsPrincipal user,
            ICurrentUserPermissionService permissionService) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            var definitions = PermissionCatalog.Definitions
                .Select(x => new PermissionDefinitionResponseDto
                {
                    Key = x.Key,
                    DisplayName = x.DisplayName,
                    Category = x.Category,
                    Description = x.Description
                })
                .ToList();

            return Results.Ok(definitions);
        }).RequireAuthorization();

    }

    private static PermissionUserResponseDto MapProfile(AppUser profile)
    {
        return new PermissionUserResponseDto
        {
            Id = profile.Id,
            AuthUserKey = profile.AuthUserKey,
            DisplayName = profile.DisplayName,
            RoleName = profile.RoleName,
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

    private static System.Linq.Expressions.Expression<Func<AppUser, PermissionUserResponseDto>> MapProfileExpression()
    {
        return x => new PermissionUserResponseDto
        {
            Id = x.Id,
            AuthUserKey = x.AuthUserKey,
            DisplayName = x.DisplayName,
            RoleName = x.RoleName,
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
        };
    }

    private static string? ResolveAuthUserKey(ClaimsPrincipal user)
    {
        return GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");
    }

    private static string ResolveDisplayName(ClaimsPrincipal user)
    {
        return GetFirstClaimValue(user,
                "name",
                ClaimTypes.Name,
                "preferred_username",
                "unique_name",
                ClaimTypes.NameIdentifier,
                "sub")
            ?? string.Empty;
    }

    private static string ResolveRoleName(ClaimsPrincipal user)
    {
        return AccessRoles.ResolveBestRoleName(user);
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

    private static bool CanManagePermissions(
        ClaimsPrincipal user,
        ICurrentUserPermissionService permissionService)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var roleName = ResolveRoleName(user);
        if (AccessRoles.IsAdmin(roleName))
        {
            return true;
        }

        return permissionService.HasPermission(PermissionCatalog.PermissionsManage);
    }

}
