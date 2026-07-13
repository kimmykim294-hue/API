using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;

namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    public async Task<GetOrdersResponseDto> GetOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate)
    {
        return await GetOrdersCoreAsync(page, pageSize, search, status, todayOnly: false, startDate, endDate, OrderScopeMode.CreatedByCurrentUser, null);
    }

    public async Task<GetOrdersResponseDto> GetOrdersByMyLinesAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate)
    {
        return await GetOrdersCoreAsync(page, pageSize, search, status, todayOnly: false, startDate, endDate, OrderScopeMode.AccessibleOrderLines, null);
    }

    public async Task<GetOrdersResponseDto> GetTodayOrdersAsync(int page, int pageSize, string? search, string? status)
    {
        return await GetOrdersCoreAsync(page, pageSize, search, status, todayOnly: true, null, null, OrderScopeMode.CreatedByCurrentUser, null);
    }

    public async Task<GetOrdersResponseDto> GetOrdersNeededByDateAsync(int page, int pageSize, string? search, string? status, int dayOffset)
    {
        var bangkokToday = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetDate = bangkokToday.AddDays(Math.Clamp(dayOffset, 0, 2));
        return await GetOrdersCoreAsync(page, pageSize, search, status, todayOnly: false, null, null, OrderScopeMode.CreatedByCurrentUser, targetDate);
    }

    public async Task<OrderListSummaryDto> GetOrdersSummaryAsync(bool todayOnly)
    {
        var scopedQuery = await ApplyOrderSummaryScopeAsync(
            _context.OrderSummarySnapshots
                .AsNoTracking()
                .AsQueryable());

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);

        var query = todayOnly
            ? scopedQuery.Where(o => o.CreatedAt >= today && o.CreatedAt < tomorrow)
            : scopedQuery;

        var aggregateCounts = await scopedQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = todayOnly
                    ? g.Count(o => o.CreatedAt >= today && o.CreatedAt < tomorrow)
                    : g.Count(),
                Today = g.Count(o => o.CreatedAt >= today && o.CreatedAt < tomorrow),
            })
            .SingleOrDefaultAsync();
        var todoListCount = await CountTodayOrderPlacedSubOrdersAsync();

        var statusCountsFromDb = await query
            .GroupBy(o => o.CurrentStatus)
            .Select(g => new
            {
                Status = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        var result = new OrderListSummaryDto
        {
            Total = aggregateCounts?.Total ?? 0,
            Today = todayOnly ? aggregateCounts?.Total ?? 0 : aggregateCounts?.Today ?? 0,
            TodoList = todoListCount,
            StatusCounts = ActiveOrderStatuses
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
        return result;
    }

    private async Task<int> CountTodayOrderPlacedSubOrdersAsync()
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var (startUtc, endUtcExclusive) = GetBangkokDateRangeUtc(today);
        var orderPlacedStatus = OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED);
        var query = await ApplySubOrderTodoScopeAsync(
            _context.OrderSubOrders
                .AsNoTracking()
                .AsQueryable());

        return await query
            .Where(x => x.CurrentStatus == orderPlacedStatus)
            .Where(x =>
                (x.TimeToUse ??
                 (x.Order != null ? x.Order.TimeToUse : null) ??
                 (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) >= startUtc)
            .Where(x =>
                (x.TimeToUse ??
                 (x.Order != null ? x.Order.TimeToUse : null) ??
                 (x.Order != null && x.Order.SummarySnapshot != null ? x.Order.SummarySnapshot.TimeToUse : null)) < endUtcExclusive)
            .CountAsync();
    }

    private async Task<IQueryable<OrderSubOrder>> ApplySubOrderTodoScopeAsync(IQueryable<OrderSubOrder> query)
    {
        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        var profile = await GetCurrentUserProfileForSubOrderScopeAsync();

        if (IsSubOrderVisibilityBypassed(profile))
        {
            return query;
        }

        var accessibleLocationTypes = GetSubOrderVisibleLocationTypes(profile)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();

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
                return string.IsNullOrWhiteSpace(authUserKey)
                    ? query.Where(_ => false)
                    : query.Where(x =>
                        x.Order != null &&
                        x.Order.CreatedByAuthUserKey == authUserKey);
            }

            return query.Where(x =>
                x.Order != null &&
                (
                    (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                    ((x.LocationType != null &&
                      (x.LocationType.ToUpper() == "WIP" ||
                       x.LocationType.ToUpper() == "WORK_IN_PROCESS")) &&
                     !string.IsNullOrWhiteSpace(x.Order.DropoffStation) &&
                     (
                         visibleDropoffStations.Contains(x.Order.DropoffStation) ||
                         visibleDropoffStations.Contains(
                             x.Order.DropoffStation.Replace("LINE-", string.Empty)
                                 .Replace("LINE_", string.Empty)
                                 .Replace("LINE ", string.Empty))))
                ));
        }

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

        return query.Where(x =>
            x.Order != null &&
            (
                (!string.IsNullOrWhiteSpace(authUserKey) && x.Order.CreatedByAuthUserKey == authUserKey) ||
                accessibleLocationTypes.Contains(x.LocationType.ToUpper())
            ));
    }

    private async Task<AppUser?> GetCurrentUserProfileForSubOrderScopeAsync()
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

    private static bool IsSubOrderVisibilityBypassed(AppUser? profile)
    {
        if (AccessRoles.IsAdmin(profile))
        {
            return true;
        }

        return IsEngineerRoleOrDepartment(
            profile?.RoleName,
            AccessRoles.GetDepartmentName(profile));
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

    private async Task<HashSet<string>> GetNormalizedVisibleDropoffStationsAsync()
    {
        var accessibleDropoffStations = await _accessPolicyService.GetAccessibleDropoffStationsAsync();
        return accessibleDropoffStations
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeDropoffStationKey)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<GetOrdersResponseDto> GetOrdersCoreAsync(int page, int pageSize, string? search, string? status, bool todayOnly, DateOnly? startDate, DateOnly? endDate, OrderScopeMode scopeMode, DateOnly? timeToUseDate)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);

        var query = _context.OrderSummarySnapshots
            .AsNoTracking()
            .AsQueryable();

        query = scopeMode == OrderScopeMode.AccessibleOrderLines
            ? await ApplyOrderSummaryLineScopeAsync(query)
            : await ApplyOrderSummaryScopeAsync(query);

        if (scopeMode == OrderScopeMode.CreatedByCurrentUser)
        {
            if (!await _accessPolicyService.IsScopeBypassedAsync())
            {
                var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
                if (string.IsNullOrWhiteSpace(authUserKey))
                {
                    return new GetOrdersResponseDto
                    {
                        Page = page,
                        PageSize = pageSize,
                        Total = 0,
                        TotalPages = 0,
                        Data = []
                    };
                }

                query = query.Where(o => o.CreatedByAuthUserKey == authUserKey);
            }
        }

        if (timeToUseDate.HasValue)
        {
            var (startUtc, endUtcExclusive) = GetBangkokDateRangeUtc(timeToUseDate.Value);
            query = query.Where(o => o.TimeToUse.HasValue &&
                                     o.TimeToUse.Value >= startUtc &&
                                     o.TimeToUse.Value < endUtcExclusive);
        }
        else if (todayOnly)
        {
            query = query.Where(o => o.CreatedAt >= today && o.CreatedAt < tomorrow);
        }
        else
        {
            var (startDateTime, endDateTimeExclusive) = GetDateRangeUtc(startDate, endDate);
            if (startDateTime.HasValue)
            {
                query = query.Where(o => o.CreatedAt >= startDateTime.Value);
            }

            if (endDateTimeExclusive.HasValue)
            {
                query = query.Where(o => o.CreatedAt < endDateTimeExclusive.Value);
            }
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var matchedStatuses = GetMatchedOrderStatuses(status.Trim());
            if (matchedStatuses.Count > 0)
            {
                query = query.Where(o => matchedStatuses.Contains(o.CurrentStatus));
            }
            else
            {
                query = query.Where(_ => false);
            }
        }

        int? precomputedTotal = null;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            var targetedQuery = TryBuildTargetedOrderSearchQuery(query, trimmedSearch);
            if (targetedQuery != null)
            {
                var targetedTotal = await targetedQuery.CountAsync();
                if (targetedTotal > 0)
                {
                    query = targetedQuery;
                    precomputedTotal = targetedTotal;
                }
            }

            if (!precomputedTotal.HasValue)
            {
                var fastPathQuery = TryBuildFastOrderSearchQuery(query, trimmedSearch);
                if (fastPathQuery != null)
                {
                    var fastPathTotal = await fastPathQuery.CountAsync();
                    if (fastPathTotal > 0)
                    {
                        query = fastPathQuery;
                        precomputedTotal = fastPathTotal;
                    }
                }
            }

            if (!precomputedTotal.HasValue)
            {
                if (CanUseBroadOrderSearch(trimmedSearch))
                {
                    query = BuildBroadOrderSearchQuery(query, trimmedSearch);
                }
                else
                {
                    query = query.Where(_ => false);
                }
            }
        }

        var now = DateTime.UtcNow;
        var terminalStatuses = new[]
        {
            OrderStatusMapper.ToDb(OrderStatus.COMPLETE),
            OrderStatusMapper.ToDb(OrderStatus.CANCEL),
            OrderStatusMapper.ToDb(OrderStatus.REJECT)
        };

        query = query
            .OrderByDescending(o =>
                o.TimeToUse.HasValue &&
                o.TimeToUse.Value <= now &&
                !terminalStatuses.Contains(o.CurrentStatus))
            .ThenBy(o => !o.TimeToUse.HasValue)
            .ThenBy(o => o.TimeToUse)
            .ThenByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.OrderId);

        var total = precomputedTotal ?? await query.CountAsync();
        var data = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(order => new
            {
                Id = order.OrderId,
                order.OrderNo,
                order.Line,
                order.WONo,
                order.OrderType,
                order.DropoffStation,
                order.Station,
                order.TimeToUse,
                order.CurrentStatus,
                order.CompleteAt,
                order.CancelAt,
                order.CancelByName,
                order.CancelReason
            })
            .ToListAsync();

        var mappedData = data
            .Select(order =>
            {
                var alertState = OrderTimingCalculator.CalculateTimeToUseAlertState(
                    order.TimeToUse,
                    order.CurrentStatus,
                    order.CompleteAt);

                return new GetOrderResponseDto
                {
                    Id = order.Id,
                    OrderNo = order.OrderNo,
                    Line = order.Line,
                    WONo = order.WONo,
                    OrderType = OrderType.Normalize(order.OrderType),
                    DropoffStation = order.DropoffStation,
                    Station = order.Station,
                    TimeToUse = order.TimeToUse,
                    TimeToUseMinutesLeft = alertState.MinutesLeft,
                    TimeToUseAlertLevel = alertState.AlertLevel,
                    IsLateNow = alertState.IsLateNow,
                    WasLate = alertState.WasLate,
                    LateAt = alertState.LateAt,
                    CurrentStatus = NormalizeParentOrderStatus(order.CurrentStatus),
                    ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateOrderProgressFromStatus(order.CurrentStatus),
                    CancelAt = order.CancelAt,
                    CancelByName = order.CancelByName,
                    CancelReason = order.CancelReason
                };
            })
            .ToList();

        return new GetOrdersResponseDto
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = mappedData
        };
    }

    public async Task<GetOrderByIdResponseDto?> GetOrderByIdAsync(int id)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.SummarySnapshot)
            .Include(o => o.TimelineSnapshot)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
            .Include(o => o.OrderStepLogs)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
            return null;

        if (!await CanViewOrderAsync(order))
        {
            return null;
        }

        var completeLog = GetLatestStepLog(order.OrderStepLogs, OrderStatusMapper.ToDb(OrderStatus.COMPLETE));
        var completeAt = order.TimelineSnapshot?.CompleteAt ?? completeLog?.StepAt;
        var effectiveCurrentStatus = GetEffectiveOrderStatus(order);
        var timeToUse = GetEffectiveTimeToUse(order);
        var alertState = OrderTimingCalculator.CalculateTimeToUseAlertState(
            timeToUse,
            effectiveCurrentStatus,
            completeAt);
        var visibleSubOrders = await GetVisibleSubOrdersForOrderDetailAsync(order);

        return new GetOrderByIdResponseDto
        {
            Id = order.Id,
            OrderNo = order.OrderNo,
            WONo = order.WONo,
            Model = order.Model,
            OrderType = OrderType.Normalize(order.OrderType),
            Line = order.Line,
            DropoffStation = order.DropoffStation,
            Station = order.Station,
            TimeToUse = timeToUse,
            TimeToUseMinutesLeft = alertState.MinutesLeft,
            TimeToUseAlertLevel = alertState.AlertLevel,
            IsLateNow = alertState.IsLateNow,
            WasLate = alertState.WasLate,
            LateAt = alertState.LateAt,
            CreatedByName = order.CreatedByName,
            CurrentStatus = NormalizeParentOrderStatus(effectiveCurrentStatus),
            ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateOrderProgress(visibleSubOrders),
            CreatedAt = order.CreatedAt,
            CompleteAt = completeAt,
            SubOrders = visibleSubOrders
                .OrderBy(x => x.SubOrderNo, StringComparer.OrdinalIgnoreCase)
                .Select(x =>
                {
                    var subOrderTimeToUse = x.TimeToUse ?? timeToUse;
                    var timingState = OrderTimingCalculator.CalculateOrderTimingState(
                        subOrderTimeToUse,
                        x.CurrentStatus,
                        x.CompleteAt);

                    return new GetOrderByIdSubOrderResponseDto
                    {
                        Id = x.Id,
                        OrderId = x.OrderId,
                        SubOrderNo = x.SubOrderNo,
                        LocationType = x.LocationType,
                        PickupLocation = GetCombinedPickupLocationTextFromSubItems(x.SubItems.Select(item => item.PickupLocation)),
                        CurrentStatus = x.CurrentStatus,
                        ProgressPercent = OrderApi.Services.Common.OrderProgressCalculator.CalculateSubOrderProgress(x.CurrentStatus),
                        TimeToUseMinutesLeft = timingState.TimeToUseMinutesLeft,
                        TimeToUseAlertLevel = timingState.TimeToUseAlertLevel,
                        IsLateNow = timingState.IsLateNow,
                        WasLate = timingState.WasLate,
                        LateAt = timingState.LateAt,
                        ConfirmAvailableAt = timingState.ConfirmAvailableAt,
                        ConfirmMinutesLeft = timingState.ConfirmMinutesLeft,
                        CanConfirmNow = timingState.CanConfirmNow
                    };
                })
                .ToList()
        };
    }

    private async Task<IReadOnlyCollection<OrderSubOrder>> GetVisibleSubOrdersForOrderDetailAsync(Order order)
    {
        if (await _accessPolicyService.IsScopeBypassedAsync() ||
            await _accessPolicyService.CanViewAllOrdersAsync())
        {
            return order.SubOrders;
        }

        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (!string.IsNullOrWhiteSpace(authUserKey) &&
            string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase))
        {
            return order.SubOrders;
        }

        var profile = await GetCurrentUserProfileAsync();
        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return order.SubOrders
                .Where(subOrder => OrderPermissionRules.IsWipLocationType(subOrder.LocationType))
                .ToList();
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            var visibleDropoffStations = await GetNormalizedVisibleDropoffStationsAsync();
            var canAccessOrderLine = visibleDropoffStations.Contains(order.DropoffStation) ||
                                     visibleDropoffStations.Contains(
                                         order.DropoffStation.Replace("LINE-", string.Empty)
                                             .Replace("LINE_", string.Empty)
                                             .Replace("LINE ", string.Empty));

            return canAccessOrderLine
                ? order.SubOrders
                    .Where(subOrder => OrderPermissionRules.IsWipLocationType(subOrder.LocationType))
                    .ToList()
                : [];
        }

        if (OrderPermissionRules.IsDepartmentWideOrderVisibilityOperator(profile))
        {
            var visibleLocationTypes = OrderPermissionRules
                .GetDepartmentWideLocationTypeAliases(AccessRoles.GetDepartmentName(profile))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            return order.SubOrders
                .Where(subOrder => visibleLocationTypes.Contains(NormalizeLocationTypeKey(subOrder.LocationType)))
                .ToList();
        }

        return order.SubOrders;
    }

    private static DateTime? GetEffectiveTimeToUse(Order order)
    {
        return order.TimeToUse ?? order.SummarySnapshot?.TimeToUse;
    }

    public async Task<GetOrderLotsResponseDto?> GetOrderLotsBySubOrderIdAsync(int subOrderId, int? orderItemId = null)
    {
        var subOrder = await _orderSubOrderService.GetSubOrderLotsByIdAsync(subOrderId, orderItemId);
        if (subOrder == null || (orderItemId.HasValue && subOrder.Items.Count == 0))
        {
            return null;
        }

        return new GetOrderLotsResponseDto
        {
            Items = subOrder.Items
        };
    }

    public async Task<GetOrderByIdResponseDto?> RefreshOrderPickupLocationsAsync(int id)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.SubItems)
            .Include(o => o.SearchSnapshot)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            return null;
        }

        if (!await CanViewOrderAsync(order))
        {
            return null;
        }

        return await GetOrderByIdAsync(id);
    }

    public async Task<ServiceResult<SearchPrepareLotsResponseDto>> SearchPrepareLotsAsync(SearchPrepareLotsDto dto)
    {
        var partNo = dto.PartNo?.Trim() ?? string.Empty;
        var workOrder = dto.WorkOrder?.Trim() ?? string.Empty;
        var locationType = string.IsNullOrWhiteSpace(dto.LocationType)
            ? "Warehouse"
            : dto.LocationType.Trim();

        if (string.IsNullOrWhiteSpace(partNo) ||
            string.IsNullOrWhiteSpace(workOrder) ||
            string.IsNullOrWhiteSpace(locationType))
        {
            return new ServiceResult<SearchPrepareLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "partNo, workOrder and locationType are required.");
        }

        var whResult = await _warehouseApiClient.SearchInventoryLotsAsync(
            new WarehouseInventoryLotsApiRequest
            {
                PartNo = partNo,
                WorkOrder = workOrder,
                LocationType = locationType
            });

        if (!whResult.IsSuccess || whResult.Data == null)
        {
            return new ServiceResult<SearchPrepareLotsResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: whResult.ErrorMessage ?? "Cannot search lots from Warehouse API.");
        }

        var lotRows = whResult.Data.Data ?? new List<WarehouseLotApiItem>();

        var response = new SearchPrepareLotsResponseDto
        {
            PartNo = partNo,
            WorkOrder = workOrder,
            Page = whResult.Data.Page,
            PageSize = whResult.Data.PageSize,
            Total = whResult.Data.Total,
            TotalPages = whResult.Data.TotalPages,
            Lots = lotRows
                .Where(x => string.IsNullOrWhiteSpace(x.GetPartNo()) ||
                            string.Equals(x.GetPartNo(), partNo, StringComparison.OrdinalIgnoreCase))
                .Select(x =>
                {
                    var location = x.Location?.Trim() ?? string.Empty;

                    return new PrepareLotOptionDto
                    {
                        LotNo = x.LotNo?.Trim() ?? string.Empty,
                        PartNo = x.GetPartNo() ?? string.Empty,
                        Description = string.IsNullOrWhiteSpace(x.Description) ? null : x.Description.Trim(),
                        Unit = string.IsNullOrWhiteSpace(x.Unit) ? null : x.Unit.Trim(),
                        TotalWeight = x.GetTotalWeight(),
                        Location = location,
                        Available = x.GetAvailableQty(),
                    };
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
                .ToList()
        };

        if (response.PageSize <= 0)
        {
            response.PageSize = response.Lots.Count;
        }

        if (response.Total <= 0)
        {
            response.Total = response.Lots.Count;
        }

        return new ServiceResult<SearchPrepareLotsResponseDto>(
            ServiceResultType.Success,
            response);
    }
}
