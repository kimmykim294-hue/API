using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Npgsql;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public partial class OrderService : IOrderService
{private async Task<CreateOrderResponseDto?> GetCreateOrderResponseByOrderIdAsync(int orderId)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.SubItems)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
                    .ThenInclude(i => i.PrepareLots)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (order == null)
        {
            return null;
        }

        return BuildCreateOrderResponse(
            order,
            order.OrderItems,
            operationMessage: null);
    }

    public async Task<CreateOrderDraftResponseDto?> GetCreateOrderDraftAsync(int id)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.OrderItems)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return null;
        }

        if (!await CanViewOrderAsync(order))
        {
            return null;
        }

        var draftItems = BuildCreateOrderDraftItems(order);
        return new CreateOrderDraftResponseDto
        {
            SourceOrderId = order.Id,
            SourceOrderNo = order.OrderNo,
            Draft = new CreateOrderDto
            {
                WoNo = order.WONo,
                Model = order.Model,
                OrderType = OrderType.Normalize(order.OrderType),
                Line = order.Line,
                IdDropoffStation = order.IdDropoffStation ?? 0,
                DropoffStation = order.DropoffStation,
                DropoffStationCode = order.DropoffStationCode,
                Station = order.Station,
                TimeToUse = order.TimeToUse,
                Items = draftItems
            }
        };
    }

    private static List<OrderSubOrderResponseDto> MapSubOrders(IEnumerable<OrderSubOrder> subOrders, DateTime? fallbackTimeToUse)
    {
        return subOrders
            .GroupBy(x => x.Id > 0 ? x.Id.ToString() : x.SubOrderNo, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .OrderBy(x => x.SubOrderNo, StringComparer.OrdinalIgnoreCase)
            .Select(x =>
            {
                var timeToUse = x.TimeToUse ?? fallbackTimeToUse;
                var timingState = OrderTimingCalculator.CalculateOrderTimingState(
                    timeToUse,
                    x.CurrentStatus,
                    x.CompleteAt);

                return new OrderSubOrderResponseDto
                {
                    Id = x.Id,
                    OrderId = x.OrderId,
                    SubOrderNo = x.SubOrderNo,
                    DropoffStation = x.Order?.DropoffStation ?? string.Empty,
                    DropoffStationCode = x.Order?.DropoffStationCode ?? string.Empty,
                    LocationType = x.LocationType,
                    SourceLocation = x.SourceLocation,
                    PickupLocation = GetCombinedPickupLocationTextFromSubItems(x.SubItems.Select(item => item.PickupLocation)),
                    TransportMode = x.TransportMode,
                    CurrentStatus = x.CurrentStatus,
                    ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateSubOrderProgress(x.CurrentStatus),
                    TimeToUse = timeToUse,
                    TimeToUseMinutesLeft = timingState.TimeToUseMinutesLeft,
                    TimeToUseAlertLevel = timingState.TimeToUseAlertLevel,
                    IsLateNow = timingState.IsLateNow,
                    WasLate = timingState.WasLate,
                    LateAt = timingState.LateAt,
                    ConfirmAvailableAt = timingState.ConfirmAvailableAt,
                    ConfirmMinutesLeft = timingState.ConfirmMinutesLeft,
                    CanConfirmNow = timingState.CanConfirmNow,
                    ConfirmAt = x.ConfirmAt ?? x.PreparingAt,
                    ConfirmByName = string.IsNullOrWhiteSpace(x.ConfirmByName) ? (string.IsNullOrWhiteSpace(x.PreparingByName) ? null : x.PreparingByName) : x.ConfirmByName,
                    PreparingAt = x.PreparingAt,
                    PreparingByName = string.IsNullOrWhiteSpace(x.PreparingByName) ? null : x.PreparingByName,
                    ShipmentAt = x.ShipmentAt,
                    CancelAt = x.CancelAt,
                    CancelByName = string.IsNullOrWhiteSpace(x.CancelByName) ? null : x.CancelByName,
                    CancelReason = string.IsNullOrWhiteSpace(x.CancelReason) ? null : x.CancelReason,
                    CompleteAt = x.CompleteAt,
                    RejectAt = x.RejectAt,
                    RejectByName = string.IsNullOrWhiteSpace(x.RejectByName) ? null : x.RejectByName,
                    RejectReason = string.IsNullOrWhiteSpace(x.RejectReason) ? null : x.RejectReason,
                    TMSOrderNo = x.TmsOrderNo,
                    WarehouseAssignedAt = x.WarehouseAssignedAt,
                    TmsDispatchLastError = string.IsNullOrWhiteSpace(x.TmsDispatchLastError) ? null : x.TmsDispatchLastError,
                    CreatedAt = x.CreatedAt,
                    SubItems = x.SubItems
                        .OrderBy(item => item.MaterialNo, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(item => item.LotNo, StringComparer.OrdinalIgnoreCase)
                        .Select(item => new OrderSubItemResponseDto
                        {
                            Id = item.Id,
                            OrderSubOrderId = item.OrderSubOrderId,
                            OrderItemId = item.OrderItemId,
                            MaterialNo = item.MaterialNo,
                            MaterialDes = item.MaterialDes,
                            Unit = item.Unit,
                            LotNo = item.LotNo,
                            SourceLocation = item.SourceLocation,
                            PickupLocation = item.PickupLocation,
                            QtyRequest = item.QtyRequest,
                            QtyPrepare = item.QtyPrepare,
                            BoxQty = item.BoxQty,
                            QtyReceive = item.QtyReceive,
                            PrepareReason = string.IsNullOrWhiteSpace(item.PrepareReason) ? null : item.PrepareReason
                        })
                        .ToList()
                };
            })
            .ToList();
    }

    private static List<CreateOrderItemDto> BuildCreateOrderDraftItems(Order order)
    {
        var allocationsByOrderItemId = order.SubOrders
            .SelectMany(subOrder => subOrder.SubItems.Select(subItem => new
            {
                subItem.OrderItemId,
                subOrder.LocationType,
                subItem.QtyRequest
            }))
            .GroupBy(x => x.OrderItemId)
            .ToDictionary(
                g => g.Key,
                g => g.GroupBy(x => NormalizeSubOrderLocationType(x.LocationType), StringComparer.OrdinalIgnoreCase)
                    .Select(locationGroup => new CreateOrderItemAllocationDto
                    {
                        LocationType = locationGroup.Key,
                        QtyRequest = locationGroup.Sum(x => x.QtyRequest)
                    })
                    .OrderBy(x => x.LocationType, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        return order.OrderItems
            .OrderBy(x => x.MaterialNo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Id)
            .Select(item =>
            {
                allocationsByOrderItemId.TryGetValue(item.Id, out var allocations);
                allocations ??= [];

                if (allocations.Count == 0)
                {
                    allocations =
                    [
                        new CreateOrderItemAllocationDto
                        {
                            LocationType = NormalizeSubOrderLocationType(item.LocationType),
                            QtyRequest = item.QtyRequest
                        }
                    ];
                }

                return new CreateOrderItemDto
                {
                    MaterialNo = item.MaterialNo,
                    MaterialDes = item.MaterialDes,
                    Unit = item.Unit,
                    QtyRequest = item.QtyRequest,
                    IdDropoffStation = item.IdDropoffStation,
                    DropoffStation = item.DropoffStation,
                    DropoffStationCode = item.DropoffStationCode,
                    Station = item.Station,
                    LoadType = item.LoadType,
                    Allocations = allocations
                };
            })
            .ToList();
    }

    private async Task CreateOrderSubOrdersAsync(
        Order order,
        IReadOnlyCollection<OrderCreationPlanItem> plannedItems)
    {
        if (plannedItems.Count == 0)
        {
            return;
        }

        var allocations = new List<OrderSubItemAllocation>();
        foreach (var plannedItem in plannedItems)
        {
            if (plannedItem.OrderItem == null)
            {
                continue;
            }

            allocations.AddRange(BuildOrderSubItemAllocations(plannedItem.OrderItem, plannedItem.RequestedRows));
        }

        if (allocations.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        foreach (var group in allocations
                     .GroupBy(x => x.LocationType, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
        {
            var locationType = NormalizeSubOrderLocationType(group.Key);
            var subOrder = new OrderSubOrder
            {
                OrderId = order.Id,
                SubOrderNo = BuildSubOrderNo(order.OrderNo, locationType),
                LocationType = locationType,
                OrderType = OrderType.Normalize(order.OrderType),
                SourceLocation = BuildSourceLocationSummary([]),
                CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED),
                TimeToUse = order.TimeToUse,
                LastActivityAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var allocation in group)
            {
                subOrder.SubItems.Add(new OrderSubItem
                {
                    OrderItemId = allocation.OrderItemId,
                    MaterialNo = allocation.MaterialNo,
                    MaterialDes = allocation.MaterialDes,
                    Unit = allocation.Unit,
                    LotNo = null,
                    SourceLocation = null,
                    PickupLocation = null,
                    QtyRequest = allocation.Qty,
                    QtyPrepare = 0,
                    BoxQty = 0,
                    QtyReceive = 0,
                    PrepareReason = string.Empty,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }

            _context.OrderSubOrders.Add(subOrder);
        }

        await _context.SaveChangesAsync();
    }

    private async Task<string?> ValidateOrderCreateStockAvailabilityAsync(
        IReadOnlyCollection<RequestedOrderStockRow> requestedRows,
        string workOrderNo)
    {
        if (requestedRows.Count == 0)
        {
            return "At least one item is required.";
        }

        var stockRows = await TryGetOrderSubStockRowsAsync(requestedRows, workOrderNo);
        var availableQtyByPartAndLocationType = stockRows
            .ToDictionary(
                x => BuildPartLocationTypeKey(x.PartNo, x.LocationType),
                x => x.AvailableQty,
                StringComparer.OrdinalIgnoreCase);

        foreach (var requestedRow in requestedRows)
        {
            var key = BuildPartLocationTypeKey(requestedRow.PartNo, requestedRow.LocationType);
            var availableQty = availableQtyByPartAndLocationType.GetValueOrDefault(key);

            if (availableQty < requestedRow.QtyRequest)
            {
                return $"Material {requestedRow.PartNo} in location type '{requestedRow.LocationType}' has insufficient available quantity. Requested {requestedRow.QtyRequest}, available {availableQty}.";
            }
        }

        return null;
    }

    private async Task<List<OrderSubStockRow>> TryGetOrderSubStockRowsAsync(
        IReadOnlyCollection<RequestedOrderStockRow> requestedStockRows,
        string workOrderNo)
    {
        var requestedRows = requestedStockRows
            .GroupBy(
                x => BuildPartLocationTypeKey(x.PartNo, x.LocationType),
                StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var first = g.First();
                return new
                {
                    PartNo = first.PartNo.Trim(),
                    LocationType = NormalizeSubOrderLocationType(first.LocationType),
                    QtyRequest = g.Sum(x => x.QtyRequest)
                };
            })
            .ToList();

        if (requestedRows.Count == 0)
        {
            return new List<OrderSubStockRow>();
        }

        var resolvedRows = new List<OrderSubStockRow>();

        foreach (var requestedRow in requestedRows)
        {
            try
            {
                var result = await _warehouseApiClient.SearchInventoryLotsAsync(
                    new WarehouseInventoryLotsApiRequest
                    {
                        PartNo = requestedRow.PartNo,
                        WorkOrder = workOrderNo,
                        LocationType = ToWarehouseLocationTypeQueryValue(requestedRow.LocationType),
                        AvailableOnly = true
                    });

                if (!result.IsSuccess || result.Data == null)
                {
                    _logger.LogWarning(
                        "Cannot resolve order sub allocation from Warehouse API for order WO {WorkOrderNo}, part {PartNo} and location type {LocationType}: {ErrorMessage}",
                        workOrderNo,
                        requestedRow.PartNo,
                        requestedRow.LocationType,
                        result.ErrorMessage);
                    continue;
                }

                var availableQty = Math.Max(0, result.Data.TotalAvailable);
                resolvedRows.Add(new OrderSubStockRow(
                    requestedRow.PartNo,
                    lotNo: null,
                    sourceLocation: null,
                    requestedRow.LocationType,
                    availableQty));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    ex,
                    "Cannot resolve order sub allocation from Warehouse API for order WO {WorkOrderNo}, part {PartNo} and location type {LocationType}.",
                    workOrderNo,
                    requestedRow.PartNo,
                    requestedRow.LocationType);
            }
        }

        return resolvedRows
            .Where(x => x.AvailableQty > 0)
            .ToList();
    }

    private async Task<CreateOrderIdempotencyStartResult> TryStartCreateOrderIdempotencyAsync(
        string requesterKey,
        string idempotencyKey,
        string requestHash)
    {
        var idempotency = new OrderCreateIdempotency
        {
            RequesterKey = requesterKey,
            IdempotencyKey = idempotencyKey,
            RequestHash = requestHash,
            Status = OrderCreateIdempotencyInProgress,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.OrderCreateIdempotencies.Add(idempotency);

        try
        {
            await _context.SaveChangesAsync();
            return new CreateOrderIdempotencyStartResult(idempotency, null);
        }
        catch (DbUpdateException ex) when (IsOrderCreateIdempotencyUniqueViolation(ex))
        {
            _context.Entry(idempotency).State = EntityState.Detached;
        }

        var existing = await _context.OrderCreateIdempotencies
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.RequesterKey == requesterKey && x.IdempotencyKey == idempotencyKey);

        if (existing == null)
        {
            return new CreateOrderIdempotencyStartResult(
                null,
                new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "Cannot process idempotent create order request right now. Please try again."));
        }

        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return new CreateOrderIdempotencyStartResult(
                null,
                new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "Idempotency-Key เดิมถูกใช้กับข้อมูลคนละชุด กรุณาใช้ key ใหม่."));
        }

        if (string.Equals(existing.Status, OrderCreateIdempotencyCompleted, StringComparison.OrdinalIgnoreCase) &&
            existing.OrderId.HasValue)
        {
            var existingResponse = await GetCreateOrderResponseByOrderIdAsync(existing.OrderId.Value);
            if (existingResponse != null)
            {
                return new CreateOrderIdempotencyStartResult(
                    null,
                    new ServiceResult<CreateOrderResponseDto>(ServiceResultType.Success, existingResponse));
            }
        }

        if (string.Equals(existing.Status, OrderCreateIdempotencyInProgress, StringComparison.OrdinalIgnoreCase))
        {
            return new CreateOrderIdempotencyStartResult(
                null,
                new ServiceResult<CreateOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "คำขอสร้างออเดอร์ชุดเดิมกำลังประมวลผลอยู่ กรุณารอสักครู่แล้วลองใหม่ด้วย key เดิม."));
        }

        return new CreateOrderIdempotencyStartResult(
            null,
            new ServiceResult<CreateOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: existing.ErrorMessage ?? "คำขอเดิมไม่สำเร็จ กรุณาใช้ Idempotency-Key ใหม่เพื่อเริ่มคำขอใหม่."));
    }

    private async Task MarkCreateOrderIdempotencyFailedAsync(OrderCreateIdempotency? idempotency, string? errorMessage)
    {
        if (idempotency == null)
        {
            return;
        }

        idempotency.Status = OrderCreateIdempotencyFailed;
        idempotency.ErrorMessage = errorMessage;
        idempotency.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
    }

    private async Task<OrderCreateIdempotency?> TryResumeStaleCreateOrderIdempotencyAsync(
        string requesterKey,
        string idempotencyKey,
        string requestHash)
    {
        var idempotency = await _context.OrderCreateIdempotencies
            .FirstOrDefaultAsync(x => x.RequesterKey == requesterKey && x.IdempotencyKey == idempotencyKey);

        if (idempotency == null)
        {
            return null;
        }

        if (!string.Equals(idempotency.RequestHash, requestHash, StringComparison.Ordinal))
        {
            return null;
        }

        if (!string.Equals(idempotency.Status, OrderCreateIdempotencyInProgress, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (idempotency.UpdatedAt > DateTime.UtcNow.AddMinutes(-OrderCreateIdempotencyStaleMinutes))
        {
            return null;
        }

        idempotency.Status = OrderCreateIdempotencyInProgress;
        idempotency.ErrorMessage = null;
        idempotency.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return idempotency;
    }

    private sealed record WarehouseMaterialRequestRetryOutcome(
        bool Success,
        WarehouseMaterialRequestsApiResponse? Response,
        int AttemptCount,
        string? ErrorMessage);

    private async Task<WarehouseMaterialRequestRetryOutcome> CreateMaterialRequestWithClientRetryAsync(
        WarehouseMaterialRequestsApiRequest requestBody,
        int expectedRequestCount,
        IReadOnlyList<decimal> expectedRequestQtys)
    {
        var cancellationToken = _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;
        cancellationToken.ThrowIfCancellationRequested();

        var result = await _warehouseApiClient.CreateMaterialRequestAsync(requestBody, cancellationToken);
        if (!result.IsSuccess || result.Data == null)
        {
            var error = result.ErrorMessage ?? "Cannot create material request in Warehouse API.";
            _logger.LogWarning("Warehouse material request failed after client retry policy: {Error}", error);
            return new WarehouseMaterialRequestRetryOutcome(false, null, 1, error);
        }

        var materialRequestRows = result.Data.Requests ?? [];
        if (materialRequestRows.Count != expectedRequestCount)
        {
            var error = "Warehouse API returned an unexpected material request count.";
            _logger.LogWarning(
                "Warehouse material request returned unexpected count {ActualCount}, expected {ExpectedCount}.",
                materialRequestRows.Count,
                expectedRequestCount);
            return new WarehouseMaterialRequestRetryOutcome(false, null, 1, error);
        }

        var responseQtys = materialRequestRows.Select(x => x.RequestQty).ToList();
        for (var index = 0; index < expectedRequestQtys.Count; index++)
        {
            if (index >= responseQtys.Count || responseQtys[index] != expectedRequestQtys[index])
            {
                var error = "Warehouse API returned material requests in an unexpected order.";
                _logger.LogWarning("Warehouse material request returned unexpected item order or quantities.");
                return new WarehouseMaterialRequestRetryOutcome(false, null, 1, error);
            }
        }

        return new WarehouseMaterialRequestRetryOutcome(true, result.Data, 1, null);
    }

    private static bool IsWarehouseMaterialRequestSynced(Order order)
    {
        return string.Equals(
                order.WarehouseMaterialRequestSyncStatus,
                WarehouseMaterialRequestSyncSucceeded,
                StringComparison.OrdinalIgnoreCase)
            && order.OrderItems.Count > 0
            && order.OrderItems.All(item => item.MaterialRequestId.HasValue);
    }

    private static bool IsWarehouseMaterialRequestRetryable(Order order, DateTime now)
    {
        if (string.Equals(
                order.WarehouseMaterialRequestSyncStatus,
                WarehouseMaterialRequestSyncFailed,
                StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (!string.Equals(order.WarehouseMaterialRequestSyncStatus, WarehouseMaterialRequestSyncPending, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(order.WarehouseMaterialRequestSyncStatus, WarehouseMaterialRequestSyncProcessing, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var staleAt = now.AddMinutes(-OrderCreateIdempotencyStaleMinutes);
        var lastWorkAt = order.WarehouseMaterialRequestSyncLastAttemptAt ?? order.CreatedAt;
        return lastWorkAt <= staleAt;
    }

    private async Task AcquireCreateOrderBusinessLockAsync(
        CreateOrderDto dto,
        string orderType,
        string station)
    {
        var fingerprint = string.Join("|",
            dto.WoNo.Trim(),
            dto.Model.Trim(),
            orderType,
            dto.Line.Trim(),
            BuildDropoffStationSummary(dto),
            station,
            string.Join(",",
                dto.Items
                    .Select(x => $"{x.MaterialNo.Trim().ToUpperInvariant()}#{x.MaterialDes.Trim().ToUpperInvariant()}#{x.Unit.Trim().ToUpperInvariant()}")
                    .Distinct()
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)));
        var lockKey = ComputeStableLockKey(fingerprint);

        await _context.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock({lockKey})");
    }

    private async Task<string> GetNextOrderNoAsync()
    {
        var sequenceValue = await _context.Database
            .SqlQueryRaw<long>($"SELECT nextval('\"{OrderNoSequenceName}\"') AS \"Value\"")
            .SingleAsync();

        return $"OD-{sequenceValue:D4}";
    }

    private string? GetCreateOrderIdempotencyKey()
    {
        var rawValue = _httpContextAccessor.HttpContext?.Request.Headers[CreateOrderIdempotencyHeaderName].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        var trimmed = rawValue.Trim();
        return trimmed.Length > 200 ? trimmed[..200] : trimmed;
    }

    private static string GetRequesterKey(AuthenticatedOrderUser user)
    {
        return !string.IsNullOrWhiteSpace(user.AuthUserKey)
            ? $"auth-user:{user.AuthUserKey.Trim().ToUpperInvariant()}"
            : user.UserId.HasValue
            ? $"user:{user.UserId.Value}"
            : $"user-name:{user.UserName.Trim().ToUpperInvariant()}";
    }

    private async Task<IQueryable<Order>> ApplyOrderScopeAsync(IQueryable<Order> query)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync())
        {
            return query;
        }

        if (await _accessPolicyService.CanViewAllOrdersAsync())
        {
            return query;
        }

        if (await _accessPolicyService.ShouldRestrictOrdersToCreatedByCurrentUserAsync())
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            var profile = await GetCurrentUserProfileAsync();
            if (OrderPermissionRules.IsWipSupervisor(profile))
            {
                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    o.SubOrders.Any(s =>
                        s.LocationType.ToUpper() == "WIP" ||
                        s.LocationType.ToUpper() == "WORK_IN_PROCESS"));
            }

            if (OrderPermissionRules.IsWipOperator(profile))
            {
                var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                if (wipOperatorDropoffStations.Count == 0)
                {
                    return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
                }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    (o.SubOrders.Any(s =>
                         s.LocationType.ToUpper() == "WIP" ||
                         s.LocationType.ToUpper() == "WORK_IN_PROCESS") &&
                     (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                      wipOperatorDropoffStations.Contains(
                          o.DropoffStation.Replace("LINE-", string.Empty)
                              .Replace("LINE_", string.Empty)
                              .Replace("LINE ", string.Empty)))));
            }

            if (OrderPermissionRules.IsProductionSupervisor(profile))
            {
                var productionSupervisorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                if (productionSupervisorDropoffStations.Count == 0)
                {
                    return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
                }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    productionSupervisorDropoffStations.Contains(o.DropoffStation) ||
                    productionSupervisorDropoffStations.Contains(
                        o.DropoffStation.Replace("LINE-", string.Empty)
                            .Replace("LINE_", string.Empty)
                            .Replace("LINE ", string.Empty)));
            }

            return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
        }

        var currentProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            return query.Where(o =>
                o.CreatedByAuthUserKey == authUserKey ||
                o.SubOrders.Any(s =>
                    s.LocationType.ToUpper() == "WIP" ||
                    s.LocationType.ToUpper() == "WORK_IN_PROCESS"));
        }

        if (OrderPermissionRules.IsWipOperator(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (wipOperatorDropoffStations.Count == 0)
            {
                return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
            }

            return query.Where(o =>
                o.CreatedByAuthUserKey == authUserKey ||
                (o.SubOrders.Any(s =>
                     s.LocationType.ToUpper() == "WIP" ||
                     s.LocationType.ToUpper() == "WORK_IN_PROCESS") &&
                 (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                  wipOperatorDropoffStations.Contains(
                      o.DropoffStation.Replace("LINE-", string.Empty)
                          .Replace("LINE_", string.Empty)
                          .Replace("LINE ", string.Empty)))));
        }

        var departmentWideProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(departmentWideProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var departmentName = AccessRoles.GetDepartmentName(departmentWideProfile);

            if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "WAREHOUSE"));
            }

            if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "BUSRUN"));
            }

            if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "SMT"));
            }

            if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "PTM"));
            }
        }

        if (!await _accessPolicyService.CanViewOrdersByResponsibleLinesAsync())
        {
            return query.Where(_ => false);
        }

        var accessibleDropoffStations = (await _accessPolicyService.GetAccessibleDropoffStationsAsync()).ToArray();
        if (accessibleDropoffStations.Length == 0)
        {
            return query.Where(_ => false);
        }

        var normalizedAccessibleDropoffStations = accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return query.Where(o =>
            normalizedAccessibleDropoffStations.Contains(o.DropoffStation) ||
            normalizedAccessibleDropoffStations.Contains(
                o.DropoffStation.Replace("LINE-", string.Empty)
                    .Replace("LINE_", string.Empty)
                    .Replace("LINE ", string.Empty)));
    }

    private async Task<IQueryable<Order>> ApplyOrderLineScopeAsync(IQueryable<Order> query)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync())
        {
            return query;
        }

        var profile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    _context.OrderSubOrders.Any(s =>
                        s.OrderId == o.Id &&
                        (s.LocationType.ToUpper() == "WIP" ||
                         s.LocationType.ToUpper() == "WORK_IN_PROCESS")));
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (wipOperatorDropoffStations.Count == 0)
            {
                return string.IsNullOrWhiteSpace(authUserKey)
                    ? query.Where(_ => false)
                    : query.Where(o => o.CreatedByAuthUserKey == authUserKey);
            }

            return query.Where(o =>
                (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                (o.SubOrders.Any(s =>
                     s.LocationType.ToUpper() == "WIP" ||
                     s.LocationType.ToUpper() == "WORK_IN_PROCESS") &&
                 (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                  wipOperatorDropoffStations.Contains(
                      o.DropoffStation.Replace("LINE-", string.Empty)
                          .Replace("LINE_", string.Empty)
                          .Replace("LINE ", string.Empty)))));
        }

        var departmentWideProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(departmentWideProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var departmentName = AccessRoles.GetDepartmentName(departmentWideProfile);

            if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "WAREHOUSE"));
            }

            if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "BUSRUN"));
            }

            if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "SMT"));
            }

            if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    o.SubOrders.Any(s => s.LocationType.ToUpper() == "PTM"));
            }
        }

        var accessibleDropoffStations = (await _accessPolicyService.GetAccessibleDropoffStationsAsync()).ToArray();
        if (accessibleDropoffStations.Length == 0)
        {
            return query.Where(_ => false);
        }

        var normalizedAccessibleDropoffStations = accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return query.Where(o =>
            normalizedAccessibleDropoffStations.Contains(o.DropoffStation) ||
            normalizedAccessibleDropoffStations.Contains(
                o.DropoffStation.Replace("LINE-", string.Empty)
                    .Replace("LINE_", string.Empty)
                    .Replace("LINE ", string.Empty)));
    }

    private async Task<bool> CanViewOrderAsync(Order order)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync())
        {
            return true;
        }

        if (await _accessPolicyService.CanViewAllOrdersAsync())
        {
            return true;
        }

        if (await _accessPolicyService.ShouldRestrictOrdersToCreatedByCurrentUserAsync())
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return false;
            }

            if (string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var profile = await GetCurrentUserProfileAsync();
            if (OrderPermissionRules.IsWipSupervisor(profile))
            {
                return order.SubOrders.Any(subOrder =>
                    OrderPermissionRules.IsWipLocationType(subOrder.LocationType));
            }

            if (OrderPermissionRules.IsWipOperator(profile))
            {
                var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                return (order.SubOrders.Any(subOrder => OrderPermissionRules.IsWipLocationType(subOrder.LocationType)) &&
                        (wipOperatorDropoffStations.Contains(order.DropoffStation) ||
                         wipOperatorDropoffStations.Contains(
                             order.DropoffStation.Replace("LINE-", string.Empty)
                                 .Replace("LINE_", string.Empty)
                                 .Replace("LINE ", string.Empty))));
            }

            if (OrderPermissionRules.IsProductionSupervisor(profile))
            {
                var productionSupervisorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                return productionSupervisorDropoffStations.Contains(order.DropoffStation) ||
                       productionSupervisorDropoffStations.Contains(
                           order.DropoffStation.Replace("LINE-", string.Empty)
                               .Replace("LINE_", string.Empty)
                               .Replace("LINE ", string.Empty));
            }

            return false;
        }

        var currentProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (!string.IsNullOrWhiteSpace(authUserKey) &&
                string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return order.SubOrders.Any(subOrder =>
                OrderPermissionRules.IsWipLocationType(subOrder.LocationType));
        }

        if (OrderPermissionRules.IsWipOperator(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (!string.IsNullOrWhiteSpace(authUserKey) &&
                string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            return order.SubOrders.Any(subOrder => OrderPermissionRules.IsWipLocationType(subOrder.LocationType)) &&
                   (wipOperatorDropoffStations.Contains(order.DropoffStation) ||
                    wipOperatorDropoffStations.Contains(
                        order.DropoffStation.Replace("LINE-", string.Empty)
                            .Replace("LINE_", string.Empty)
                            .Replace("LINE ", string.Empty)));
        }

        var departmentWideProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(departmentWideProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (!string.IsNullOrWhiteSpace(authUserKey) &&
                string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return DepartmentWideOrderMatches(order, departmentWideProfile);
        }

        if (!await _accessPolicyService.CanViewOrdersByResponsibleLinesAsync())
        {
            return false;
        }

        return await _accessPolicyService.CanViewOrderAsync(order.DropoffStation);
    }

    private async Task<IQueryable<OrderSummarySnapshot>> ApplyOrderSummaryScopeAsync(IQueryable<OrderSummarySnapshot> query)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync())
        {
            return query;
        }

        if (await _accessPolicyService.CanViewAllOrdersAsync())
        {
            return query;
        }

        if (await _accessPolicyService.ShouldRestrictOrdersToCreatedByCurrentUserAsync())
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            var profile = await GetCurrentUserProfileAsync();
            if (OrderPermissionRules.IsWipSupervisor(profile))
            {
                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    _context.OrderSubOrders.Any(s =>
                        s.OrderId == o.OrderId &&
                        (s.LocationType.ToUpper() == "WIP" ||
                         s.LocationType.ToUpper() == "WORK_IN_PROCESS")));
            }

            if (OrderPermissionRules.IsWipOperator(profile))
            {
                var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                if (wipOperatorDropoffStations.Count == 0)
                {
                    return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
                }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    ((_context.OrderSubOrders.Any(s =>
                          s.OrderId == o.OrderId &&
                          (s.LocationType.ToUpper() == "WIP" ||
                           s.LocationType.ToUpper() == "WORK_IN_PROCESS"))) &&
                     (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                      wipOperatorDropoffStations.Contains(
                          o.DropoffStation.Replace("LINE-", string.Empty)
                              .Replace("LINE_", string.Empty)
                              .Replace("LINE ", string.Empty)))));
            }

            if (OrderPermissionRules.IsProductionSupervisor(profile))
            {
                var productionSupervisorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
                if (productionSupervisorDropoffStations.Count == 0)
                {
                    return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
                }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    productionSupervisorDropoffStations.Contains(o.DropoffStation) ||
                    productionSupervisorDropoffStations.Contains(
                        o.DropoffStation.Replace("LINE-", string.Empty)
                            .Replace("LINE_", string.Empty)
                            .Replace("LINE ", string.Empty)));
            }

            return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
        }

        var currentProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            return query.Where(o =>
                o.CreatedByAuthUserKey == authUserKey ||
                _context.OrderSubOrders.Any(s =>
                    s.OrderId == o.OrderId &&
                    (s.LocationType.ToUpper() == "WIP" ||
                     s.LocationType.ToUpper() == "WORK_IN_PROCESS")));
        }

        if (OrderPermissionRules.IsWipOperator(currentProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            if (string.IsNullOrWhiteSpace(authUserKey))
            {
                return query.Where(_ => false);
            }

            var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (wipOperatorDropoffStations.Count == 0)
            {
                return query.Where(o => o.CreatedByAuthUserKey == authUserKey);
            }

                return query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    ((_context.OrderSubOrders.Any(s =>
                          s.OrderId == o.OrderId &&
                          (s.LocationType.ToUpper() == "WIP" ||
                           s.LocationType.ToUpper() == "WORK_IN_PROCESS"))) &&
                     (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                  wipOperatorDropoffStations.Contains(
                      o.DropoffStation.Replace("LINE-", string.Empty)
                          .Replace("LINE_", string.Empty)
                          .Replace("LINE ", string.Empty)))));
        }

        var departmentWideProfile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(departmentWideProfile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var departmentName = AccessRoles.GetDepartmentName(departmentWideProfile);

            if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%WAREHOUSE%"));
            }

            if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%BUSRUN%"));
            }

            if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%SMT%"));
            }

            if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%PTM%"));
            }
        }

        if (!await _accessPolicyService.CanViewOrdersByResponsibleLinesAsync())
        {
            return query.Where(_ => false);
        }

        var accessibleDropoffStations = (await _accessPolicyService.GetAccessibleDropoffStationsAsync()).ToArray();
        if (accessibleDropoffStations.Length == 0)
        {
            return query.Where(_ => false);
        }

        var normalizedAccessibleDropoffStations = accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return query.Where(o =>
            normalizedAccessibleDropoffStations.Contains(o.DropoffStation) ||
            normalizedAccessibleDropoffStations.Contains(
                o.DropoffStation.Replace("LINE-", string.Empty)
                    .Replace("LINE_", string.Empty)
                    .Replace("LINE ", string.Empty)));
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

    private async Task<HashSet<string>> GetNormalizedAccessibleDropoffStationsAsync()
    {
        var accessibleDropoffStations = await _accessPolicyService.GetAccessibleDropoffStationsAsync();
        return accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.Ordinal);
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
            .ToHashSet(StringComparer.Ordinal);
    }

    private static bool DepartmentWideOrderMatches(Order order, AppUser? profile)
    {
        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return false;
        }

        var locationTypeAliases = OrderPermissionRules.GetDepartmentWideLocationTypeAliases(departmentName);
        if (locationTypeAliases.Count == 0)
        {
            return false;
        }

        var searchText = order.SearchSnapshot?.SearchText ??
                         order.SummarySnapshot?.SearchText ??
                         string.Empty;

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            return locationTypeAliases.Any(alias =>
                searchText.Contains(alias, StringComparison.OrdinalIgnoreCase));
        }

        return order.SubOrders.Any(subOrder =>
            locationTypeAliases.Contains(NormalizeLocationTypeKey(subOrder.LocationType)));
    }

    private static bool DepartmentWideOrderSummaryMatches(OrderSummarySnapshot snapshot, AppUser? profile)
    {
        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return false;
        }

        var locationTypeAliases = OrderPermissionRules.GetDepartmentWideLocationTypeAliases(departmentName);
        if (locationTypeAliases.Count == 0)
        {
            return false;
        }

        return locationTypeAliases.Any(alias =>
            EF.Functions.ILike(snapshot.SearchText, $"%{alias}%"));
    }

    private async Task<IQueryable<OrderSummarySnapshot>> ApplyOrderSummaryLineScopeAsync(IQueryable<OrderSummarySnapshot> query)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync())
        {
            return query;
        }

        var profile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            return string.IsNullOrWhiteSpace(authUserKey)
                ? query.Where(_ => false)
                : query.Where(o =>
                    o.CreatedByAuthUserKey == authUserKey ||
                    _context.OrderSubOrders.Any(s =>
                        s.OrderId == o.OrderId &&
                        (s.LocationType.ToUpper() == "WIP" ||
                         s.LocationType.ToUpper() == "WORK_IN_PROCESS")));
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var wipOperatorDropoffStations = await GetNormalizedAccessibleDropoffStationsAsync();
            if (wipOperatorDropoffStations.Count == 0)
            {
                return string.IsNullOrWhiteSpace(authUserKey)
                    ? query.Where(_ => false)
                    : query.Where(o => o.CreatedByAuthUserKey == authUserKey);
            }

            return query.Where(o =>
                (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                ((_context.OrderSubOrders.Any(s =>
                      s.OrderId == o.OrderId &&
                      (s.LocationType.ToUpper() == "WIP" ||
                       s.LocationType.ToUpper() == "WORK_IN_PROCESS"))) &&
                 (wipOperatorDropoffStations.Contains(o.DropoffStation) ||
                  wipOperatorDropoffStations.Contains(
                      o.DropoffStation.Replace("LINE-", string.Empty)
                          .Replace("LINE_", string.Empty)
                          .Replace("LINE ", string.Empty)))));
        }

        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(profile))
        {
            var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
            var departmentName = AccessRoles.GetDepartmentName(profile);

            if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%WAREHOUSE%"));
            }

            if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%BUSRUN%"));
            }

            if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%SMT%"));
            }

            if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
            {
                return query.Where(o =>
                    (!string.IsNullOrWhiteSpace(authUserKey) && o.CreatedByAuthUserKey == authUserKey) ||
                    EF.Functions.ILike(o.SearchText, "%PTM%"));
            }
        }

        var accessibleDropoffStations = (await _accessPolicyService.GetAccessibleDropoffStationsAsync()).ToArray();
        if (accessibleDropoffStations.Length == 0)
        {
            return query.Where(_ => false);
        }

        var normalizedAccessibleDropoffStations = accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return query.Where(o => normalizedAccessibleDropoffStations.Contains(o.DropoffStation));
    }

    private static string ComputeCreateOrderRequestHash(CreateOrderDto dto)
    {
        var orderType = ResolveOrderType(dto.OrderType);
        var station = ResolveOrderStation(dto);
        var normalizedPayload = new
        {
            WoNo = dto.WoNo.Trim(),
            Model = dto.Model.Trim(),
            OrderType = orderType,
            Line = dto.Line.Trim(),
            dto.IdDropoffStation,
            DropoffStation = NormalizeDropoffStationKey(dto.DropoffStation),
            DropoffStationCode = NormalizeDropoffStationCode(dto.DropoffStationCode, dto.DropoffStation),
            Station = station,
            TimeToUse = NormalizeToUtc(dto.TimeToUse)?.ToString("O"),
            Items = dto.Items
                .Select(x => new
                {
                    MaterialNo = x.MaterialNo.Trim(),
                    MaterialDes = x.MaterialDes.Trim(),
                    Unit = x.Unit.Trim(),
                    x.QtyRequest,
                    DropoffStation = NormalizeDropoffStationKey(x.DropoffStation),
                    DropoffStationCode = NormalizeDropoffStationCode(x.DropoffStationCode, x.DropoffStation)
                })
                .OrderBy(x => x.MaterialNo)
                .ThenBy(x => x.MaterialDes)
                .ThenBy(x => x.QtyRequest)
                .ThenBy(x => x.Unit)
                .ThenBy(x => x.DropoffStation)
                .ThenBy(x => x.DropoffStationCode)
                .ToList()
        };

        var json = JsonSerializer.Serialize(normalizedPayload);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static List<string> GetRequestedDropoffStations(CreateOrderDto dto)
    {
        return dto.Items
            .Select(x => NormalizeDropoffStationKey(x.DropoffStation))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();
    }

    private static string BuildDropoffStationSummary(CreateOrderDto dto)
    {
        return string.Join(", ", GetRequestedDropoffStations(dto));
    }

    private static string ResolveOrderType(string? value)
    {
        return OrderType.Normalize(value);
    }

    private static string ResolveOrderStation(CreateOrderDto dto)
    {
        if (OrderType.IsPlan(dto.OrderType))
        {
            return NormalizeDropoffStationKey(dto.DropoffStation);
        }

        return dto.Station.Trim();
    }

    private static string ResolveOrderItemStation(CreateOrderItemDto item, string fallbackStation)
    {
        return string.IsNullOrWhiteSpace(item.Station)
            ? fallbackStation
            : item.Station.Trim();
    }

    private static string NormalizeDropoffStationCode(params string?[] values)
    {
        return values
            .Select(value => value?.Trim())
            .FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))
            ?? string.Empty;
    }

    private static long ComputeStableLockKey(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return BitConverter.ToInt64(hash, 0);
    }

    private static string NormalizeDropoffStationKey(string? value)
    {
        return LineNameNormalizer.NormalizeKey(value);
    }

    private static string NormalizeSubOrderLocationType(string? value)
    {
        return LocationTypeMapper.ToOmsLocationType(value);
    }

    private static string NormalizeWhLocationType(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : LocationTypeMapper.ToOmsLocationType(value);
    }

    private static string ResolveOrderItemLocationType(CreateOrderItemDto item)
    {
        return OrderCreationPlanner.ResolvePrimaryLocationType(item) ?? string.Empty;
    }

    private static string NormalizeLocationPermissionKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private static string BuildPartLocationTypeKey(string? partNo, string? locationType)
    {
        return $"{(partNo ?? string.Empty).Trim().ToUpperInvariant()}|{NormalizeSubOrderLocationType(locationType)}";
    }

    private static List<OrderSubItemAllocation> BuildOrderSubItemAllocations(
        OrderItem orderItem,
        IReadOnlyList<RequestedOrderStockRow> requestedRows)
    {
        var allocations = new List<OrderSubItemAllocation>();

        if (requestedRows.Count == 0)
        {
            allocations.Add(new OrderSubItemAllocation(
                OrderItemId: orderItem.Id,
                MaterialNo: orderItem.MaterialNo,
                MaterialDes: orderItem.MaterialDes,
                Unit: orderItem.Unit,
                LocationType: NormalizeSubOrderLocationType(orderItem.LocationType),
                Qty: orderItem.QtyRequest));
            return allocations;
        }

        allocations.AddRange(requestedRows
            .Where(x => x.QtyRequest > 0)
            .Select(requestedRow => new OrderSubItemAllocation(
                OrderItemId: orderItem.Id,
                MaterialNo: orderItem.MaterialNo,
                MaterialDes: orderItem.MaterialDes,
                Unit: orderItem.Unit,
                LocationType: NormalizeSubOrderLocationType(requestedRow.LocationType),
                Qty: requestedRow.QtyRequest)));

        return allocations;
    }

    private static string GetEffectiveLocationType(string? warehouseLocationType, string? fallbackLocationType)
    {
        var resolved = NormalizeSubOrderLocationType(warehouseLocationType);
        if (!string.Equals(resolved, "UNKNOWN", StringComparison.OrdinalIgnoreCase))
        {
            return resolved;
        }

        return NormalizeSubOrderLocationType(fallbackLocationType);
    }

    private static string ToWarehouseLocationTypeQueryValue(string? locationType)
    {
        return LocationTypeMapper.ToWarehouseQueryLocationType(locationType);
    }

    private static string BuildSubOrderNo(string orderNo, string locationType)
    {
        return $"{orderNo}-{ToSubOrderNoLocationCode(locationType)}";
    }

    private static string ToSubOrderNoLocationCode(string? locationType)
    {
        return NormalizeSubOrderLocationType(locationType) switch
        {
            LocationTypeMapper.WorkInProcess => "WIP",
            var normalized => normalized
        };
    }

    private static string BuildSourceLocationSummary(IEnumerable<string?> sourceLocations)
    {
        var summary = string.Join(
            ", ",
            sourceLocations
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        return string.IsNullOrWhiteSpace(summary) ? "UNKNOWN" : summary;
    }

    private static string? ResolvePickupLocationName(
        string? sourceLocation,
        IReadOnlyDictionary<string, string> pickupLocationNamesByWarehouseLocationCode)
    {
        if (string.IsNullOrWhiteSpace(sourceLocation))
        {
            return null;
        }

        return pickupLocationNamesByWarehouseLocationCode.TryGetValue(
            sourceLocation.Trim().ToUpperInvariant(),
            out var pickupLocationName)
            ? pickupLocationName
            : sourceLocation.Trim();
    }

    private static bool IsOrderCreateIdempotencyUniqueViolation(DbUpdateException ex)
    {
        return ex.InnerException is PostgresException postgresException &&
               postgresException.SqlState == PostgresErrorCodes.UniqueViolation &&
               string.Equals(
                   postgresException.ConstraintName,
                   "IX_OrderCreateIdempotencies_RequesterKey_IdempotencyKey",
                   StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> GetMatchedOrderStatuses(string search)
    {
        var normalizedSearch = NormalizeStatusSearch(search);
        if (string.IsNullOrWhiteSpace(normalizedSearch))
            return new List<string>();

        return ActiveOrderStatuses
            .Select(OrderStatusMapper.ToDb)
            .Where(status =>
            {
                var normalizedStatus = NormalizeStatusSearch(status);
                return normalizedStatus.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase) ||
                       normalizedSearch.Contains(normalizedStatus, StringComparison.OrdinalIgnoreCase);
            })
            .ToList();
    }

    private static IQueryable<OrderSummarySnapshot>? TryBuildTargetedOrderSearchQuery(IQueryable<OrderSummarySnapshot> query, string search)
    {
        var matchedStatuses = GetMatchedOrderStatuses(search);

        if (DateOnly.TryParse(search, out var searchDate))
        {
            var startOfDay = new DateTime(searchDate.Year, searchDate.Month, searchDate.Day, 0, 0, 0, DateTimeKind.Utc);
            var endOfDay = startOfDay.AddDays(1);

            return query.Where(o =>
                (o.TimeToUse >= startOfDay && o.TimeToUse < endOfDay) ||
                (o.CreatedAt >= startOfDay && o.CreatedAt < endOfDay));
        }

        if (int.TryParse(search, out var numericValue))
        {
            return query.Where(o =>
                o.OrderId == numericValue ||
                o.IdDropoffStation == numericValue);
        }

        if (search.StartsWith("OD-", StringComparison.OrdinalIgnoreCase))
        {
            return query.Where(o => EF.Functions.ILike(o.OrderNo, search));
        }

        if (search.StartsWith("TMS-", StringComparison.OrdinalIgnoreCase))
        {
            return query.Where(o =>
                o.TmsDispatchRef != null &&
                EF.Functions.ILike(o.TmsDispatchRef, search));
        }

        if (IsLikelyWorkOrderNumber(search))
        {
            return query.Where(o => o.WONo == search);
        }

        if (matchedStatuses.Count > 0)
        {
            return query.Where(o => matchedStatuses.Contains(o.CurrentStatus));
        }

        if (search.Length <= 20)
        {
            return query.Where(o =>
                EF.Functions.ILike(o.Line, search) ||
                EF.Functions.ILike(o.DropoffStation, search) ||
                EF.Functions.ILike(o.Model, search) ||
                EF.Functions.ILike(o.CreatedByName, search) ||
                EF.Functions.ILike(o.WONo, search));
        }

        return null;
    }

    private static IQueryable<OrderSummarySnapshot>? TryBuildFastOrderSearchQuery(IQueryable<OrderSummarySnapshot> query, string search)
    {
        var prefixPattern = $"{search}%";

        if (search.StartsWith("OD-", StringComparison.OrdinalIgnoreCase))
        {
            return query.Where(o => EF.Functions.ILike(o.OrderNo, prefixPattern));
        }

        if (search.StartsWith("TMS-", StringComparison.OrdinalIgnoreCase))
        {
            return query.Where(o =>
                o.TmsDispatchRef != null &&
                EF.Functions.ILike(o.TmsDispatchRef, prefixPattern));
        }

        if (IsLikelyWorkOrderNumber(search))
        {
            return query.Where(o => EF.Functions.ILike(o.WONo, prefixPattern));
        }

        if (search.Length >= BroadOrderSearchMinimumLength)
        {
            return query.Where(o =>
                EF.Functions.ILike(o.Line, prefixPattern) ||
                EF.Functions.ILike(o.DropoffStation, prefixPattern) ||
                EF.Functions.ILike(o.CreatedByName, prefixPattern) ||
                EF.Functions.ILike(o.Model, prefixPattern));
        }

        return null;
    }

    private static IQueryable<OrderSummarySnapshot> BuildBroadOrderSearchQuery(IQueryable<OrderSummarySnapshot> query, string search)
    {
        var likePattern = $"%{search}%";

        return query.Where(o =>
            EF.Functions.ILike(o.SearchText, likePattern));
    }

    private static bool CanUseBroadOrderSearch(string search)
        => search.Length >= BroadOrderSearchMinimumLength;

    private static bool IsLikelyWorkOrderNumber(string search)
        => search.Length >= 6 && search.All(char.IsDigit);

    private static string NormalizeStatusSearch(string value)
    {
        return string.Concat(value
            .Where(c => !char.IsWhiteSpace(c) && c != '_' && c != '-'))
            .ToUpperInvariant();
    }

    private static (DateTime? StartDateTimeUtc, DateTime? EndDateTimeExclusiveUtc) GetDateRangeUtc(DateOnly? startDate, DateOnly? endDate)
    {
        DateTime? start = null;
        DateTime? endExclusive = null;

        if (startDate.HasValue)
        {
            start = new DateTime(startDate.Value.Year, startDate.Value.Month, startDate.Value.Day, 0, 0, 0, DateTimeKind.Utc);
        }

        if (endDate.HasValue)
        {
            endExclusive = new DateTime(endDate.Value.Year, endDate.Value.Month, endDate.Value.Day, 0, 0, 0, DateTimeKind.Utc).AddDays(1);
        }

        return (start, endExclusive);
    }

    private static (DateTime StartUtc, DateTime EndUtcExclusive) GetBangkokDateRangeUtc(DateOnly date)
    {
        var localStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var localEndExclusive = date.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return (
            TimeZoneInfo.ConvertTimeToUtc(localStart, BangkokTimeZone),
            TimeZoneInfo.ConvertTimeToUtc(localEndExclusive, BangkokTimeZone));
    }

    private static DateTime? NormalizeToUtc(DateTime? value)
    {
        if (!value.HasValue)
        {
            return null;
        }

        return value.Value.Kind switch
        {
            DateTimeKind.Utc => value.Value,
            DateTimeKind.Local => value.Value.ToUniversalTime(),
            DateTimeKind.Unspecified => TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value.Value, DateTimeKind.Unspecified),
                BangkokTimeZone),
            _ => value.Value
        };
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
    }

    private static string? TryGetLotLocationSnapshot(
        string lotNo,
        IReadOnlyDictionary<string, string>? lotLocationSnapshotByLotNo)
    {
        if (string.IsNullOrWhiteSpace(lotNo) || lotLocationSnapshotByLotNo == null)
        {
            return null;
        }

        return lotLocationSnapshotByLotNo.TryGetValue(lotNo.Trim(), out var location)
            ? string.IsNullOrWhiteSpace(location) ? null : location.Trim()
            : null;
    }

    private async Task<Dictionary<string, string>> GetReservedLotLocationsAsync(Order order)
    {
        var orderNo = order.OrderNo?.Trim();
        if (string.IsNullOrWhiteSpace(orderNo))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var lookupResult = await _warehouseStockService.GetReservationLocationSnapshotsByOrderNoAsync(
            orderNo,
            CancellationToken.None);

        return lookupResult.IsSuccess && lookupResult.Data != null
            ? new Dictionary<string, string>(lookupResult.Data, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    private async Task RefreshReservedLotSnapshotsAsync(Order order)
    {
        var reservedLotLocations = await GetReservedLotLocationsAsync(order);
        if (reservedLotLocations.Count == 0)
        {
            return;
        }

        foreach (var orderItem in order.OrderItems)
        {
            var allocations = DeserializeReservedLotsRaw(orderItem.ReservedLotsJson, orderItem.Id);
            if (allocations.Count == 0)
            {
                continue;
            }

            var updated = false;
            foreach (var allocation in allocations)
            {
                var snapshot = TryGetLotLocationSnapshot(allocation.LotNo, reservedLotLocations);
                if (!string.IsNullOrWhiteSpace(snapshot) &&
                    !string.Equals(allocation.LocationSnapshot, snapshot, StringComparison.OrdinalIgnoreCase))
                {
                    allocation.LocationSnapshot = snapshot;
                    updated = true;
                }
            }

            if (updated)
            {
                orderItem.ReservedLotsJson = JsonSerializer.Serialize(allocations);
            }
        }
    }

    private async Task<Dictionary<string, string>> GetPickupLocationNamesByWarehouseLocationCodeAsync(
        IEnumerable<string> warehouseLocationCodes)
    {
        var normalizedCodes = warehouseLocationCodes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (normalizedCodes.Count == 0)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        var pickupMappings = await _context.PickupLocationMappings
            .AsNoTracking()
            .Where(x => normalizedCodes.Contains(x.WarehouseLocationCode))
            .Select(x => new { x.WarehouseLocationCode, x.PickupLocationName })
            .ToListAsync();

        return pickupMappings
            .Where(x => !string.IsNullOrWhiteSpace(x.PickupLocationName))
            .GroupBy(x => x.WarehouseLocationCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Select(x => x.PickupLocationName.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x)
                    .First(),
                StringComparer.OrdinalIgnoreCase);
    }

    private Task PublishOrderStatusChangedAsync(
        Order order,
        DateTime changedAt,
        string? changedByAuthUserKey,
        string? previousStatus = null)
    {
        return _realtimePublisher.PublishOrderStatusChangedAsync(
            new OrderStatusChangedRealtimeDto
            {
                EventType = RealtimeEventNames.OrderStatusChanged,
                OrderId = order.Id,
                SubOrderId = null,
                OrderNo = order.OrderNo,
                SubOrderNo = null,
                Line = order.Line,
                LocationType = "Order",
                DropoffStation = order.DropoffStation,
                CreatedByAuthUserKey = order.CreatedByAuthUserKey,
                PreviousStatus = previousStatus,
                CurrentStatus = order.CurrentStatus,
                ProgressPercent = OrderProgressCalculator.CalculateOrderProgress(order.SubOrders),
                ChangedAt = changedAt,
                ChangedByAuthUserKey = changedByAuthUserKey
            });
    }

    private static Dictionary<int, string> GetPickupLocationsByOrderItemId(IEnumerable<OrderItem> orderItems)
    {
        var pickupLocationsByOrderItemId = new Dictionary<int, string>();
        foreach (var orderItem in orderItems.OrderBy(x => x.Id))
        {
            var pickupNames = new[] { orderItem.PickupLocation }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (pickupNames.Count > 0)
            {
                pickupLocationsByOrderItemId[orderItem.Id] = string.Join(", ", pickupNames);
            }
        }

        return pickupLocationsByOrderItemId;
    }

    private static string GetCombinedPickupLocationText(IEnumerable<OrderItem> orderItems)
    {
        var pickupLocations = orderItems
            .Select(x => x.PickupLocation)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return pickupLocations.Count == 0
            ? string.Empty
            : string.Join(", ", pickupLocations);
    }

    private static string? GetCombinedPickupLocationTextFromSubItems(IEnumerable<string?> pickupLocations)
    {
        var distinctPickupLocations = pickupLocations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return distinctPickupLocations.Count == 0
            ? null
            : string.Join(", ", distinctPickupLocations);
    }

    private static List<OrderItemPrepareLotResponseDto> MapPrepareLots(IEnumerable<OrderSubItemPrepareLot> prepareLots)
    {
        return prepareLots
            .OrderBy(x => x.Id)
            .Select(x => new OrderItemPrepareLotResponseDto
            {
                Id = x.Id,
                LotNo = x.LotNo,
                PartNo = x.PartNo,
                Qty = x.Qty,
                TotalWeight = x.TotalWeight,
                Location = string.IsNullOrWhiteSpace(x.Location) ? null : x.Location,
                Status = GetEffectiveLotStatus(x),
                ShipmentId = string.IsNullOrWhiteSpace(x.ShipmentId) ? null : x.ShipmentId,
                DeliveryBy = string.IsNullOrWhiteSpace(x.DeliveryBy) ? null : x.DeliveryBy,
                ReceivedBy = string.IsNullOrWhiteSpace(x.ReceivedBy) ? null : x.ReceivedBy,
                ReceivedAt = x.ReceivedAt,
                RejectReason = string.IsNullOrWhiteSpace(x.RejectReason) ? null : x.RejectReason
            })
            .ToList();
    }

    private List<OrderItemReservedLotResponseDto> MapReservedLots(
        OrderItem orderItem,
        IReadOnlyDictionary<string, string>? reservedLotLocations = null,
        IReadOnlyDictionary<string, string>? pickupLocationNamesByWarehouseLocationCode = null)
    {
        var prepareLots = orderItem.SubItems
            .SelectMany(x => x.PrepareLots)
            .ToList();

        if (prepareLots.Count > 0)
        {
            return prepareLots
                .OrderBy(x => x.Id)
                .Select(x => new OrderItemReservedLotResponseDto
                {
                    LotNo = x.LotNo,
                    Qty = x.Qty,
                    Location = string.IsNullOrWhiteSpace(x.Location) ? null : x.Location,
                    PickupLocationName = string.IsNullOrWhiteSpace(orderItem.PickupLocation) ? null : orderItem.PickupLocation
                })
                .ToList();
        }

        return DeserializeReservedLots(
            orderItem.ReservedLotsJson,
            orderItem.Id,
            fallbackPickupLocationName: orderItem.PickupLocation,
            reservedLotLocations: reservedLotLocations,
            pickupLocationNamesByWarehouseLocationCode: pickupLocationNamesByWarehouseLocationCode);
    }

    private static string? GetEffectiveLotStatus(OrderSubItemPrepareLot lot)
    {
        if (lot.ReceivedAt.HasValue && string.IsNullOrWhiteSpace(lot.RejectReason))
        {
            return PrepareLotStatus.Delivered;
        }

        if (lot.ReceivedAt.HasValue && !string.IsNullOrWhiteSpace(lot.RejectReason))
        {
            return PrepareLotStatus.Reject;
        }

        if (!string.IsNullOrWhiteSpace(lot.Status))
        {
            return lot.Status;
        }

        return null;
    }

    private static decimal GetEffectiveQtyReceive(IEnumerable<OrderSubItem> subItems, decimal fallbackQtyReceive)
    {
        var lots = subItems
            .SelectMany(x => x.PrepareLots)
            .ToList();

        if (lots.Count == 0)
        {
            return fallbackQtyReceive;
        }

        return lots
            .Where(IsDeliveredLot)
            .Sum(x => x.Qty);
    }

    private static string GetEffectiveOrderStatus(Order order)
    {
        return OrderStatusCalculator.CalculateParentStatus(order.SubOrders, order.CurrentStatus);
    }

    private static string NormalizeParentOrderStatus(string? status)
    {
        return string.Equals(status, OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED), StringComparison.OrdinalIgnoreCase)
            ? OrderStatusMapper.ToDb(OrderStatus.PENDING)
            : string.IsNullOrWhiteSpace(status)
                ? OrderStatusMapper.ToDb(OrderStatus.PENDING)
                : status.Trim().ToUpperInvariant();
    }

    private static bool IsDeliveredLot(OrderSubItemPrepareLot lot)
    {
        return string.IsNullOrWhiteSpace(lot.RejectReason) &&
               (IsLotStatus(lot, PrepareLotStatus.Delivered) ||
                lot.ReceivedAt.HasValue);
    }

    private static bool IsLotStatus(OrderSubItemPrepareLot lot, string status)
    {
        return string.Equals(lot.Status, status, StringComparison.OrdinalIgnoreCase);
    }

    private List<OrderItemReservedLotResponseDto> DeserializeReservedLots(
        string? reservedLotsJson,
        int orderItemId,
        string? fallbackPickupLocationName = null,
        IReadOnlyDictionary<string, string>? reservedLotLocations = null,
        IReadOnlyDictionary<string, string>? pickupLocationNamesByWarehouseLocationCode = null)
    {
        if (string.IsNullOrWhiteSpace(reservedLotsJson))
        {
            return [];
        }

        try
        {
            var allocations = JsonSerializer.Deserialize<List<OrderItemReservedLotAllocation>>(reservedLotsJson);
            if (allocations == null || allocations.Count == 0)
            {
                return [];
            }

            return allocations.Select(x => new OrderItemReservedLotResponseDto
            {
                LotNo = x.LotNo,
                Qty = x.ReservedQty,
                Location = GetResolvedLotLocation(x.LotNo, x.LocationSnapshot, reservedLotLocations),
                PickupLocationName = GetResolvedLotPickupLocationName(
                    x.LotNo,
                    x.LocationSnapshot,
                    reservedLotLocations,
                    pickupLocationNamesByWarehouseLocationCode,
                    fallbackPickupLocationName)
            }).ToList();
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Invalid ReservedLotsJson for order item {OrderItemId}; returning empty reserved lot list.",
                orderItemId);
            return [];
        }
    }

    private List<OrderItemReservedLotAllocation> DeserializeReservedLotsRaw(string? reservedLotsJson, int orderItemId)
    {
        if (string.IsNullOrWhiteSpace(reservedLotsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<OrderItemReservedLotAllocation>>(reservedLotsJson) ?? [];
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Invalid ReservedLotsJson for order item {OrderItemId}; returning empty reserved lot allocation list.",
                orderItemId);
            return [];
        }
    }

    private static string? GetResolvedLotLocation(
        string lotNo,
        string? snapshotLocation,
        IReadOnlyDictionary<string, string>? reservedLotLocations)
    {
        if (reservedLotLocations != null &&
            !string.IsNullOrWhiteSpace(lotNo) &&
            reservedLotLocations.TryGetValue(lotNo.Trim(), out var liveLocation) &&
            !string.IsNullOrWhiteSpace(liveLocation))
        {
            return liveLocation.Trim();
        }

        return string.IsNullOrWhiteSpace(snapshotLocation) ? null : snapshotLocation.Trim();
    }

    private static string? GetResolvedLotPickupLocationName(
        string lotNo,
        string? snapshotLocation,
        IReadOnlyDictionary<string, string>? reservedLotLocations,
        IReadOnlyDictionary<string, string>? pickupLocationNamesByWarehouseLocationCode,
        string? fallbackPickupLocationName)
    {
        var locationCode = GetResolvedLotLocation(lotNo, snapshotLocation, reservedLotLocations);
        if (!string.IsNullOrWhiteSpace(locationCode) &&
            pickupLocationNamesByWarehouseLocationCode != null &&
            pickupLocationNamesByWarehouseLocationCode.TryGetValue(locationCode.Trim().ToUpperInvariant(), out var pickupLocationName) &&
            !string.IsNullOrWhiteSpace(pickupLocationName))
        {
            return pickupLocationName.Trim();
        }

        return string.IsNullOrWhiteSpace(fallbackPickupLocationName)
            ? null
            : fallbackPickupLocationName.Trim();
    }

    private static OrderStepLog? GetLatestStepLog(IEnumerable<OrderStepLog> stepLogs, string stepName)
    {
        return stepLogs
            .Where(x => string.Equals(x.StepName, stepName, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.StepAt)
            .ThenByDescending(x => x.Id)
            .FirstOrDefault();
    }

    private List<OrderShipmentRoundDto> DeserializeShipmentRounds(string? shipmentRoundsJson, int orderId)
    {
        if (string.IsNullOrWhiteSpace(shipmentRoundsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<OrderShipmentRoundDto>>(shipmentRoundsJson) ?? [];
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "Invalid ShipmentRoundsJson for order {OrderId}; returning empty shipment round list.",
                orderId);
            return [];
        }
    }

    private DateTime? GetShipmentAtFromShipmentRounds(string? shipmentRoundsJson, int orderId)
    {
        var shipmentRounds = DeserializeShipmentRounds(shipmentRoundsJson, orderId);
        return shipmentRounds
            .Where(x => x.ShipmentAt.HasValue)
            .OrderBy(x => x.RoundNo)
            .ThenBy(x => x.ShipmentAt)
            .Select(x => x.ShipmentAt)
            .FirstOrDefault();
    }

    private DateTime? GetCompleteAtFromShipmentRounds(string? shipmentRoundsJson, int orderId)
    {
        var shipmentRounds = DeserializeShipmentRounds(shipmentRoundsJson, orderId);
        return shipmentRounds
            .Where(x => x.CompleteAt.HasValue)
            .OrderByDescending(x => x.RoundNo)
            .ThenByDescending(x => x.CompleteAt)
            .Select(x => x.CompleteAt)
            .FirstOrDefault();
    }

    private static string? NormalizeLoadType(string? loadType)
    {
        if (string.IsNullOrWhiteSpace(loadType))
        {
            return null;
        }

        var normalized = loadType.Trim();
        if (string.Equals(normalized, "Box", StringComparison.OrdinalIgnoreCase))
        {
            return "Box";
        }

        if (string.Equals(normalized, "Tray", StringComparison.OrdinalIgnoreCase))
        {
            return "Tray";
        }

        return null;
    }

}

