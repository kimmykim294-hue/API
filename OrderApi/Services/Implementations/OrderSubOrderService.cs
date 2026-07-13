using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.External.Tms;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderSubOrderService : IOrderSubOrderService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private static readonly OrderStatus[] ActiveSubOrderStatuses =
    {
        OrderStatus.ORDER_PLACED,
        OrderStatus.PREPARING,
        OrderStatus.SHIPMENT,
        OrderStatus.SHIPMENT_PARTIAL,
        OrderStatus.COMPLETE,
        OrderStatus.REJECT,
        OrderStatus.CANCEL
    };

    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAccessPolicyService _accessPolicyService;
    private readonly IWarehouseApiClient _warehouseApiClient;
    private readonly ITmsDispatchClient _tmsDispatchClient;
    private readonly IOrderReadModelDirtyQueueService _orderReadModelDirtyQueueService;
    private readonly IOrderReadModelRefreshService _orderReadModelRefreshService;
    private readonly IOrderIntegrationRequestProcessorService _orderIntegrationRequestProcessorService;
    private readonly IRealtimePublisher _realtimePublisher;
    private readonly ILogger<OrderSubOrderService> _logger;
    private readonly TmsDeliveryApiOptions _tmsOptions;

    public OrderSubOrderService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IAccessPolicyService accessPolicyService,
        IWarehouseApiClient warehouseApiClient,
        ITmsDispatchClient tmsDispatchClient,
        IOrderReadModelDirtyQueueService orderReadModelDirtyQueueService,
        IOrderReadModelRefreshService orderReadModelRefreshService,
        IOrderIntegrationRequestProcessorService orderIntegrationRequestProcessorService,
        IRealtimePublisher realtimePublisher,
        ILogger<OrderSubOrderService> logger,
        IOptions<TmsDeliveryApiOptions> tmsOptions)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _accessPolicyService = accessPolicyService;
        _warehouseApiClient = warehouseApiClient;
        _tmsDispatchClient = tmsDispatchClient;
        _orderReadModelDirtyQueueService = orderReadModelDirtyQueueService;
        _orderReadModelRefreshService = orderReadModelRefreshService;
        _orderIntegrationRequestProcessorService = orderIntegrationRequestProcessorService;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
        _tmsOptions = tmsOptions.Value;
    }

    public async Task<OrderListSummaryDto> GetSubOrdersSummaryAsync(bool todayOnly)
    {
        var scopedQuery = await ApplyScopeAsync(
            _context.OrderSubOrders
                .AsNoTracking()
                .AsQueryable());

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);
        var bangkokToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var (todayTimeToUseStartUtc, todayTimeToUseEndUtcExclusive) = GetBangkokDateRangeUtc(bangkokToday, bangkokToday);

        var query = todayOnly
            ? scopedQuery.Where(x => x.CreatedAt >= today && x.CreatedAt < tomorrow)
            : scopedQuery;

        var orderPlacedStatus = OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED);
        var aggregateCounts = await scopedQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = todayOnly
                    ? g.Count(x => x.CreatedAt >= today && x.CreatedAt < tomorrow)
                    : g.Count(),
                Today = g.Count(x => x.CreatedAt >= today && x.CreatedAt < tomorrow),
                TodoList = g.Count(x =>
                    x.CurrentStatus == orderPlacedStatus &&
                    (x.TimeToUse ??
                     (x.Order != null ? x.Order.TimeToUse : null) ??
                     (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) >= todayTimeToUseStartUtc &&
                    (x.TimeToUse ??
                     (x.Order != null ? x.Order.TimeToUse : null) ??
                     (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) < todayTimeToUseEndUtcExclusive)
            })
            .SingleOrDefaultAsync();

        var statusCountsFromDb = await query
            .GroupBy(x => x.CurrentStatus)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        return new OrderListSummaryDto
        {
            Total = aggregateCounts?.Total ?? 0,
            Today = todayOnly ? aggregateCounts?.Total ?? 0 : aggregateCounts?.Today ?? 0,
            TodoList = aggregateCounts?.TodoList ?? 0,
            StatusCounts = ActiveSubOrderStatuses
                .Select(status =>
                {
                    var dbStatus = OrderStatusMapper.ToDb(status);
                    return new OrderStatusCountDto
                    {
                        Status = dbStatus,
                        Count = statusCountsFromDb.TryGetValue(dbStatus, out var count) ? count : 0
                    };
                })
                .ToList()
        };
    }

    public async Task<GetSubOrdersResponseDto> GetSubOrdersAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        string? locationType,
        DateOnly? startDate,
        DateOnly? endDate,
        bool filterByTimeToUseDate = false)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = await ApplyScopeAsync(_context.OrderSubOrders
            .AsNoTracking()
            .AsQueryable());

        if (!string.IsNullOrWhiteSpace(status))
        {
            var trimmedStatus = NormalizeStatusSearchText(status);
            query = query.Where(x => x.CurrentStatus == trimmedStatus);
        }

        if (!string.IsNullOrWhiteSpace(locationType))
        {
            var trimmedLocationType = locationType.Trim().ToUpperInvariant();
            query = query.Where(x => x.LocationType.ToUpper() == trimmedLocationType);
        }

        if (filterByTimeToUseDate)
        {
            var (startDateTime, endDateTimeExclusive) = GetBangkokDateRangeUtc(startDate, endDate);
            if (startDateTime.HasValue)
            {
                query = query.Where(x =>
                    (x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) >= startDateTime.Value);
            }

            if (endDateTimeExclusive.HasValue)
            {
                query = query.Where(x =>
                    (x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) < endDateTimeExclusive.Value);
            }
        }
        else
        {
            var (startDateTime, endDateTimeExclusive) = GetDateRangeUtc(startDate, endDate);
            if (startDateTime.HasValue)
            {
                query = query.Where(x => x.CreatedAt >= startDateTime.Value);
            }

            if (endDateTimeExclusive.HasValue)
            {
                query = query.Where(x => x.CreatedAt < endDateTimeExclusive.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            var pattern = $"%{trimmedSearch}%";
            var normalizedStatusSearch = NormalizeStatusSearchText(trimmedSearch);
            var normalizedStatusPattern = $"%{normalizedStatusSearch}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.SubOrderNo, pattern) ||
                EF.Functions.ILike(x.LocationType, pattern) ||
                EF.Functions.ILike(x.SourceLocation, pattern) ||
                EF.Functions.ILike(x.CurrentStatus, pattern) ||
                EF.Functions.ILike(x.CurrentStatus, normalizedStatusPattern) ||
                (x.Order != null && (
                    EF.Functions.ILike(x.Order.OrderNo, pattern) ||
                    EF.Functions.ILike(x.Order.WONo, pattern) ||
                    EF.Functions.ILike(x.Order.DropoffStation, pattern) ||
                    EF.Functions.ILike(x.Order.CreatedByName, pattern))) ||
                x.SubItems.Any(item =>
                    EF.Functions.ILike(item.MaterialNo, pattern) ||
                    EF.Functions.ILike(item.MaterialDes, pattern)));
        }

        var now = DateTime.UtcNow;
        var terminalStatuses = new[]
        {
            OrderStatusMapper.ToDb(OrderStatus.COMPLETE),
            OrderStatusMapper.ToDb(OrderStatus.CANCEL),
            OrderStatusMapper.ToDb(OrderStatus.REJECT)
        };

        query = query
            .OrderByDescending(x =>
                (x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)).HasValue &&
                (x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) <= now &&
                !terminalStatuses.Contains(x.CurrentStatus))
            .ThenBy(x => !(x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)).HasValue)
            .ThenBy(x => x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null) ?? (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null))
            .ThenByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id);

        var total = await query.CountAsync();
        var rows = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(subOrder => new
            {
                subOrder.Id,
                subOrder.OrderId,
                OrderNo = subOrder.Order != null ? subOrder.Order.OrderNo : string.Empty,
                subOrder.SubOrderNo,
                subOrder.OrderType,
                subOrder.CurrentStatus,
                subOrder.TimeToUse,
                OrderTimeToUse = subOrder.Order != null ? subOrder.Order.TimeToUse : null,
                SummaryTimeToUse = subOrder.Order != null && subOrder.Order.SummarySnapshot != null ? subOrder.Order.SummarySnapshot.TimeToUse : null,
                WONo = subOrder.Order != null ? subOrder.Order.WONo : string.Empty,
                Line = subOrder.Order != null ? subOrder.Order.Line : string.Empty,
                Model = subOrder.Order != null ? subOrder.Order.Model : string.Empty,
                DropoffStation = subOrder.Order != null ? subOrder.Order.DropoffStation : string.Empty,
                DropoffStationCode = subOrder.Order != null ? subOrder.Order.DropoffStationCode : string.Empty,
                CreatedByName = subOrder.Order != null ? subOrder.Order.CreatedByName : string.Empty,
                subOrder.CreatedAt,
                subOrder.ConfirmAt,
                subOrder.ConfirmByName,
                subOrder.PreparingAt,
                subOrder.PreparingByName,
                subOrder.ShipmentAt,
                subOrder.ArriveAt,
                subOrder.CancelAt,
                subOrder.CancelByName,
                subOrder.CancelReason,
                subOrder.CompleteAt
            })
            .ToListAsync();

        return new GetSubOrdersResponseDto
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = rows.Select(row =>
            {
                var timeToUse = row.TimeToUse ?? row.OrderTimeToUse ?? row.SummaryTimeToUse;
                var timingState = OrderTimingCalculator.CalculateOrderTimingState(
                    timeToUse,
                    row.CurrentStatus,
                    row.CompleteAt);

                return new SubOrderListResponseItemDto
                {
                    Id = row.Id,
                    OrderId = row.OrderId,
                    OrderNo = row.OrderNo,
                    SubOrderNo = row.SubOrderNo,
                    OrderType = OrderApi.Domain.OrderType.Normalize(row.OrderType),
                    CurrentStatus = row.CurrentStatus,
                    ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateSubOrderProgress(row.CurrentStatus),
                    TimeToUseMinutesLeft = timingState.TimeToUseMinutesLeft,
                    TimeToUseAlertLevel = timingState.TimeToUseAlertLevel,
                    IsLateNow = timingState.IsLateNow,
                    WasLate = timingState.WasLate,
                    LateAt = timingState.LateAt,
                    WONo = row.WONo,
                    Line = row.Line,
                    Model = row.Model,
                    DropoffStation = row.DropoffStation,
                    DropoffStationCode = row.DropoffStationCode,
                    TimeToUse = timeToUse,
                    CreatedByName = row.CreatedByName,
                    CreatedAt = row.CreatedAt,
                    ConfirmAt = row.ConfirmAt ?? row.PreparingAt,
                    ConfirmByName = string.IsNullOrWhiteSpace(row.ConfirmByName) ? (string.IsNullOrWhiteSpace(row.PreparingByName) ? null : row.PreparingByName) : row.ConfirmByName,
                    PreparingAt = row.PreparingAt,
                    PreparingByName = string.IsNullOrWhiteSpace(row.PreparingByName) ? null : row.PreparingByName,
                    ShipmentAt = row.ShipmentAt,
                    ArriveAt = row.ArriveAt,
                    CancelAt = row.CancelAt,
                    CancelByName = string.IsNullOrWhiteSpace(row.CancelByName) ? null : row.CancelByName,
                    CancelReason = string.IsNullOrWhiteSpace(row.CancelReason) ? null : row.CancelReason,
                    CompleteAt = row.CompleteAt
                };
            }).ToList()
        };
    }

    public async Task<List<SubOrderDetailDto>> GetSubOrdersByOrderIdAsync(int orderId, int? subOrderId = null, int? orderItemId = null)
    {
        var query = _context.OrderSubOrders
            .AsNoTracking()
            .Where(x => x.OrderId == orderId);

        if (subOrderId.HasValue)
        {
            query = query.Where(x => x.Id == subOrderId.Value);
        }

        var subOrders = await query
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SummarySnapshot)
            .Include(x => x.Order)
                .ThenInclude(x => x!.OrderStepLogs)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .OrderBy(x => x.CreatedAt)
            .ThenBy(x => x.Id)
            .ToListAsync();

        return subOrders
            .Select(subOrder => MapDetail(subOrder, includeLots: true))
            .Select(detail => FilterDetailItems(detail, orderItemId))
            .ToList();
    }

    public async Task<SubOrderDetailDto?> GetSubOrderLotsByIdAsync(int subOrderId, int? orderItemId = null)
    {
        var subOrder = await _context.OrderSubOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SummarySnapshot)
            .Include(x => x.Order)
                .ThenInclude(x => x!.OrderStepLogs)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .FirstOrDefaultAsync(x => x.Id == subOrderId);

        if (subOrder == null || !await CanViewSubOrderAsync(subOrder, allowBusrunArrivedReceiver: true))
        {
            return null;
        }

        return FilterDetailItems(MapDetail(subOrder, includeLots: true), orderItemId);
    }

    public async Task<SubOrderDetailDto?> GetSubOrderByIdAsync(int id)
    {
        var subOrder = await _context.OrderSubOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SummarySnapshot)
            .Include(x => x.Order)
                .ThenInclude(x => x!.OrderStepLogs)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null || !await CanViewSubOrderAsync(subOrder, allowBusrunArrivedReceiver: true))
        {
            return null;
        }

        var submitPreparingRequest = await GetLatestSubmitPreparingRequestStateAsync(subOrder.Id);
        return MapDetail(subOrder, includeLots: false, submitPreparingRequest);
    }

    public async Task<ServiceResult> ConfirmPreparingAsync(int id, ConfirmPreparingDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subOrder = await _context.OrderSubOrders
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SubOrders)
            .Include(x => x.SubItems)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanViewSubOrderAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanConfirmSubOrderForCurrentUserAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to confirm sub order.");
        }

        if (subOrder.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Only ORDER_PLACED can be changed to PREPARING.");
        }

        var timeToUse = GetEffectiveTimeToUse(subOrder);
        if (!timeToUse.HasValue)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "TimeToUse is required before confirming sub order.");
        }

        var confirmState = OrderTimingCalculator.CalculateConfirmPreparingWindowState(
            timeToUse,
            subOrder.CurrentStatus,
            subOrder.LocationType);
        if (!confirmState.CanConfirmNow)
        {
            await transaction.RollbackAsync();
            var confirmMessage = OrderPermissionRules.IsWipLocationType(subOrder.LocationType)
                ? $"Sub order can be confirmed only within {OrderTimingCalculator.ConfirmPreparingWindowMinutes} minutes before TimeToUse. Confirm available at {confirmState.ConfirmAvailableAt:O}."
                : "Sub order can be confirmed from 1 day before the TimeToUse date.";
            return new ServiceResult(
                ServiceResultType.ValidationError,
                confirmMessage);
        }

        var previousStatus = subOrder.Order?.CurrentStatus;
        var confirmAt = dto.ConfirmAt ?? DateTime.UtcNow;
        subOrder.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.PREPARING);
        subOrder.ConfirmById = currentUser.Data!.UserId;
        subOrder.ConfirmByAuthUserKey = currentUser.Data.AuthUserKey;
        subOrder.ConfirmByName = currentUser.Data.UserName;
        subOrder.ConfirmAt = confirmAt;
        subOrder.PreparingById = currentUser.Data!.UserId;
        subOrder.PreparingByAuthUserKey = currentUser.Data.AuthUserKey;
        subOrder.PreparingByName = currentUser.Data.UserName;
        subOrder.PreparingAt = confirmAt;
        subOrder.LastActivityAt = confirmAt;
        subOrder.UpdatedAt = DateTime.UtcNow;

        await OrderParentStatusSyncer.SyncAsync(_context, subOrder.OrderId);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        if (subOrder.OrderId > 0)
        {
            await RefreshOrderReadModelAsync(subOrder.OrderId);
        }

        await PublishParentOrderStatusChangedAsync(
                subOrder.OrderId,
                subOrder.Id,
                confirmAt,
                currentUser.Data!.AuthUserKey,
                previousStatus);

        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<ServiceResult> SubmitPreparingAsync(int id, SubmitSubOrderPreparingDto dto, IReadOnlyCollection<IFormFile> images)
    {
        var submitPreparingStartedAt = DateTime.UtcNow;
        _logger.LogInformation(
            "SubmitPreparingAsync started for SubOrder {SubOrderId}. Items={ItemCount}, Images={ImageCount}, PrepareAt={PrepareAt}, PickupLocation={PickupLocation}, TransportMode={TransportMode}",
            id,
            dto.Items.Count,
            images.Count,
            dto.PrepareAt,
            dto.PickupLocation,
            dto.TransportMode);

        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            _logger.LogWarning(
                "SubmitPreparingAsync stopped before DB work for SubOrder {SubOrderId}: {ErrorMessage}",
                id,
                currentUser.ErrorMessage);
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        var currentProfile = await GetCurrentUserProfileAsync();
        var isAdminUser = IsCurrentUserAdmin(currentProfile);
        _logger.LogInformation(
            "SubmitPreparingAsync resolved user profile for SubOrder {SubOrderId}. RoleName={RoleName}, IsAdmin={IsAdmin}",
            id,
            currentProfile?.RoleName,
            isAdminUser);

        _logger.LogInformation("SubmitPreparingAsync opening transaction for SubOrder {SubOrderId}.", id);
        await using var transaction = await _context.Database.BeginTransactionAsync();

        _logger.LogInformation("SubmitPreparingAsync loading sub order graph for SubOrder {SubOrderId}.", id);
        var subOrder = await _context.OrderSubOrders
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SubOrders)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null)
        {
            _logger.LogWarning("SubmitPreparingAsync could not find SubOrder {SubOrderId}.", id);
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanViewSubOrderAsync(subOrder))
        {
            _logger.LogWarning("SubmitPreparingAsync denied by scope check for SubOrder {SubOrderId}.", id);
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanSubmitSubOrderForCurrentUserAsync(subOrder))
        {
            _logger.LogWarning(
                "SubmitPreparingAsync denied by permission for SubOrder {SubOrderId}. LocationType={LocationType}",
                id,
                subOrder.LocationType);
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to submit preparing.");
        }

        if (subOrder.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.PREPARING))
        {
            _logger.LogWarning(
                "SubmitPreparingAsync rejected by status for SubOrder {SubOrderId}. CurrentStatus={CurrentStatus}",
                id,
                subOrder.CurrentStatus);
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "QtyPrepare can be submitted only when sub order status is PREPARING.");
        }

        var transportModeResult = ResolveSubmitPreparingTransportMode(subOrder.LocationType, dto);
        if (!transportModeResult.IsSuccess)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, transportModeResult.ErrorMessage);
        }

        var duplicateSubItemIds = dto.Items
            .GroupBy(x => x.OrderSubItemId)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        if (duplicateSubItemIds.Count > 0)
        {
            _logger.LogWarning(
                "SubmitPreparingAsync rejected due to duplicate sub item ids for SubOrder {SubOrderId}: {DuplicateSubItemIds}",
                id,
                string.Join(", ", duplicateSubItemIds));
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, $"Duplicate OrderSubItemId in request: {string.Join(", ", duplicateSubItemIds)}");
        }

        if (dto.Items.Count != subOrder.SubItems.Count)
        {
            _logger.LogWarning(
                "SubmitPreparingAsync rejected due to item count mismatch for SubOrder {SubOrderId}. RequestItems={RequestItems}, SubOrderItems={SubOrderItems}",
                id,
                dto.Items.Count,
                subOrder.SubItems.Count);
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "QtyPrepare must be submitted for every sub order item.");
        }

        var subItemMap = subOrder.SubItems.ToDictionary(x => x.Id, x => x);
        foreach (var requestItem in dto.Items)
        {
            if (!subItemMap.TryGetValue(requestItem.OrderSubItemId, out var subItem))
            {
                _logger.LogWarning(
                    "SubmitPreparingAsync rejected because OrderSubItem {OrderSubItemId} was not found in SubOrder {SubOrderId}.",
                    requestItem.OrderSubItemId,
                    id);
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"OrderSubItem {requestItem.OrderSubItemId} not found in this sub order.");
            }

            if (requestItem.QtyPrepare > subItem.QtyRequest)
            {
                _logger.LogWarning(
                    "SubmitPreparingAsync rejected because QtyPrepare exceeds QtyRequest. SubOrder {SubOrderId}, OrderSubItem {OrderSubItemId}, QtyPrepare={QtyPrepare}, QtyRequest={QtyRequest}",
                    id,
                    requestItem.OrderSubItemId,
                    requestItem.QtyPrepare,
                    subItem.QtyRequest);
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"QtyPrepare cannot exceed QtyRequest for OrderSubItem {requestItem.OrderSubItemId}.");
            }

            var lotQty = requestItem.Lots.Sum(x => x.Qty);
            if (lotQty != requestItem.QtyPrepare)
            {
                _logger.LogWarning(
                    "SubmitPreparingAsync rejected because lot qty mismatch. SubOrder {SubOrderId}, OrderSubItem {OrderSubItemId}, LotQty={LotQty}, QtyPrepare={QtyPrepare}",
                    id,
                    requestItem.OrderSubItemId,
                    lotQty,
                    requestItem.QtyPrepare);
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"Lots Qty total must equal QtyPrepare for OrderSubItem {requestItem.OrderSubItemId}.");
            }

            var isPartialPrepare = requestItem.QtyPrepare != subItem.QtyRequest;
            var trimmedReason = requestItem.Reason?.Trim() ?? string.Empty;
            if (isPartialPrepare && string.IsNullOrWhiteSpace(trimmedReason))
            {
                _logger.LogWarning(
                    "SubmitPreparingAsync rejected because reason is missing for partial prepare. SubOrder {SubOrderId}, OrderSubItem {OrderSubItemId}",
                    id,
                    requestItem.OrderSubItemId);
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"Reason is required when QtyPrepare does not equal QtyRequest for OrderSubItem {requestItem.OrderSubItemId}.");
            }

        }
        var prepareAt = dto.PrepareAt ?? DateTime.UtcNow;
        var transportMode = transportModeResult.Data!;
        var defaultPickupLocation = GetDefaultPickupLocationForTransportMode(transportMode);
        var resolvedHeaderPickupLocation = ResolveSubmitPreparingPickupLocation(
            transportMode,
            dto.PickupLocation,
            defaultPickupLocation);
        foreach (var requestItem in dto.Items)
        {
            var subItem = subItemMap[requestItem.OrderSubItemId];
            subItem.QtyPrepare = requestItem.QtyPrepare;
            subItem.BoxQty = requestItem.BoxQty;
            subItem.PrepareReason = requestItem.QtyPrepare != subItem.QtyRequest
                ? requestItem.Reason?.Trim() ?? string.Empty
                : string.Empty;
            subItem.PickupLocation = ResolveSubmitPreparingPickupLocation(
                transportMode,
                requestItem.PickupLocation,
                requestItem.Lots.Select(x => x.PickupLocation),
                resolvedHeaderPickupLocation,
                defaultPickupLocation);
            subItem.UpdatedAt = DateTime.UtcNow;

            _context.OrderSubItemPrepareLots.RemoveRange(subItem.PrepareLots);
            subItem.PrepareLots.Clear();

            foreach (var lot in requestItem.Lots)
            {
                var lotPickupLocation = ResolveSubmitPreparingPickupLocation(
                    transportMode,
                    lot.PickupLocation,
                    subItem.PickupLocation,
                    resolvedHeaderPickupLocation,
                    defaultPickupLocation);

                subItem.PrepareLots.Add(new OrderSubItemPrepareLot
                {
                    OrderSubItemId = subItem.Id,
                    LotNo = lot.LotNo.Trim(),
                    PartNo = string.IsNullOrWhiteSpace(lot.PartNo) ? subItem.MaterialNo : lot.PartNo.Trim(),
                    Qty = lot.Qty,
                    TotalWeight = lot.TotalWeight,
                    Location = string.IsNullOrWhiteSpace(lot.Location) ? null : lot.Location.Trim(),
                    PickupLocation = lotPickupLocation,
                    CreatedAt = prepareAt
                });
            }
        }

        subOrder.TransportMode = transportMode;
        subOrder.LastActivityAt = prepareAt;
        subOrder.UpdatedAt = DateTime.UtcNow;

        _logger.LogInformation("SubmitPreparingAsync saving initial changes for SubOrder {SubOrderId}.", id);
        await _context.SaveChangesAsync();
        var submitPreparingPayload = new SubmitSubOrderPreparingOutboxPayload
        {
            OrderId = subOrder.OrderId,
            SubOrderId = subOrder.Id,
            PrepareAt = prepareAt,
            PickupLocation = resolvedHeaderPickupLocation,
            TransportMode = transportMode,
            Options = dto.Options,
            RequestedByAuthUserKey = currentUser.Data!.AuthUserKey,
            RequestedByName = currentUser.Data.UserName,
            AuthorizationHeader = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString(),
            Items = dto.Items.Select(requestItem => new SubmitSubOrderPreparingOutboxItemPayload
            {
                OrderSubItemId = requestItem.OrderSubItemId,
                QtyPrepare = requestItem.QtyPrepare,
                BoxQty = requestItem.BoxQty,
                PickupLocation = ResolveSubmitPreparingPickupLocation(
                    transportMode,
                    requestItem.PickupLocation,
                    resolvedHeaderPickupLocation,
                    defaultPickupLocation),
                Reason = requestItem.Reason,
                Lots = requestItem.Lots
                    .Select(lot => new PrepareOrderItemLotDto
                    {
                        LotNo = lot.LotNo,
                        PartNo = lot.PartNo,
                        Description = lot.Description,
                        Unit = lot.Unit,
                        Qty = lot.Qty,
                        TotalWeight = lot.TotalWeight,
                        Location = lot.Location,
                        PickupLocation = ResolveSubmitPreparingPickupLocation(
                            transportMode,
                            lot.PickupLocation,
                            requestItem.PickupLocation,
                            resolvedHeaderPickupLocation,
                            defaultPickupLocation)
                    })
                    .ToList()
            }).ToList(),
            Images = await BuildSubmitPreparingImagesAsync(images)
        };

        var existingRequest = await _context.OrderIntegrationRequests
            .FirstOrDefaultAsync(x =>
                x.OrderId == subOrder.OrderId &&
                x.SubOrderId == subOrder.Id &&
                x.RequestType == OrderIntegrationRequestTypes.SubmitPreparing);

        if (existingRequest != null && IsActiveSubmitPreparingRequest(existingRequest.Status))
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "Submit preparing is already in progress for this sub order.");
        }

        int integrationRequestId;
        if (existingRequest == null)
        {
            var newRequest = new OrderIntegrationRequest
            {
                OrderId = subOrder.OrderId,
                SubOrderId = subOrder.Id,
                RequestType = OrderIntegrationRequestTypes.SubmitPreparing,
                Status = OrderIntegrationRequestStatuses.Pending,
                WarehouseStatus = OrderIntegrationRequestStatuses.Pending,
                TmsStatus = OrderIntegrationRequestStatuses.Pending,
                PayloadJson = JsonSerializer.Serialize(submitPreparingPayload),
                AttemptCount = 0,
                WarehouseAttemptCount = 0,
                TmsAttemptCount = 0,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _context.OrderIntegrationRequests.Add(newRequest);
            integrationRequestId = newRequest.Id;
        }
        else
        {
            existingRequest.Status = OrderIntegrationRequestStatuses.Pending;
            existingRequest.WarehouseStatus = OrderIntegrationRequestStatuses.Pending;
            existingRequest.TmsStatus = OrderIntegrationRequestStatuses.Pending;
            existingRequest.PayloadJson = JsonSerializer.Serialize(submitPreparingPayload);
            existingRequest.LockedAt = null;
            existingRequest.CompletedAt = null;
            existingRequest.LastErrorMessage = null;
            existingRequest.WarehouseLockedAt = null;
            existingRequest.WarehouseCompletedAt = null;
            existingRequest.WarehouseLastErrorMessage = null;
            existingRequest.TmsLockedAt = null;
            existingRequest.TmsCompletedAt = null;
            existingRequest.TmsLastErrorMessage = null;
            existingRequest.UpdatedAt = DateTime.UtcNow;
            integrationRequestId = existingRequest.Id;
        }

        await _context.SaveChangesAsync();
        if (integrationRequestId == 0 && existingRequest == null)
        {
            integrationRequestId = await _context.OrderIntegrationRequests
                .Where(x =>
                    x.OrderId == subOrder.OrderId &&
                    x.SubOrderId == subOrder.Id &&
                    x.RequestType == OrderIntegrationRequestTypes.SubmitPreparing)
                .Select(x => x.Id)
                .SingleAsync();
        }
        await transaction.CommitAsync();
        _logger.LogInformation(
            "SubmitPreparingAsync committed initial prepare data for SubOrder {SubOrderId} in {ElapsedMs}ms.",
            id,
            (DateTime.UtcNow - submitPreparingStartedAt).TotalMilliseconds);

        var processResult = await _orderIntegrationRequestProcessorService.ProcessSubmitPreparingRequestAsync(integrationRequestId);
        await RefreshOrderReadModelAsync(subOrder.OrderId);
        return processResult;
    }

    private static bool IsActiveSubmitPreparingRequest(string? status)
    {
        return string.Equals(status, OrderIntegrationRequestStatuses.Pending, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(status, OrderIntegrationRequestStatuses.Processing, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ServiceResult> RetryTmsDispatchAsync(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subOrder = await _context.OrderSubOrders
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SubOrders)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.OrderItem)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanViewSubOrderAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanSubmitSubOrderForCurrentUserAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to retry TMS dispatch.");
        }

        if (string.Equals(subOrder.CurrentStatus, OrderStatusMapper.ToDb(OrderStatus.SHIPMENT), StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(subOrder.TmsOrderNo))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.Success);
        }

        if (!string.Equals(subOrder.CurrentStatus, OrderStatusMapper.ToDb(OrderStatus.PREPARING), StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "TMS dispatch can be retried only while sub order is PREPARING.");
        }

        if (!subOrder.WarehouseAssignedAt.HasValue)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Warehouse assignment is not completed yet. Submit preparing first.");
        }

        if (!subOrder.SubItems.SelectMany(x => x.PrepareLots).Any())
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "TMS dispatch requires prepared lots.");
        }

        var existingRequest = await _context.OrderIntegrationRequests
            .FirstOrDefaultAsync(x =>
                x.SubOrderId == subOrder.Id &&
                x.RequestType == OrderIntegrationRequestTypes.SubmitPreparing,
                cancellationToken: default);

        if (existingRequest == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "No submit preparing request found to retry. Please submit preparing again.");
        }

        if (string.Equals(existingRequest.Status, OrderIntegrationRequestStatuses.Succeeded, StringComparison.OrdinalIgnoreCase))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.Success);
        }

        existingRequest.Status = OrderIntegrationRequestStatuses.Pending;
        existingRequest.LockedAt = null;
        existingRequest.CompletedAt = null;
        existingRequest.TmsStatus = OrderIntegrationRequestStatuses.Pending;
        existingRequest.TmsLockedAt = null;
        existingRequest.TmsCompletedAt = null;
        existingRequest.TmsLastErrorMessage = null;
        existingRequest.UpdatedAt = DateTime.UtcNow;

        subOrder.LastActivityAt = DateTime.UtcNow;
        subOrder.UpdatedAt = DateTime.UtcNow;
        var integrationRequestId = existingRequest.Id;

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var processResult = await _orderIntegrationRequestProcessorService.ProcessSubmitPreparingRequestAsync(integrationRequestId);
        await RefreshOrderReadModelAsync(subOrder.OrderId);

        return processResult;
    }

    public async Task<ServiceResult> CancelOrderAsync(int id, CancelOrderDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subOrder = await _context.OrderSubOrders
            .Include(x => x.Order)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanViewSubOrderAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanCancelSubOrderAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to cancel sub order.");
        }

        await transaction.CommitAsync();
        return await ChangeTerminalStatusAsync(
            id,
            OrderStatusMapper.ToDb(OrderStatus.CANCEL),
            dto.Reason,
            dto.CancelAt ?? DateTime.UtcNow);
    }

    public async Task<ServiceResult> RejectOrderAsync(int id, RejectOrderDto dto)
    {
        return await ChangeTerminalStatusAsync(
            id,
            OrderStatusMapper.ToDb(OrderStatus.REJECT),
            dto.Reason,
            dto.RejectAt ?? DateTime.UtcNow);
    }

    private async Task<ServiceResult> ChangeTerminalStatusAsync(
        int id,
        string status,
        string reason,
        DateTime changedAt)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var subOrder = await _context.OrderSubOrders
            .Include(x => x.Order)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (subOrder == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (!await CanViewSubOrderAsync(subOrder))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "SubOrder not found.");
        }

        if (subOrder.CurrentStatus == status)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, $"SubOrder is already {status}.");
        }

        if (subOrder.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Canceled sub order cannot be changed.");
        }

        if (status == OrderStatusMapper.ToDb(OrderStatus.REJECT) &&
            subOrder.SubItems.Any(x => x.QtyReceive > 0))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "SubOrder cannot be rejected after any quantity has been received.");
        }

        var previousStatus = subOrder.Order?.CurrentStatus;
        subOrder.CurrentStatus = status;
        subOrder.LastActivityAt = changedAt;
        subOrder.UpdatedAt = DateTime.UtcNow;

        if (status == OrderStatusMapper.ToDb(OrderStatus.CANCEL))
        {
            subOrder.CancelById = currentUser.Data!.UserId;
            subOrder.CancelByAuthUserKey = currentUser.Data.AuthUserKey;
            subOrder.CancelByName = currentUser.Data.UserName;
            subOrder.CancelAt = changedAt;
            subOrder.CancelReason = reason?.Trim() ?? string.Empty;
            subOrder.CompleteAt = changedAt;
        }
        else if (status == OrderStatusMapper.ToDb(OrderStatus.REJECT))
        {
            subOrder.RejectById = currentUser.Data!.UserId;
            subOrder.RejectByAuthUserKey = currentUser.Data.AuthUserKey;
            subOrder.RejectByName = currentUser.Data.UserName;
            subOrder.RejectAt = changedAt;
            subOrder.RejectReason = reason?.Trim() ?? string.Empty;
        }

        await OrderParentStatusSyncer.SyncAsync(_context, subOrder.OrderId);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        if (subOrder.OrderId > 0)
        {
            await RefreshOrderReadModelAsync(subOrder.OrderId);
        }

        await PublishParentOrderStatusChangedAsync(
            subOrder.OrderId,
            subOrder.Id,
            changedAt,
            currentUser.Data!.AuthUserKey,
            previousStatus);

        return new ServiceResult(ServiceResultType.Success);
    }

    private async Task RefreshOrderReadModelAsync(int orderId)
    {
        try
        {
            await _orderReadModelDirtyQueueService.EnqueueOrderAsync(orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enqueue order {OrderId} for read-model refresh after sub order commit.", orderId);
        }

        try
        {
            await _orderReadModelRefreshService.RefreshOrderReadModelAsync(orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh order {OrderId} read model after sub order commit.", orderId);
        }
    }

    private async Task PublishParentOrderStatusChangedAsync(
        int orderId,
        int subOrderId,
        DateTime changedAt,
        string? changedByAuthUserKey,
        string? previousStatus = null)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(x => x.SubOrders)
            .FirstOrDefaultAsync(x => x.Id == orderId);

        if (order == null)
        {
            return;
        }

        var subOrder = order.SubOrders.FirstOrDefault(x => x.Id == subOrderId);

        await _realtimePublisher.PublishOrderStatusChangedAsync(
            new OrderStatusChangedRealtimeDto
            {
                EventType = RealtimeEventNames.OrderStatusChanged,
                OrderId = order.Id,
                SubOrderId = subOrderId,
                OrderNo = order.OrderNo,
                SubOrderNo = subOrder?.SubOrderNo,
                Line = order.Line,
                LocationType = subOrder?.LocationType ?? "Order",
                DropoffStation = order.DropoffStation,
                CreatedByAuthUserKey = order.CreatedByAuthUserKey,
                PreviousStatus = previousStatus,
                CurrentStatus = order.CurrentStatus,
                ProgressPercent = OrderProgressCalculator.CalculateOrderProgress(order.SubOrders),
                ChangedAt = changedAt,
                ChangedByAuthUserKey = changedByAuthUserKey
            });
    }

    private async Task<IQueryable<OrderSubOrder>> ApplyScopeAsync(IQueryable<OrderSubOrder> query)
    {
        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        var profile = await GetCurrentUserProfileAsync();

        if (IsSubOrderVisibilityBypassed(profile))
        {
            return query;
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return query.Where(x =>
                x.Order != null &&
                (
                    (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                    (
                        x.LocationType != null &&
                        (x.LocationType.ToUpper() == "WIP" ||
                         x.LocationType.ToUpper() == "WORK_IN_PROCESS")
                    )
                ));
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            var visibleDropoffStations = await GetNormalizedVisibleDropoffStationsAsync();
            if (visibleDropoffStations.Count == 0)
            {
                return query.Where(x =>
                    x.Order != null &&
                    !string.IsNullOrWhiteSpace(authUserKey) &&
                    x.Order.CreatedByAuthUserKey == authUserKey);
            }

            return query.Where(x =>
                x.Order != null &&
                (
                    (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                    (!string.IsNullOrWhiteSpace(x.Order.DropoffStation) &&
                     x.LocationType != null &&
                     (x.LocationType.ToUpper() == "WIP" ||
                      x.LocationType.ToUpper() == "WORK_IN_PROCESS") &&
                     (
                         visibleDropoffStations.Contains(x.Order.DropoffStation) ||
                         visibleDropoffStations.Contains(
                             x.Order.DropoffStation.Replace("LINE-", string.Empty)
                                 .Replace("LINE_", string.Empty)
                                 .Replace("LINE ", string.Empty))))
                ));
        }

        var accessibleLocationTypes = GetSubOrderVisibleLocationTypes(profile)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(profile))
        {
            return accessibleLocationTypes.Count == 0
                ? query.Where(_ => false)
                : query.Where(x =>
                    x.Order != null &&
                    (
                        (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                        accessibleLocationTypes.Contains(x.LocationType.ToUpper())
                    ));
        }

        if (string.IsNullOrWhiteSpace(authUserKey) && accessibleLocationTypes.Count == 0)
        {
            return query.Where(_ => false);
        }

        if (OrderPermissionRules.IsProductionSupervisor(profile))
        {
            var productionSupervisorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (productionSupervisorDropoffStations.Count > 0)
            {
                return query.Where(x =>
                    x.Order != null &&
                    (
                        (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                        productionSupervisorDropoffStations.Contains(x.Order.DropoffStation) ||
                        productionSupervisorDropoffStations.Contains(
                            x.Order.DropoffStation.Replace("LINE-", string.Empty)
                                .Replace("LINE_", string.Empty)
                                .Replace("LINE ", string.Empty)) ||
                        accessibleLocationTypes.Contains(x.LocationType.ToUpper())
                    ));
            }
        }

        return query.Where(x =>
            x.Order != null &&
            (
                (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                accessibleLocationTypes.Contains(x.LocationType.ToUpper())
            ));
    }

    private async Task<bool> CanViewSubOrderAsync(
        OrderSubOrder subOrder,
        bool allowBusrunArrivedReceiver = false)
    {
        var order = subOrder.Order;
        if (order == null)
        {
            return false;
        }

        var profile = await GetCurrentUserProfileAsync();
        if (IsSubOrderVisibilityBypassed(profile))
        {
            return true;
        }

        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(profile))
        {
            var departmentWideAuthUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (!string.IsNullOrWhiteSpace(departmentWideAuthUserKey) &&
                string.Equals(order.CreatedByAuthUserKey, departmentWideAuthUserKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var departmentWideLocationType = NormalizeLocationTypeKey(subOrder.LocationType);
            return GetSubOrderVisibleLocationTypes(profile)
                .Any(locationType => string.Equals(departmentWideLocationType, locationType, StringComparison.OrdinalIgnoreCase));
        }

        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (!string.IsNullOrWhiteSpace(authUserKey) &&
            string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return OrderPermissionRules.IsWipLocationType(subOrder.LocationType);
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            var visibleDropoffStations = await GetNormalizedVisibleDropoffStationsAsync();
            if (!string.IsNullOrWhiteSpace(order.DropoffStation) &&
                OrderPermissionRules.IsWipLocationType(subOrder.LocationType) &&
                (
                    visibleDropoffStations.Contains(order.DropoffStation) ||
                    visibleDropoffStations.Contains(
                        order.DropoffStation.Replace("LINE-", string.Empty)
                            .Replace("LINE_", string.Empty)
                            .Replace("LINE ", string.Empty))))
            {
                return true;
            }

            return false;
        }

        if (OrderPermissionRules.IsProductionSupervisor(profile))
        {
            var productionSupervisorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (!string.IsNullOrWhiteSpace(order.DropoffStation) &&
                (productionSupervisorDropoffStations.Contains(order.DropoffStation) ||
                 productionSupervisorDropoffStations.Contains(
                     order.DropoffStation.Replace("LINE-", string.Empty)
                         .Replace("LINE_", string.Empty)
                         .Replace("LINE ", string.Empty))))
            {
                return true;
            }
        }

        if (allowBusrunArrivedReceiver && OrderPermissionRules.CanViewArrivedNonMatchingSubOrder(profile, subOrder))
        {
            return true;
        }

        var normalizedLocationType = NormalizeLocationTypeKey(subOrder.LocationType);
        var normalizedSubOrderNo = subOrder.SubOrderNo.Trim();
        return GetSubOrderVisibleLocationTypes(profile)
            .Any(locationType =>
                string.Equals(normalizedLocationType, locationType, StringComparison.OrdinalIgnoreCase) ||
                normalizedSubOrderNo.EndsWith($"-{locationType}", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<AppUser?> GetCurrentUserProfileAsync()
    {
        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive);
    }

    private bool IsCurrentUserAdmin(AppUser? profile)
    {
        if (AccessRoles.IsAdmin(profile))
        {
            return true;
        }

        var user = _httpContextAccessor.HttpContext?.User;
        return user?.Claims.Any(c =>
            c.Type is ClaimTypes.Role or "role" or "roles" &&
            AccessRoles.IsAdmin(c.Value)) == true;
    }

    private static bool IsSubOrderVisibilityBypassed(AppUser? profile)
    {
        if (AccessRoles.IsAdmin(profile))
        {
            return true;
        }

        var roleName = profile?.RoleName;
        var departmentName = AccessRoles.GetDepartmentName(profile);
        return IsEngineerRoleOrDepartment(roleName, departmentName);
    }

    private static IReadOnlyCollection<string> GetSubOrderVisibleLocationTypes(AppUser? profile)
    {
        if (profile == null)
        {
            return [];
        }

        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Warehouse];
        }

        if (string.Equals(departmentName, "WIP", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.WorkInProcess];
        }

        if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Busrun];
        }

        if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Ptm];
        }

        if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Smt];
        }

        var locationTypes = new[] { "Warehouse", "Busrun", "Production", "SMT", "PTM" };
        var visibleLocationTypes = locationTypes
            .Where(locationType =>
                AccessRoles.IsOperatorInDepartment(profile, locationType) ||
                AccessRoles.IsSupervisorInDepartment(profile, locationType))
            .Select(NormalizeLocationTypeKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return visibleLocationTypes
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsEngineerRoleOrDepartment(string? roleName, string? departmentName)
    {
        if (string.Equals(departmentName, "IE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "AE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "Engineer", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "Engineering", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(roleName))
        {
            return false;
        }

        return string.Equals(roleName, "Engineer", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("Engineer", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("_IE", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("IE_", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("_AE", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("AE_", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeLocationTypeKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private async Task<HashSet<string>> GetNormalizedAccessibleDropoffStationsAsync()
    {
        var accessibleDropoffStations = await _accessPolicyService.GetAccessibleDropoffStationsAsync();
        return accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string NormalizeDropoffStationKey(string? value)
    {
        return LineNameNormalizer.NormalizeKey(value);
    }

    private async Task<bool> CanConfirmSubOrderForCurrentUserAsync(OrderSubOrder subOrder)
    {
        var profile = await GetCurrentUserProfileAsync();
        if (IsCurrentUserAdmin(profile))
        {
            return true;
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return false;
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            return await CanWipOperatorActOnSubOrderAsync(subOrder);
        }

        return IsDepartmentOperatorForSubOrder(profile, subOrder);
    }

    private async Task<bool> CanSubmitSubOrderForCurrentUserAsync(OrderSubOrder subOrder)
    {
        return await CanConfirmSubOrderForCurrentUserAsync(subOrder);
    }

    private async Task<bool> CanCancelSubOrderAsync(OrderSubOrder subOrder)
    {
        var profile = await GetCurrentUserProfileAsync();
        if (IsCurrentUserAdmin(profile))
        {
            return true;
        }

        var order = subOrder.Order;
        if (order == null)
        {
            return false;
        }

        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return OrderPermissionRules.IsWipLocationType(subOrder.LocationType) ||
                   (!string.IsNullOrWhiteSpace(authUserKey) &&
                    string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase));
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "Busrun"))
        {
            return OrderPermissionRules.IsBusrunLocationType(subOrder.LocationType);
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "Warehouse"))
        {
            return string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Warehouse, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "SMT"))
        {
            return string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Smt, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "PTM"))
        {
            return string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Ptm, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    private async Task<bool> CanWipOperatorActOnSubOrderAsync(OrderSubOrder subOrder)
    {
        var order = subOrder.Order;
        if (order == null || !OrderPermissionRules.IsWipLocationType(subOrder.LocationType))
        {
            return false;
        }

        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return false;
        }

        var accessibleDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
        if (accessibleDropoffStations.Count == 0)
        {
            return false;
        }

        return accessibleDropoffStations.Contains(order.DropoffStation) ||
               accessibleDropoffStations.Contains(
                   order.DropoffStation.Replace("LINE-", string.Empty)
                       .Replace("LINE_", string.Empty)
                       .Replace("LINE ", string.Empty));
    }

    private static bool IsDepartmentOperatorForSubOrder(AppUser? profile, OrderSubOrder subOrder)
    {
        if (profile == null)
        {
            return false;
        }

        return (AccessRoles.IsOperatorInDepartment(profile, "Busrun") && OrderPermissionRules.IsBusrunLocationType(subOrder.LocationType)) ||
               (AccessRoles.IsOperatorInDepartment(profile, "Warehouse") && string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Warehouse, StringComparison.OrdinalIgnoreCase)) ||
               (AccessRoles.IsOperatorInDepartment(profile, "SMT") && string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Smt, StringComparison.OrdinalIgnoreCase)) ||
               (AccessRoles.IsOperatorInDepartment(profile, "PTM") && string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Ptm, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<HashSet<string>> GetNormalizedManageableDropoffStationsAsync()
    {
        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return [];
        }

        var manageableDropoffStations = await _context.UserLineAccesses
            .AsNoTracking()
            .Where(x =>
                x.AppUser != null &&
                x.AppUser.AuthUserKey == authUserKey &&
                x.CanManage &&
                x.AppLine != null &&
                x.AppUser.IsActive)
            .Select(x => x.AppLine!.LineName)
            .Distinct()
            .ToListAsync();

        return manageableDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<HashSet<string>> GetNormalizedVisibleDropoffStationsAsync()
    {
        var visibleDropoffStations = await _accessPolicyService.GetAccessibleDropoffStationsAsync();
        return visibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static OrderTimingCalculator.OrderTimingState CalculateSubOrderTimingState(
        OrderSubOrder subOrder,
        DateTime? timeToUse)
    {
        var alertState = OrderTimingCalculator.CalculateTimeToUseAlertState(
            timeToUse,
            subOrder.CurrentStatus,
            subOrder.CompleteAt);
        var confirmState = OrderTimingCalculator.CalculateConfirmPreparingWindowState(
            timeToUse,
            subOrder.CurrentStatus,
            subOrder.LocationType);

        return new OrderTimingCalculator.OrderTimingState(
            alertState.MinutesLeft,
            alertState.AlertLevel,
            alertState.IsLateNow,
            alertState.WasLate,
            alertState.LateAt,
            confirmState.ConfirmAvailableAt,
            confirmState.MinutesLeft,
            confirmState.CanConfirmNow);
    }

    private static SubOrderListItemDto MapListItem(OrderSubOrder subOrder)
    {
        var order = subOrder.Order;
        var timeToUse = GetEffectiveTimeToUse(subOrder);
        var timingState = CalculateSubOrderTimingState(subOrder, timeToUse);

        return new SubOrderListItemDto
        {
            Id = subOrder.Id,
            OrderId = subOrder.OrderId,
            OrderNo = order?.OrderNo ?? string.Empty,
            SubOrderNo = subOrder.SubOrderNo,
            LocationType = subOrder.LocationType,
            SourceLocation = subOrder.SourceLocation,
            PickupLocation = GetCombinedPickupLocationText(subOrder.SubItems.Select(x => x.PickupLocation)),
            TransportMode = subOrder.TransportMode,
            CurrentStatus = subOrder.CurrentStatus,
            ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateSubOrderProgress(subOrder.CurrentStatus),
            TimeToUseMinutesLeft = timingState.TimeToUseMinutesLeft,
            TimeToUseAlertLevel = timingState.TimeToUseAlertLevel,
            IsLateNow = timingState.IsLateNow,
            WasLate = timingState.WasLate,
            LateAt = timingState.LateAt,
            ConfirmAvailableAt = timingState.ConfirmAvailableAt,
            ConfirmMinutesLeft = timingState.ConfirmMinutesLeft,
            CanConfirmNow = timingState.CanConfirmNow,
            WONo = order?.WONo ?? string.Empty,
            Line = order?.Line ?? string.Empty,
            Model = order?.Model ?? string.Empty,
            DropoffStation = order?.DropoffStation ?? string.Empty,
            DropoffStationCode = order?.DropoffStationCode ?? string.Empty,
            IdDropoff = order?.IdDropoffStation,
            Station = order?.Station ?? string.Empty,
            TimeToUse = timeToUse,
            CreatedByName = order?.CreatedByName ?? string.Empty,
            CreatedAt = subOrder.CreatedAt,
            ConfirmAt = subOrder.ConfirmAt ?? subOrder.PreparingAt,
            ConfirmByName = string.IsNullOrWhiteSpace(subOrder.ConfirmByName) ? (string.IsNullOrWhiteSpace(subOrder.PreparingByName) ? null : subOrder.PreparingByName) : subOrder.ConfirmByName,
            PreparingAt = subOrder.PreparingAt,
            PreparingByName = string.IsNullOrWhiteSpace(subOrder.PreparingByName) ? null : subOrder.PreparingByName,
            ShipmentAt = subOrder.ShipmentAt,
            ArriveAt = subOrder.ArriveAt,
            CancelAt = subOrder.CancelAt,
            CancelByName = string.IsNullOrWhiteSpace(subOrder.CancelByName) ? null : subOrder.CancelByName,
            CancelReason = string.IsNullOrWhiteSpace(subOrder.CancelReason) ? null : subOrder.CancelReason,
            CompleteAt = subOrder.CompleteAt,
            RejectAt = subOrder.RejectAt,
            RejectByName = string.IsNullOrWhiteSpace(subOrder.RejectByName) ? null : subOrder.RejectByName,
            RejectReason = string.IsNullOrWhiteSpace(subOrder.RejectReason) ? null : subOrder.RejectReason,
            TMSOrderNo = subOrder.TmsOrderNo,
            WarehouseAssignedAt = subOrder.WarehouseAssignedAt,
            TmsDispatchLastError = subOrder.TmsDispatchLastError?.Trim(),
            ItemCount = subOrder.SubItems.Count,
            QtyRequestTotal = subOrder.SubItems.Sum(x => x.QtyRequest),
            QtyPrepareTotal = subOrder.SubItems.Sum(x => x.QtyPrepare),
            QtyReceiveTotal = GetEffectiveQtyReceiveTotal(subOrder.SubItems)
        };
    }

    private static DateTime? GetEffectiveTimeToUse(OrderSubOrder subOrder)
    {
        return subOrder.TimeToUse ?? subOrder.Order?.TimeToUse ?? subOrder.Order?.SummarySnapshot?.TimeToUse;
    }

    private static string NormalizeDispatchErrorMessage(string? errorMessage, string fallbackMessage)
    {
        return string.IsNullOrWhiteSpace(errorMessage)
            ? fallbackMessage
            : errorMessage.Trim();
    }

    private async Task<SubmitPreparingRequestState?> GetLatestSubmitPreparingRequestStateAsync(int subOrderId)
    {
        return await _context.OrderIntegrationRequests
            .AsNoTracking()
            .Where(x =>
                x.SubOrderId == subOrderId &&
                x.RequestType == OrderIntegrationRequestTypes.SubmitPreparing)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new SubmitPreparingRequestState
            {
                Status = x.Status,
                LastErrorMessage = x.LastErrorMessage,
                WarehouseStatus = x.WarehouseStatus,
                TmsStatus = x.TmsStatus
            })
            .FirstOrDefaultAsync();
    }

    private static SubOrderDetailDto MapDetail(
        OrderSubOrder subOrder,
        bool includeLots,
        SubmitPreparingRequestState? submitPreparingRequestState = null)
    {
        var listItem = MapListItem(subOrder);
        return new SubOrderDetailDto
        {
            Id = listItem.Id,
            OrderId = listItem.OrderId,
            OrderNo = listItem.OrderNo,
            SubOrderNo = listItem.SubOrderNo,
            LocationType = listItem.LocationType,
            SourceLocation = listItem.SourceLocation,
            PickupLocation = listItem.PickupLocation,
            TransportMode = listItem.TransportMode,
            CurrentStatus = listItem.CurrentStatus,
            ProgressPercent = listItem.ProgressPercent,
            TimeToUseMinutesLeft = listItem.TimeToUseMinutesLeft,
            TimeToUseAlertLevel = listItem.TimeToUseAlertLevel,
            IsLateNow = listItem.IsLateNow,
            WasLate = listItem.WasLate,
            LateAt = listItem.LateAt,
            ConfirmAvailableAt = listItem.ConfirmAvailableAt,
            ConfirmMinutesLeft = listItem.ConfirmMinutesLeft,
            CanConfirmNow = listItem.CanConfirmNow,
            WONo = listItem.WONo,
            OrderType = OrderApi.Domain.OrderType.Normalize(subOrder.OrderType),
            Line = listItem.Line,
            Model = listItem.Model,
            DropoffStation = listItem.DropoffStation,
            DropoffStationCode = listItem.DropoffStationCode,
            IdDropoff = listItem.IdDropoff,
            Station = listItem.Station,
            TimeToUse = listItem.TimeToUse,
            CreatedByName = listItem.CreatedByName,
            CreatedAt = listItem.CreatedAt,
            ConfirmAt = listItem.ConfirmAt,
            ConfirmByName = listItem.ConfirmByName,
            PreparingAt = listItem.PreparingAt,
            PreparingByName = listItem.PreparingByName,
            ShipmentAt = listItem.ShipmentAt,
            ArriveAt = listItem.ArriveAt,
            CancelAt = listItem.CancelAt,
            CancelByName = listItem.CancelByName,
            CancelReason = listItem.CancelReason,
            CompleteAt = listItem.CompleteAt,
            RejectAt = listItem.RejectAt,
            RejectByName = listItem.RejectByName,
            RejectReason = listItem.RejectReason,
            TMSOrderNo = listItem.TMSOrderNo,
            ItemCount = listItem.ItemCount,
            QtyRequestTotal = listItem.QtyRequestTotal,
            QtyPrepareTotal = listItem.QtyPrepareTotal,
            QtyReceiveTotal = listItem.QtyReceiveTotal,
            Items = subOrder.SubItems
                .GroupBy(x => x.OrderItemId)
                .OrderBy(g => g.First().MaterialNo)
                .ThenBy(g => g.Key)
                .Select(g =>
                {
                    var first = g.First();
                    return new SubOrderItemDto
                    {
                        Id = first.Id,
                        OrderSubOrderId = first.OrderSubOrderId,
                        OrderItemId = first.OrderItemId,
                        Station = first.OrderItem?.Station ?? string.Empty,
                        MaterialNo = first.MaterialNo,
                        MaterialDes = first.MaterialDes,
                        Unit = first.Unit,
                        LoadType = GetSingleValueOrNull(g.Select(item => item.OrderItem?.LoadType)),
                        QtyRequest = g.Sum(item => item.QtyRequest),
                        QtyPrepare = g.Sum(item => item.QtyPrepare),
                        BoxQty = g.Sum(item => item.BoxQty),
                        PickupLocation = GetSingleValueOrNull(g.Select(item => item.PickupLocation)),
                        QtyReceive = GetEffectiveQtyReceive(g),
                        PrepareReason = GetSingleValueOrNull(g.Select(item => item.PrepareReason)),
                        Lots = includeLots
                            ? g.SelectMany(item => item.PrepareLots)
                                .OrderBy(lot => lot.Id)
                                .Select(lot => new SubOrderItemPrepareLotDto
                                {
                                    Id = lot.Id,
                                    OrderSubItemId = lot.OrderSubItemId,
                                    LotNo = lot.LotNo,
                                    PartNo = lot.PartNo,
                                    Qty = lot.Qty,
                                    TotalWeight = lot.TotalWeight,
                                    Location = lot.Location,
                                    PickupLocation = lot.PickupLocation,
                                    Status = lot.Status,
                                    ShipmentId = lot.ShipmentId,
                                    ShipmentAt = lot.ShipmentAt,
                                    DeliveryBy = lot.DeliveryBy,
                                    ReceivedBy = lot.ReceivedBy,
                                    ReceivedAt = lot.ReceivedAt,
                                    RejectReason = lot.RejectReason
                                })
                                .ToList()
                            : null
                    };
                })
                .ToList()
        };
    }

    private sealed class SubmitPreparingRequestState
    {
        public string Status { get; set; } = string.Empty;

        public string? LastErrorMessage { get; set; }

        public string? WarehouseStatus { get; set; }

        public string? TmsStatus { get; set; }
    }

    private static SubOrderDetailDto FilterDetailItems(SubOrderDetailDto detail, int? orderItemId)
    {
        if (!orderItemId.HasValue)
        {
            return detail;
        }

        detail.Items = detail.Items
            .Where(x => x.OrderItemId == orderItemId.Value)
            .ToList();

        detail.ItemCount = detail.Items.Count;
        detail.QtyRequestTotal = detail.Items.Sum(x => x.QtyRequest);
        detail.QtyPrepareTotal = detail.Items.Sum(x => x.QtyPrepare);
        detail.QtyReceiveTotal = detail.Items.Sum(x => x.QtyReceive);

        return detail;
    }

    private static decimal GetEffectiveQtyReceive(IEnumerable<OrderSubItem> subItems)
    {
        var lots = subItems
            .SelectMany(x => x.PrepareLots)
            .ToList();

        if (lots.Count == 0)
        {
            return subItems.Sum(x => x.QtyReceive);
        }

        return lots
            .Where(IsDeliveredLot)
            .Sum(x => x.Qty);
    }

    private static decimal GetEffectiveQtyReceiveTotal(IEnumerable<OrderSubItem> subItems)
    {
        var lots = subItems
            .SelectMany(x => x.PrepareLots)
            .ToList();

        if (lots.Count == 0)
        {
            return subItems.Sum(x => x.QtyReceive);
        }

        return lots
            .Where(IsDeliveredLot)
            .Sum(x => x.Qty);
    }

    private static bool IsDeliveredLot(OrderSubItemPrepareLot lot)
    {
        return string.IsNullOrWhiteSpace(lot.RejectReason) &&
               (string.Equals(lot.Status, PrepareLotStatus.Delivered, StringComparison.OrdinalIgnoreCase) ||
                lot.ReceivedAt.HasValue);
    }

    private static string? GetCombinedPickupLocationText(IEnumerable<string?> pickupLocations)
    {
        var distinctPickupLocations = pickupLocations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return distinctPickupLocations.Count == 0
            ? null
            : string.Join(", ", distinctPickupLocations);
    }

    private ServiceResult ApplyInitialTmsLotStatuses(
        OrderSubOrder subOrder,
        TmsDispatchSyncResponseDto tmsResponse)
    {
        var prepareLots = subOrder.SubItems
            .SelectMany(x => x.PrepareLots)
            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .ToList();

        if (prepareLots.Count == 0)
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "TMS initial lot status sync requires prepared lots.");
        }

        _logger.LogInformation(
            "Applying TMS lot statuses for SubOrderId={SubOrderId}. PreparedLots={PreparedLots}. TmsItems={TmsItems}. TmsItemIds={TmsItemIds}",
            subOrder.Id,
            string.Join(", ", prepareLots.Select(x => x.LotNo.Trim())),
            tmsResponse.Items.Count,
            string.Join(", ", tmsResponse.Items.Select(x => $"{x.ItemId}:{x.Status}")));

        if (tmsResponse.Items.Count == 0)
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "TMS response did not include item statuses for prepared lots.");
        }

        var tmsItemsByLotNo = tmsResponse.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var lot in prepareLots)
        {
            if (!tmsItemsByLotNo.TryGetValue(lot.LotNo.Trim(), out var tmsItem))
            {
                _logger.LogWarning(
                    "TMS response did not include status for prepared lot. SubOrderId={SubOrderId} LotNo={LotNo}",
                    subOrder.Id,
                    lot.LotNo.Trim());
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"TMS response did not include status for lot {lot.LotNo.Trim()}.");
            }

            var status = NormalizeTmsLotStatus(tmsItem.Status);
            if (string.IsNullOrWhiteSpace(status))
            {
                _logger.LogWarning(
                    "TMS response included unsupported lot status. SubOrderId={SubOrderId} LotNo={LotNo} TmsStatus={TmsStatus}",
                    subOrder.Id,
                    lot.LotNo.Trim(),
                    tmsItem.Status);
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"TMS response returned unsupported status '{tmsItem.Status}' for lot {lot.LotNo.Trim()}.");
            }

            lot.Status = status;
            if (!string.IsNullOrWhiteSpace(tmsItem.TripId))
            {
                lot.ShipmentId = tmsItem.TripId;
            }

            if (string.Equals(status, PrepareLotStatus.Picked, StringComparison.OrdinalIgnoreCase))
            {
                lot.ShipmentAt ??= DateTime.UtcNow;
                if (!subOrder.ShipmentAt.HasValue)
                {
                    subOrder.ShipmentAt = lot.ShipmentAt;
                }
            }
        }

        return new ServiceResult(ServiceResultType.Success);
    }

    private static string? NormalizeTmsLotStatus(string? value)
    {
        var normalized = PrepareLotStatus.Normalize(value);
        return normalized is PrepareLotStatus.Pending
            or PrepareLotStatus.Picked
            or PrepareLotStatus.Arrived
            or PrepareLotStatus.Delivered
            or PrepareLotStatus.Reject
            or PrepareLotStatus.Cancel
            or PrepareLotStatus.Failed
            ? normalized
            : null;
    }

    private static string NormalizeTransportMode(string? value)
    {
        return TransportMode.Normalize(value);
    }

    private static bool IsManualOrFleetTransportMode(string? value)
    {
        var normalized = NormalizeTransportMode(value);
        return string.Equals(normalized, TransportMode.Manual, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(normalized, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase);
    }

    private static string? GetDefaultPickupLocationForTransportMode(string? transportMode)
    {
        return NormalizeTransportMode(transportMode) switch
        {
            TransportMode.Manual => "LOC-000166",
            TransportMode.Fleet => "LOC-000167",
            _ => null
        };
    }

    private static string? ResolveSubmitPreparingPickupLocation(
        string? transportMode,
        params object?[] values)
    {
        if (string.Equals(NormalizeTransportMode(transportMode), TransportMode.Amr, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var value in values)
            {
                if (value is IEnumerable<string?> list)
                {
                    var fromList = list.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item));
                    if (!string.IsNullOrWhiteSpace(fromList))
                    {
                        return fromList!.Trim();
                    }
                }
                else if (value is string text && !string.IsNullOrWhiteSpace(text))
                {
                    return text.Trim();
                }
            }

            return null;
        }

        return GetDefaultPickupLocationForTransportMode(transportMode);
    }

    private static string? ResolvePickupLocation(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static string? ResolvePickupLocation(IEnumerable<string?> values, params string?[] fallbackValues)
    {
        var candidate = values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
        return candidate != null
            ? candidate.Trim()
            : ResolvePickupLocation(fallbackValues);
    }

    private static ServiceResult<string> ResolveSubmitPreparingTransportMode(
        string? locationType,
        SubmitSubOrderPreparingDto dto)
    {
        var normalizedLocationType = LocationTypeMapper.ToOmsLocationType(locationType);
        var requestedTransportMode = NormalizeTransportMode(dto.TransportMode);
        var hasAnyPickupLocation = HasAnyPickupLocation(dto);

        if (OrderPermissionRules.IsWipLocationType(normalizedLocationType))
        {
            if (requestedTransportMode is not ("MANUAL" or "AMR"))
            {
                return new ServiceResult<string>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "WORK_IN_PROCESS sub order TransportMode must be MANUAL or AMR.");
            }

            if (requestedTransportMode == "AMR" && !hasAnyPickupLocation)
            {
                return new ServiceResult<string>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "PickupLocation is required on the header, item, or lot when TransportMode is AMR.");
            }

            return new ServiceResult<string>(ServiceResultType.Success, requestedTransportMode);
        }

        if (!string.IsNullOrWhiteSpace(requestedTransportMode) && requestedTransportMode != "FLEET")
        {
            return new ServiceResult<string>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"{normalizedLocationType} sub order TransportMode must be FLEET.");
        }

        return new ServiceResult<string>(ServiceResultType.Success, "FLEET");
    }

    private static bool HasAnyPickupLocation(SubmitSubOrderPreparingDto dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.PickupLocation))
        {
            return true;
        }

        return dto.Items.Any(item =>
            !string.IsNullOrWhiteSpace(item.PickupLocation) ||
            item.Lots.Any(lot => !string.IsNullOrWhiteSpace(lot.PickupLocation)));
    }

    private async Task<WarehouseAssignSubmitResult> AssignWarehouseMaterialRequestAsync(
        IReadOnlyCollection<WarehouseMaterialRequestAssignCommandApiItem> commands,
        WarehouseMaterialRequestAssignOptionsApiRequest options,
        IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem> images)
    {
        var result = await _warehouseApiClient.AssignMaterialRequestAsync(
            new WarehouseMaterialRequestAssignApiRequest
            {
                Commands = commands
                    .Where(x => x.MaterialRequestId > 0)
                    .Select(command => new WarehouseMaterialRequestAssignCommandApiItem
                    {
                        MaterialRequestId = command.MaterialRequestId,
                        LinkOrderNo = string.IsNullOrWhiteSpace(command.LinkOrderNo) ? string.Empty : command.LinkOrderNo.Trim(),
                        Lots = command.Lots
                            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo) && x.Quantity > 0)
                            .GroupBy(x => x.LotNo.Trim(), StringComparer.OrdinalIgnoreCase)
                            .Select(g => new WarehouseMaterialRequestAssignLotApiItem
                            {
                                LotNo = g.Key,
                                Quantity = g.Sum(x => x.Quantity)
                            })
                            .ToList()
                    })
                    .Where(x => x.Lots.Count > 0)
                    .ToList(),
                Options = options,
            },
            images);

        return new WarehouseAssignSubmitResult(0, result);
    }

    private static WarehouseMaterialRequestAssignOptionsApiRequest BuildWarehouseAssignOptions(
        SubmitSubOrderPreparingOptionsDto? requestedOptions,
        bool isAdminUser,
        bool hasUploadedImages)
    {
        var safeOptions = requestedOptions ?? new SubmitSubOrderPreparingOptionsDto();

        return new WarehouseMaterialRequestAssignOptionsApiRequest
        {
            SkipGpsValidation = isAdminUser && safeOptions.SkipGpsValidation,
            SkipPrintedValidation = isAdminUser && safeOptions.SkipPrintedValidation,
            SkipWorkOrderValidation = isAdminUser && safeOptions.SkipWorkOrderValidation,
            SkipLocationValidation = isAdminUser && safeOptions.SkipLocationValidation,
            SkipLotDuplicateValidation = isAdminUser && safeOptions.SkipLotDuplicateValidation,
            SkipReservedLotValidation = isAdminUser && safeOptions.SkipReservedLotValidation,
            SkipManualLotValidation = isAdminUser && safeOptions.SkipManualLotValidation,
            SkipUniquenIdValidation = isAdminUser && safeOptions.SkipUniquenIdValidation,
            SkipUploadImagesValidation = isAdminUser && safeOptions.SkipUploadImagesValidation && !hasUploadedImages
        };
    }

    private static async Task<IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem>> BuildWarehouseAssignImagesAsync(
        IReadOnlyCollection<IFormFile> images)
    {
        var result = new List<WarehouseMaterialRequestAssignImageApiItem>();

        foreach (var image in images.Where(x => x != null && x.Length > 0))
        {
            await using var memoryStream = new MemoryStream();
            await image.CopyToAsync(memoryStream);

            result.Add(new WarehouseMaterialRequestAssignImageApiItem
            {
                FileName = Path.GetFileName(image.FileName),
                ContentType = string.IsNullOrWhiteSpace(image.ContentType) ? "application/octet-stream" : image.ContentType,
                Content = memoryStream.ToArray()
            });
        }

        return result;
    }

    private static async Task<List<SubmitSubOrderPreparingOutboxImagePayload>> BuildSubmitPreparingImagesAsync(
        IReadOnlyCollection<IFormFile> images)
    {
        var result = new List<SubmitSubOrderPreparingOutboxImagePayload>();

        foreach (var image in images.Where(x => x != null && x.Length > 0))
        {
            await using var memoryStream = new MemoryStream();
            await image.CopyToAsync(memoryStream);

            result.Add(new SubmitSubOrderPreparingOutboxImagePayload
            {
                FileName = Path.GetFileName(image.FileName),
                ContentType = string.IsNullOrWhiteSpace(image.ContentType) ? "application/octet-stream" : image.ContentType,
                ContentBase64 = Convert.ToBase64String(memoryStream.ToArray())
            });
        }

        return result;
    }

    private static string? GetSingleValueOrNull(IEnumerable<string?> values)
    {
        var distinctValues = values
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return distinctValues.Count == 1 ? distinctValues[0] : null;
    }

    private ServiceResult<AuthenticatedSubOrderUser> GetCurrentUserFromToken()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return new ServiceResult<AuthenticatedSubOrderUser>(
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
            return new ServiceResult<AuthenticatedSubOrderUser>(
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
            return new ServiceResult<AuthenticatedSubOrderUser>(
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

        return new ServiceResult<AuthenticatedSubOrderUser>(
            ServiceResultType.Success,
            new AuthenticatedSubOrderUser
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

    private static (DateTime? StartDateTime, DateTime? EndDateTimeExclusive) GetDateRangeUtc(DateOnly? startDate, DateOnly? endDate)
    {
        DateTime? startDateTime = startDate?.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTime? endDateTimeExclusive = endDate?.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        return (startDateTime, endDateTimeExclusive);
    }

    private static (DateTime? StartDateTimeUtc, DateTime? EndDateTimeExclusiveUtc) GetBangkokDateRangeUtc(DateOnly? startDate, DateOnly? endDate)
    {
        DateTime? startDateTime = null;
        DateTime? endDateTimeExclusive = null;

        if (startDate.HasValue)
        {
            var localStart = startDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            startDateTime = TimeZoneInfo.ConvertTimeToUtc(localStart, BangkokTimeZone);
        }

        if (endDate.HasValue)
        {
            var localEndExclusive = endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
            endDateTimeExclusive = TimeZoneInfo.ConvertTimeToUtc(localEndExclusive, BangkokTimeZone);
        }

        return (startDateTime, endDateTimeExclusive);
    }

    private static TimeZoneInfo ResolveBangkokTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
    }

    private static string NormalizeStatusSearchText(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim()
                .Replace(' ', '_')
                .Replace('-', '_')
                .ToUpperInvariant();
    }

    private sealed record SubOrderListItemAggregate(
        int SubOrderId,
        int ItemCount,
        decimal QtyRequestTotal,
        decimal QtyPrepareTotal,
        decimal QtyReceiveTotal);

    private sealed record WarehouseAssignSubmitResult(
        int MaterialRequestId,
        ServiceResult<WarehouseMaterialRequestAssignApiResponse> Result);

    private sealed class AuthenticatedSubOrderUser
    {
        public int? UserId { get; set; }

        public string AuthUserKey { get; set; } = string.Empty;

        public string UserName { get; set; } = string.Empty;
    }
}
