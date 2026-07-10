using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.External.Warehouse;
using OrderApi.Authorization;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class PickupLocationMappingsEndpoints
{
    public static void MapPickupLocationMappingsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/pickup-location-mappings")
            .WithTags("PickupLocationMappings")
            .RequireAuthorization();

        group.MapGet("/", async (
            int page,
            int pageSize,
            string? search,
            AppDbContext context) =>
        {
            var query = context.PickupLocationMappings
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x =>
                    EF.Functions.ILike(x.WarehouseLocationCode, $"%{term}%") ||
                    EF.Functions.ILike(x.PickupLocationName, $"%{term}%"));
            }

            var total = await query.CountAsync();
            var pageIndex = page <= 0 ? 1 : page;
            var safePageSize = pageSize <= 0 ? 20 : pageSize;

            var data = await query
                .OrderBy(x => x.WarehouseLocationCode)
                .Skip((pageIndex - 1) * safePageSize)
                .Take(safePageSize)
                .Select(x => new PickupLocationMappingResponseDto
                {
                    Id = x.Id,
                    WarehouseLocationCode = x.WarehouseLocationCode,
                    PickupLocationName = x.PickupLocationName,
                    CreatedAt = x.CreatedAt,
                    UpdatedAt = x.UpdatedAt
                })
                .ToListAsync();

            return Results.Ok(new PagedResultDto<PickupLocationMappingResponseDto>
            {
                Page = pageIndex,
                PageSize = safePageSize,
                Total = total,
                TotalPages = safePageSize == 0 ? 0 : (int)Math.Ceiling(total / (double)safePageSize),
                Data = data
            });
        });

        group.MapPost("/", async (
            ClaimsPrincipal user,
            CreatePickupLocationMappingsDto dto,
            AppDbContext context,
            IWarehouseApiClient warehouseApiClient,
            ICurrentUserPermissionService permissionService,
            CancellationToken cancellationToken) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            var pickupLocationName = NormalizePickupLocationName(dto.PickupLocationName);
            if (string.IsNullOrWhiteSpace(pickupLocationName))
            {
                return Results.BadRequest("PickupLocationName is required.");
            }

            var warehouseLocationCodes = NormalizeWarehouseLocationCodes(dto.WarehouseLocationCodes);
            if (warehouseLocationCodes.Count == 0)
            {
                return Results.BadRequest("WarehouseLocationCodes is required.");
            }

            var duplicateCodes = warehouseLocationCodes
                .GroupBy(x => x, StringComparer.OrdinalIgnoreCase)
                .Where(x => x.Count() > 1)
                .Select(x => x.Key)
                .ToList();
            if (duplicateCodes.Count > 0)
            {
                return Results.BadRequest($"WarehouseLocationCodes contain duplicate values: {string.Join(", ", duplicateCodes)}.");
            }

            var invalidCode = await GetFirstInvalidWarehouseLocationCodeAsync(
                warehouseApiClient,
                warehouseLocationCodes,
                cancellationToken);
            if (invalidCode != null)
            {
                return Results.BadRequest($"Warehouse location '{invalidCode}' not found or is not type 1.");
            }

            var existingCodes = await context.PickupLocationMappings
                .Where(x => warehouseLocationCodes.Contains(x.WarehouseLocationCode))
                .Select(x => x.WarehouseLocationCode)
                .ToListAsync(cancellationToken);
            if (existingCodes.Count > 0)
            {
                return Results.Conflict($"Warehouse location(s) already have pickup mapping: {string.Join(", ", existingCodes)}.");
            }

            var entities = warehouseLocationCodes.Select(warehouseLocationCode => new PickupLocationMapping
            {
                WarehouseLocationCode = warehouseLocationCode,
                PickupLocationName = pickupLocationName,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            }).ToList();

            context.PickupLocationMappings.AddRange(entities);
            await context.SaveChangesAsync(cancellationToken);

            return Results.Created("/api/pickup-location-mappings", entities.Select(Map).ToList());
        }).RequireAuthorization();

        group.MapPut("/{id:int}", async (
            ClaimsPrincipal user,
            int id,
            UpdatePickupLocationMappingDto dto,
            AppDbContext context,
            IWarehouseApiClient warehouseApiClient,
            ICurrentUserPermissionService permissionService,
            CancellationToken cancellationToken) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            var entity = await context.PickupLocationMappings
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                return Results.NotFound($"Pickup location mapping {id} not found.");
            }

            var validationError = await ValidateWarehouseLocationCodeAsync(
                warehouseApiClient,
                dto.WarehouseLocationCode,
                cancellationToken);
            if (validationError != null)
            {
                return Results.BadRequest(validationError);
            }

            var pickupLocationName = NormalizePickupLocationName(dto.PickupLocationName);
            if (string.IsNullOrWhiteSpace(pickupLocationName))
            {
                return Results.BadRequest("PickupLocationName is required.");
            }

            var warehouseLocationCode = NormalizeWarehouseLocationCode(dto.WarehouseLocationCode)!;
            var duplicateExists = await context.PickupLocationMappings
                .AnyAsync(x => x.Id != id && x.WarehouseLocationCode == warehouseLocationCode, cancellationToken);
            if (duplicateExists)
            {
                return Results.Conflict($"Warehouse location '{warehouseLocationCode}' already has a pickup mapping.");
            }

            entity.WarehouseLocationCode = warehouseLocationCode;
            entity.PickupLocationName = pickupLocationName;
            entity.UpdatedAt = DateTime.UtcNow;

            await context.SaveChangesAsync(cancellationToken);

            return Results.Ok(Map(entity));
        }).RequireAuthorization();

        group.MapDelete("/{id:int}", async (
            ClaimsPrincipal user,
            int id,
            AppDbContext context,
            ICurrentUserPermissionService permissionService,
            CancellationToken cancellationToken) =>
        {
            if (!CanManagePermissions(user, permissionService))
            {
                return Results.Forbid();
            }

            var entity = await context.PickupLocationMappings
                .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
            if (entity == null)
            {
                return Results.NotFound($"Pickup location mapping {id} not found.");
            }

            context.PickupLocationMappings.Remove(entity);
            await context.SaveChangesAsync(cancellationToken);

            return Results.NoContent();
        }).RequireAuthorization();
    }

    private static PickupLocationMappingResponseDto Map(PickupLocationMapping entity)
    {
        return new PickupLocationMappingResponseDto
        {
            Id = entity.Id,
            WarehouseLocationCode = entity.WarehouseLocationCode,
            PickupLocationName = entity.PickupLocationName,
            CreatedAt = entity.CreatedAt,
            UpdatedAt = entity.UpdatedAt
        };
    }

    private static async Task<string?> ValidateWarehouseLocationCodeAsync(
        IWarehouseApiClient warehouseApiClient,
        string? warehouseLocationCode,
        CancellationToken cancellationToken)
    {
        var normalizedCode = NormalizeWarehouseLocationCode(warehouseLocationCode);
        if (string.IsNullOrWhiteSpace(normalizedCode))
        {
            return "WarehouseLocationCode is required.";
        }

        var result = await warehouseApiClient.GetMasterLocationsPageAsync(
            type: 1,
            page: 1,
            pageSize: 0,
            search: normalizedCode,
            isActive: true,
            cancellationToken: cancellationToken);

        if (!result.IsSuccess)
        {
            return result.ErrorMessage ?? "Unable to validate warehouse location code.";
        }

        var locations = result.Data?.Data ?? [];
        var matched = locations.FirstOrDefault(x =>
            string.Equals(x.GetLocationCode(), normalizedCode, StringComparison.OrdinalIgnoreCase) &&
            x.Type == 1);

        return matched == null
            ? $"Warehouse location '{normalizedCode}' not found or is not type 1."
            : null;
    }

    private static async Task<string?> GetFirstInvalidWarehouseLocationCodeAsync(
        IWarehouseApiClient warehouseApiClient,
        IEnumerable<string> warehouseLocationCodes,
        CancellationToken cancellationToken)
    {
        foreach (var warehouseLocationCode in warehouseLocationCodes)
        {
            var validationError = await ValidateWarehouseLocationCodeAsync(
                warehouseApiClient,
                warehouseLocationCode,
                cancellationToken);
            if (validationError != null)
            {
                return NormalizeWarehouseLocationCode(warehouseLocationCode);
            }
        }

        return null;
    }

    private static string? NormalizeWarehouseLocationCode(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToUpperInvariant();
    }

    private static List<string> NormalizeWarehouseLocationCodes(IEnumerable<string>? values)
    {
        if (values == null)
        {
            return [];
        }

        return values
            .Select(NormalizeWarehouseLocationCode)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string? NormalizePickupLocationName(string? value)
    {
        var normalized = value?.Trim();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static bool CanManagePermissions(
        ClaimsPrincipal user,
        ICurrentUserPermissionService permissionService)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var roleName = GetFirstClaimValue(user, ClaimTypes.Role, "role", "roles");
        if (AccessRoles.IsAdmin(roleName))
        {
            return true;
        }

        return permissionService.HasPermission(PermissionCatalog.PermissionsManage);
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
}
