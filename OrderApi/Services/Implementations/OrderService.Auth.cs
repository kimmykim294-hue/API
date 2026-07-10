using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    private async Task<OrderStepLog> CreateOrderStepLogAsync(
        int orderId,
        string stepName,
        string actionStatus,
        DateTime? stepAt,
        AuthenticatedOrderUser user)
    {
        var actor = await GetOrderStepLogActorSnapshotAsync(user);

        return new OrderStepLog
        {
            OrderId = orderId,
            StepName = stepName,
            ActionStatus = actionStatus,
            StepAt = stepAt,
            ActionByUserId = user.UserId,
            ActionByAuthUserKey = user.AuthUserKey,
            ActionByName = user.UserName,
            ActionByRoleName = actor.RoleName,
            ActionByDepartmentName = actor.DepartmentName
        };
    }

    private async Task<OrderStepLogActorSnapshot> GetOrderStepLogActorSnapshotAsync(AuthenticatedOrderUser user)
    {
        var profile = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == user.AuthUserKey);

        if (profile == null)
        {
            return new OrderStepLogActorSnapshot(string.Empty, string.Empty);
        }

        return new OrderStepLogActorSnapshot(
            profile.RoleName?.Trim() ?? string.Empty,
            profile.Department?.DepartmentName?.Trim() ?? string.Empty);
    }

    private ServiceResult<AuthenticatedOrderUser> GetCurrentUserFromToken()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return new ServiceResult<AuthenticatedOrderUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Authenticated user not found in token.");
        }

        var authUserKey = GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");

        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return new ServiceResult<AuthenticatedOrderUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User identity claim was not found in token.");
        }

        var userName = GetFirstClaimValue(user,
            ClaimTypes.Name,
            "name",
            "preferred_username",
            "username",
            "unique_name");

        if (string.IsNullOrWhiteSpace(userName))
        {
            return new ServiceResult<AuthenticatedOrderUser>(
                ServiceResultType.ValidationError,
                ErrorMessage: "User name claim was not found in token.");
        }

        int? userId = null;
        var userIdClaim = GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "userId",
            "userid",
            "id");

        if (!string.IsNullOrWhiteSpace(userIdClaim) && int.TryParse(userIdClaim, out var parsedUserId))
        {
            userId = parsedUserId;
        }

        return new ServiceResult<AuthenticatedOrderUser>(
            ServiceResultType.Success,
            new AuthenticatedOrderUser
            {
                UserId = userId,
                AuthUserKey = authUserKey.Trim(),
                UserName = userName.Trim()
            });
    }

    private static string? GetFirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }
}
