using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class PermissionScopeRequestService : IPermissionScopeRequestService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IMemoryCache _cache;
    private readonly IScopeRequestNotificationService _notificationService;

    public PermissionScopeRequestService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IMemoryCache cache,
        IScopeRequestNotificationService notificationService)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _cache = cache;
        _notificationService = notificationService;
    }

    public async Task<PermissionScopeRequestResponseDto> CreateAsync(
        CreatePermissionScopeRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        var requester = await GetCurrentRequesterProfileAsync(cancellationToken);
        if (requester == null)
        {
            throw new InvalidOperationException("Permission profile not found. Call POST /api/permissions/me/sync first.");
        }

        if (!requester.IsActive)
        {
            throw new InvalidOperationException("Inactive users cannot create scope requests.");
        }

        var requestedLines = NormalizeLines(dto.Lines);
        if (requestedLines.Count == 0)
        {
            throw new InvalidOperationException("Lines are required.");
        }

        await EnsureLinesExistAsync(requestedLines, cancellationToken);

        var request = new PermissionScopeRequest
        {
            RequestedByAuthUserKey = requester.AuthUserKey,
            RequestedByDisplayName = requester.DisplayName,
            RequestedByRoleName = requester.RoleName,
            RequestedLinesJson = SerializeLines(requestedLines),
            Reason = string.IsNullOrWhiteSpace(dto.Reason) ? null : dto.Reason.Trim(),
            Status = PermissionScopeRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _context.Set<PermissionScopeRequest>().Add(request);
        await _context.SaveChangesAsync(cancellationToken);

        await NotifyScopeRequestCreatedAsync(request, cancellationToken);

        return Map(request);
    }

    public async Task<IReadOnlyList<PermissionScopeRequestResponseDto>> ListMineAsync(
        CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return Array.Empty<PermissionScopeRequestResponseDto>();
        }

        var requests = await _context.Set<PermissionScopeRequest>()
            .AsNoTracking()
            .Where(x => x.RequestedByAuthUserKey == authUserKey)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        return requests.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<PermissionScopeRequestResponseDto>> ListPendingAsync(
        CancellationToken cancellationToken = default)
    {
        var approver = await GetCurrentApproverProfileAsync(cancellationToken);
        if (approver == null)
        {
            return Array.Empty<PermissionScopeRequestResponseDto>();
        }

        if (AccessRoles.IsAdmin(approver))
        {
            var allPending = await _context.Set<PermissionScopeRequest>()
                .AsNoTracking()
                .Where(x => x.Status == PermissionScopeRequestStatus.Pending)
                .OrderByDescending(x => x.CreatedAt)
                .ToListAsync(cancellationToken);

            return allPending.Select(Map).ToList();
        }

        if (!AccessRoles.IsSupervisor(approver.RoleName))
        {
            return Array.Empty<PermissionScopeRequestResponseDto>();
        }

        var pendingRequests = await _context.Set<PermissionScopeRequest>()
            .AsNoTracking()
            .Where(x => x.Status == PermissionScopeRequestStatus.Pending)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        var approved = pendingRequests
            .Where(request => CanApproveRequest(approver, request))
            .Select(Map)
            .ToList();

        return approved;
    }

    public async Task<PermissionScopeRequestResponseDto?> GetAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var viewer = await GetCurrentViewerProfileAsync(cancellationToken);
        if (viewer == null)
        {
            return null;
        }

        var request = await _context.Set<PermissionScopeRequest>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (request == null)
        {
            return null;
        }

        if (!CanViewRequest(viewer, request))
        {
            throw new InvalidOperationException("You do not have permission to view this request.");
        }

        return Map(request);
    }

    public async Task<PermissionScopeRequestResponseDto> ApproveAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var approver = await GetCurrentApproverProfileAsync(cancellationToken);
        if (approver == null)
        {
            throw new InvalidOperationException("Approver profile not found.");
        }

        var request = await _context.Set<PermissionScopeRequest>()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"Scope request {id} not found.");
        }

        if (request.Status != PermissionScopeRequestStatus.Pending)
        {
            throw new InvalidOperationException($"Scope request {id} is already {request.Status.ToLowerInvariant()}.");
        }

        if (!CanApproveRequest(approver, request))
        {
            throw new InvalidOperationException("You do not have permission to approve this request.");
        }

        await ApplyRequestAsync(request, approver, approved: true, null, cancellationToken);
        return Map(request);
    }

    public async Task<PermissionScopeRequestResponseDto> RejectAsync(
        int id,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var approver = await GetCurrentApproverProfileAsync(cancellationToken);
        if (approver == null)
        {
            throw new InvalidOperationException("Approver profile not found.");
        }

        var request = await _context.Set<PermissionScopeRequest>()
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (request == null)
        {
            throw new KeyNotFoundException($"Scope request {id} not found.");
        }

        if (request.Status != PermissionScopeRequestStatus.Pending)
        {
            throw new InvalidOperationException($"Scope request {id} is already {request.Status.ToLowerInvariant()}.");
        }

        if (!CanApproveRequest(approver, request))
        {
            throw new InvalidOperationException("You do not have permission to reject this request.");
        }

        var reviewNote = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        await ApplyRequestAsync(request, approver, approved: false, reviewNote, cancellationToken);
        return Map(request);
    }

    private async Task ApplyRequestAsync(
        PermissionScopeRequest request,
        AppUser approver,
        bool approved,
        string? reviewNote,
        CancellationToken cancellationToken)
    {
        var targetProfile = await _context.AppUsers
            .Include(x => x.LineAccesses)
                .ThenInclude(x => x.AppLine)
            .FirstOrDefaultAsync(x => x.AuthUserKey == request.RequestedByAuthUserKey, cancellationToken);
        if (targetProfile == null)
        {
            throw new InvalidOperationException($"Requested user '{request.RequestedByAuthUserKey}' was not found.");
        }

        var requestedLines = DeserializeLines(request.RequestedLinesJson);
        if (requestedLines.Count == 0)
        {
            throw new InvalidOperationException("Lines are required.");
        }

        await EnsureLinesExistAsync(requestedLines, cancellationToken);

        if (approved)
        {
            targetProfile.IsActive = true;

            var lineEntities = await _context.AppLines
                .Where(x => requestedLines.Contains(x.LineName))
                .ToListAsync(cancellationToken);

            var requestedLineIds = lineEntities.Select(x => x.Id).ToHashSet();
            var existingAccesses = targetProfile.LineAccesses ?? new List<UserLineAccess>();
            var accessesToRemove = existingAccesses
                .Where(x => !requestedLineIds.Contains(x.AppLineId))
                .ToList();

            if (accessesToRemove.Count > 0)
            {
                _context.UserLineAccesses.RemoveRange(accessesToRemove);
            }

            var existingAccessByLineId = existingAccesses
                .Where(x => requestedLineIds.Contains(x.AppLineId))
                .ToDictionary(x => x.AppLineId);

            foreach (var line in lineEntities)
            {
                if (!existingAccessByLineId.TryGetValue(line.Id, out var access))
                {
                    access = new UserLineAccess
                    {
                        AppUserId = targetProfile.Id,
                        AppLineId = line.Id,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.UserLineAccesses.Add(access);
                }

                access.CanView = true;
                access.CanManage = false;
                access.UpdatedAt = DateTime.UtcNow;
            }
        }

        request.Status = approved ? PermissionScopeRequestStatus.Approved : PermissionScopeRequestStatus.Rejected;
        request.ReviewedByAuthUserKey = approver.AuthUserKey;
        request.ReviewedByDisplayName = approver.DisplayName;
        request.ReviewedByRoleName = approver.RoleName;
        request.ReviewedAt = DateTime.UtcNow;
        request.ReviewNote = reviewNote;
        request.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        RemoveLineScopeCache(targetProfile.AuthUserKey);
        await NotifyScopeRequestReviewedAsync(request, targetProfile, approved, reviewNote, cancellationToken);
        await _notificationService.MarkScopeRequestAsReadAsync(request.Id, cancellationToken);
    }

    private static bool CanViewRequest(AppUser viewer, PermissionScopeRequest request)
    {
        if (AccessRoles.IsAdmin(viewer))
        {
            return true;
        }

        if (string.Equals(viewer.AuthUserKey, request.RequestedByAuthUserKey, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return CanApproveRequest(viewer, request);
    }

    private static bool CanApproveRequest(AppUser approver, PermissionScopeRequest request)
    {
        if (AccessRoles.IsAdmin(approver))
        {
            return true;
        }

        if (!AccessRoles.IsSupervisor(approver.RoleName))
        {
            return false;
        }

        if (string.Equals(
                approver.AuthUserKey,
                request.RequestedByAuthUserKey,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!AccessRoles.IsOperator(request.RequestedByRoleName))
        {
            return false;
        }

        var requestedLines = DeserializeLines(request.RequestedLinesJson);
        if (requestedLines.Count == 0)
        {
            return false;
        }

        var approverLineKeys = approver.LineAccesses
            .Where(x => x.CanView && x.AppLine != null)
            .Select(x => LineNameNormalizer.NormalizeKey(x.AppLine!.LineName))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return requestedLines.Any(line => approverLineKeys.Contains(LineNameNormalizer.NormalizeKey(line)));
    }

    private async Task<AppUser?> GetCurrentRequesterProfileAsync(CancellationToken cancellationToken)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);
    }

    private async Task<AppUser?> GetCurrentApproverProfileAsync(CancellationToken cancellationToken)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.LineAccesses)
                .ThenInclude(x => x.AppLine)
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);
    }

    private async Task<AppUser?> GetCurrentViewerProfileAsync(CancellationToken cancellationToken)
    {
        return await GetCurrentApproverProfileAsync(cancellationToken);
    }

    private async Task EnsureLinesExistAsync(
        IReadOnlyCollection<string> requestedLines,
        CancellationToken cancellationToken)
    {
        if (requestedLines.Count == 0)
        {
            return;
        }

        var existingLines = await _context.AppLines
            .AsNoTracking()
            .Where(x => requestedLines.Contains(x.LineName))
            .Select(x => x.LineName)
            .ToListAsync(cancellationToken);

        var missingLines = requestedLines
            .Except(existingLines, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (missingLines.Count > 0)
        {
            throw new InvalidOperationException($"Line(s) not found: {string.Join(", ", missingLines)}");
        }
    }

    private async Task NotifyScopeRequestCreatedAsync(
        PermissionScopeRequest request,
        CancellationToken cancellationToken)
    {
        var title = $"Scope request #{request.Id}";
        var message = BuildRequestCreatedMessage(request);
        var actionUrl = "/profile-edit";
        var recipients = await GetScopeRequestNotificationRecipientsAsync(request, cancellationToken);

        foreach (var recipient in recipients)
        {
            await _notificationService.CreateAsync(
                recipient.AuthUserKey,
                "SCOPE_REQUEST_CREATED",
                title,
                message,
                request.Id,
                actionUrl,
                $"SCOPE_REQUEST_CREATED:{request.Id}:{recipient.AuthUserKey}",
                cancellationToken);
        }
    }

    private async Task NotifyScopeRequestReviewedAsync(
        PermissionScopeRequest request,
        AppUser targetProfile,
        bool approved,
        string? reviewNote,
        CancellationToken cancellationToken)
    {
        var title = approved
            ? $"Scope request #{request.Id} approved"
            : $"Scope request #{request.Id} rejected";

        var message = approved
            ? "Your line scope request was approved."
            : "Your line scope request was rejected.";

        if (!string.IsNullOrWhiteSpace(reviewNote))
        {
            message = $"{message} {reviewNote.Trim()}";
        }

        await _notificationService.CreateAsync(
            targetProfile.AuthUserKey,
            approved ? "SCOPE_REQUEST_APPROVED" : "SCOPE_REQUEST_REJECTED",
            title,
            message,
            request.Id,
            "/profile-edit",
            approved
                ? $"SCOPE_REQUEST_APPROVED:{request.Id}:{targetProfile.AuthUserKey}"
                : $"SCOPE_REQUEST_REJECTED:{request.Id}:{targetProfile.AuthUserKey}",
            cancellationToken);
    }

    private async Task<IReadOnlyCollection<AppUser>> GetScopeRequestNotificationRecipientsAsync(
        PermissionScopeRequest request,
        CancellationToken cancellationToken)
    {
        var users = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.LineAccesses)
                .ThenInclude(x => x.AppLine)
            .Where(x => x.IsActive)
            .ToListAsync(cancellationToken);

        var recipients = new List<AppUser>();

        recipients.AddRange(users.Where(AccessRoles.IsAdmin));

        foreach (var user in users)
        {
            if (!AccessRoles.IsAdmin(user) && CanApproveRequest(user, request))
            {
                recipients.Add(user);
            }
        }

        return recipients
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
    }

    private static bool HasMatchingRequestedLine(AppUser user, string requestedLinesJson)
    {
        var requestedLines = DeserializeLines(requestedLinesJson);
        if (requestedLines.Count == 0)
        {
            return false;
        }

        var userLineKeys = user.LineAccesses
            .Where(x => x.CanView && x.AppLine != null)
            .Select(x => LineNameNormalizer.NormalizeKey(x.AppLine!.LineName))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return requestedLines.Any(line => userLineKeys.Contains(LineNameNormalizer.NormalizeKey(line)));
    }

    private static string BuildRequestCreatedMessage(PermissionScopeRequest request)
    {
        var lines = DeserializeLines(request.RequestedLinesJson);
        var lineText = lines.Count == 0 ? "all lines" : string.Join(", ", lines);
        return $"A line scope request was submitted for {lineText}.";
    }

    private static PermissionScopeRequestResponseDto Map(PermissionScopeRequest request)
    {
        return new PermissionScopeRequestResponseDto
        {
            Id = request.Id,
            RequestedByAuthUserKey = request.RequestedByAuthUserKey,
            RequestedByDisplayName = request.RequestedByDisplayName,
            RequestedByRoleName = request.RequestedByRoleName,
            RequestedLines = DeserializeLines(request.RequestedLinesJson).ToList(),
            Reason = request.Reason,
            Status = request.Status,
            ReviewedByAuthUserKey = request.ReviewedByAuthUserKey,
            ReviewedByDisplayName = request.ReviewedByDisplayName,
            ReviewedByRoleName = request.ReviewedByRoleName,
            ReviewNote = request.ReviewNote,
            ReviewedAt = request.ReviewedAt,
            CreatedAt = request.CreatedAt,
            UpdatedAt = request.UpdatedAt
        };
    }

    private static List<string> NormalizeLines(IEnumerable<string>? lines)
    {
        return (lines ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string SerializeLines(IReadOnlyCollection<string> lines)
    {
        return JsonSerializer.Serialize(lines);
    }

    private static List<string> DeserializeLines(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            var lines = JsonSerializer.Deserialize<List<string>>(json);
            return NormalizeLines(lines);
        }
        catch (JsonException)
        {
            return [];
        }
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

    private void RemoveLineScopeCache(string authUserKey)
    {
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return;
        }

        _cache.Remove($"user-line-scope:{authUserKey.Trim().ToLowerInvariant()}");
    }
}
