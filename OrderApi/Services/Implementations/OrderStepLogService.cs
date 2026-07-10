using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderStepLogService : IOrderStepLogService
{
    private readonly AppDbContext _context;

    public OrderStepLogService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PagedResultDto<OrderStepLogResponseDto>> GetOrderStepLogsByOrderIdAsync(int orderId, int page, int pageSize, string? search)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = _context.OrderStepLogs
            .Include(x => x.SubOrder)
            .Where(x => x.OrderId == orderId)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();

            if (DateOnly.TryParse(keyword, out var parsedDate))
            {
                var date = new DateTime(parsedDate.Year, parsedDate.Month, parsedDate.Day, 0, 0, 0, DateTimeKind.Utc);
                var nextDate = date.AddDays(1);
                query = query.Where(x => x.StepAt != null && x.StepAt >= date && x.StepAt < nextDate);
            }
            else
            {
                var pattern = $"%{keyword}%";
                query = query.Where(x =>
                    EF.Functions.ILike(x.StepName, pattern) ||
                    EF.Functions.ILike(x.ActionByAuthUserKey, pattern) ||
                    EF.Functions.ILike(x.ActionByName, pattern) ||
                    EF.Functions.ILike(x.ActionByRoleName, pattern) ||
                    EF.Functions.ILike(x.ActionByDepartmentName, pattern) ||
                    EF.Functions.ILike(x.DeliveryType, pattern) ||
                    EF.Functions.ILike(x.PickupLocation, pattern) ||
                    EF.Functions.ILike(x.DropoffLocation, pattern) ||
                    (x.SubOrder != null && EF.Functions.ILike(x.SubOrder.SubOrderNo, pattern)));
            }
        }

        query = query
            .OrderByDescending(x => x.StepAt)
            .ThenByDescending(x => x.Id);

        var total = await query.CountAsync();
        var data = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new OrderStepLogResponseDto
            {
                Id = x.Id,
                OrderId = x.OrderId,
                SubOrderId = x.SubOrderId,
                SubOrderNo = x.SubOrder != null ? x.SubOrder.SubOrderNo : null,
                StepName = x.StepName,
                ActionStatus = x.ActionStatus,
                ActionAt = x.StepAt,
                ActionByUserId = x.ActionByUserId,
                ActionByAuthUserKey = x.ActionByAuthUserKey,
                ActionByName = x.ActionByName,
                ActionByRoleName = x.ActionByRoleName,
                ActionByDepartmentName = x.ActionByDepartmentName,
                DeliveryType = string.IsNullOrWhiteSpace(x.DeliveryType) ? null : x.DeliveryType,
                PickupLocation = string.IsNullOrWhiteSpace(x.PickupLocation) ? null : x.PickupLocation,
                DropoffLocation = string.IsNullOrWhiteSpace(x.DropoffLocation) ? null : x.DropoffLocation,
                ArriveAt = x.ArriveAt,
                CancelReason = string.IsNullOrWhiteSpace(x.CancelReason) ? null : x.CancelReason,
                RejectReason = string.IsNullOrWhiteSpace(x.RejectReason) ? null : x.RejectReason,
                PartialReason = string.IsNullOrWhiteSpace(x.PartialReason) ? null : x.PartialReason
            })
            .ToListAsync();

        return new PagedResultDto<OrderStepLogResponseDto>
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = data
        };
    }
}
