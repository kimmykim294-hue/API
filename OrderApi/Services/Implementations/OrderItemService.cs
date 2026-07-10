using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderItemService : IOrderItemService
{
    private readonly AppDbContext _context;
    private readonly IAccessPolicyService _accessPolicyService;

    public OrderItemService(AppDbContext context, IAccessPolicyService accessPolicyService)
    {
        _context = context;
        _accessPolicyService = accessPolicyService;
    }

    public async Task<PagedResultDto<CreateOrderItemResponseDto>> GetOrderItemsAsync(int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = _context.OrderItems
            .AsNoTracking()
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .OrderByDescending(x => x.Id);

        var total = await query.CountAsync();
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var data = items
            .Select(x => new CreateOrderItemResponseDto
            {
                Id = x.Id,
                OrderId = x.OrderId,
                WorkOrderMaterialId = x.WorkOrderMaterialSnapshotId,
                MaterialRequestId = x.MaterialRequestId,
                MaterialNo = x.MaterialNo,
                MaterialDes = x.MaterialDes,
                Unit = x.Unit,
                LocationType = x.LocationType,
                PickupLocation = x.PickupLocation,
                DropoffStation = x.DropoffStation,
                DropoffStationCode = x.DropoffStationCode,
                Station = x.Station,
                QtyRequest = x.QtyRequest,
                QtyPrepare = x.QtyPrepare,
                BoxQty = x.BoxQty,
                QtyReceive = x.QtyReceive,
                ReservedLots = x.SubItems.Any(si => si.PrepareLots.Count > 0)
                    ? x.SubItems
                        .SelectMany(si => si.PrepareLots.Select(l => new
                        {
                            Lot = l,
                            si.PickupLocation
                        }))
                        .OrderBy(x => x.Lot.Id)
                        .Select(x => new OrderItemReservedLotResponseDto
                        {
                            LotNo = x.Lot.LotNo,
                            Qty = x.Lot.Qty,
                            Location = string.IsNullOrWhiteSpace(x.Lot.Location) ? null : x.Lot.Location,
                            PickupLocationName = string.IsNullOrWhiteSpace(x.PickupLocation) ? null : x.PickupLocation
                        })
                        .ToList()
                    : new List<OrderItemReservedLotResponseDto>(),
                Lots = x.SubItems.Any(si => si.PrepareLots.Count > 0)
                    ? x.SubItems
                        .SelectMany(si => si.PrepareLots)
                        .OrderBy(l => l.Id)
                        .Select(l => new OrderItemPrepareLotResponseDto
                        {
                            Id = l.Id,
                            LotNo = l.LotNo,
                            PartNo = l.PartNo,
                            Qty = l.Qty,
                            TotalWeight = l.TotalWeight,
                            Location = string.IsNullOrWhiteSpace(l.Location) ? null : l.Location,
                            Status = GetEffectiveLotStatus(l),
                            ShipmentId = string.IsNullOrWhiteSpace(l.ShipmentId) ? null : l.ShipmentId,
                            DeliveryBy = string.IsNullOrWhiteSpace(l.DeliveryBy) ? null : l.DeliveryBy,
                            ReceivedBy = string.IsNullOrWhiteSpace(l.ReceivedBy) ? null : l.ReceivedBy,
                            ReceivedAt = l.ReceivedAt,
                            RejectReason = string.IsNullOrWhiteSpace(l.RejectReason) ? null : l.RejectReason
                        })
                        .ToList()
                    : new List<OrderItemPrepareLotResponseDto>()
            })
            .ToList();

        return new PagedResultDto<CreateOrderItemResponseDto>
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = data
        };
    }

    public async Task<OrderItem?> GetOrderItemByIdAsync(int id)
    {
        return await _context.OrderItems.FindAsync(id);
    }

    public async Task<ServiceResult<CreateOrderItemResponseDto>> CreateOrderItemAsync(CreateOrderItemByOrderIdDto dto)
    {
        var order = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == dto.OrderId);

        if (order == null)
            return new ServiceResult<CreateOrderItemResponseDto>(ServiceResultType.ValidationError, ErrorMessage: "Order not found.");

        var locationTypeResult = await ResolveRequestedLocationTypeAsync(dto.LocationType);
        if (!string.IsNullOrWhiteSpace(locationTypeResult.ErrorMessage))
        {
            return new ServiceResult<CreateOrderItemResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: locationTypeResult.ErrorMessage);
        }

        var item = new OrderItem
        {
            OrderId = dto.OrderId,
            WorkOrderMaterialSnapshotId = 0,
            MaterialNo = dto.MaterialNo.Trim(),
            MaterialDes = dto.MaterialDes.Trim(),
            Unit = dto.Unit.Trim(),
            LoadType = string.IsNullOrWhiteSpace(dto.LoadType) ? null : dto.LoadType.Trim(),
            LocationType = locationTypeResult.LocationType,
            IdDropoffStation = order.IdDropoffStation,
            DropoffStation = NormalizeDropoffStationKey(order.DropoffStation),
            DropoffStationCode = order.DropoffStationCode,
            Station = order.Station,
            QtyRequest = dto.QtyRequest
        };

        _context.OrderItems.Add(item);
        await _context.SaveChangesAsync();

        var response = new CreateOrderItemResponseDto
        {
            Id = item.Id,
            OrderId = item.OrderId,
            WorkOrderMaterialId = item.WorkOrderMaterialSnapshotId,
            MaterialRequestId = item.MaterialRequestId,
            MaterialNo = item.MaterialNo,
            MaterialDes = item.MaterialDes,
            Unit = item.Unit,
            LoadType = item.LoadType,
            LocationType = item.LocationType,
            PickupLocation = item.PickupLocation,
            IdDropoffStation = item.IdDropoffStation,
            DropoffStation = item.DropoffStation,
            DropoffStationCode = item.DropoffStationCode,
            Station = item.Station,
            QtyRequest = item.QtyRequest,
            QtyPrepare = item.QtyPrepare,
            BoxQty = item.BoxQty,
            QtyReceive = item.QtyReceive
        };

        return new ServiceResult<CreateOrderItemResponseDto>(ServiceResultType.Success, response);
    }

    public async Task<ServiceResult> UpdateOrderItemAsync(int id, CreateOrderItemByOrderIdDto dto)
    {
        var item = await _context.OrderItems.FindAsync(id);
        if (item == null)
            return new ServiceResult(ServiceResultType.NotFound);

        var order = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Id == dto.OrderId);

        if (order == null)
            return new ServiceResult(ServiceResultType.ValidationError, "Order not found.");

        item.OrderId = dto.OrderId;
        item.WorkOrderMaterialSnapshotId = 0;
        item.MaterialNo = dto.MaterialNo.Trim();
        item.MaterialDes = dto.MaterialDes.Trim();
        item.Unit = dto.Unit.Trim();
        var locationTypeResult = await ResolveRequestedLocationTypeAsync(dto.LocationType);
        if (!string.IsNullOrWhiteSpace(locationTypeResult.ErrorMessage))
        {
            return new ServiceResult(ServiceResultType.ValidationError, locationTypeResult.ErrorMessage);
        }

        item.LoadType = string.IsNullOrWhiteSpace(dto.LoadType) ? null : dto.LoadType.Trim();
        item.LocationType = locationTypeResult.LocationType;
        item.IdDropoffStation = order.IdDropoffStation;
        item.DropoffStation = NormalizeDropoffStationKey(order.DropoffStation);
        item.DropoffStationCode = order.DropoffStationCode;
        item.Station = order.Station;
        item.QtyRequest = dto.QtyRequest;

        await _context.SaveChangesAsync();
        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<ServiceResult> DeleteOrderItemAsync(int id)
    {
        var item = await _context.OrderItems.FindAsync(id);
        if (item == null)
            return new ServiceResult(ServiceResultType.NotFound);

        _context.OrderItems.Remove(item);
        await _context.SaveChangesAsync();
        return new ServiceResult(ServiceResultType.Success);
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

    private static string NormalizeDropoffStationKey(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToUpperInvariant();
    }

    private async Task<OrderItemLocationTypeResult> ResolveRequestedLocationTypeAsync(string? requestedLocationType)
    {
        var locationType = NormalizeWhLocationType(requestedLocationType);
        if (string.IsNullOrWhiteSpace(locationType))
        {
            return new OrderItemLocationTypeResult(null, "LocationType is required.", null);
        }

        var accessibleLocationTypes = await _accessPolicyService.GetOrderCreationLocationTypesAsync();
        var accessibleLocationTypeSet = accessibleLocationTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(NormalizeLocationPermissionKey)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!accessibleLocationTypeSet.Contains(NormalizeLocationPermissionKey(locationType)))
        {
            return new OrderItemLocationTypeResult(
                null,
                $"You do not have permission to create order item from location type '{locationType}'.",
                new ServiceResult<CreateOrderItemResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"You do not have permission to create order item from location type '{locationType}'."));
        }

        return new OrderItemLocationTypeResult(locationType, null, null);
    }

    private static string NormalizeWhLocationType(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : LocationTypeMapper.ToOmsLocationType(value);
    }

    private static string NormalizeLocationPermissionKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private sealed record OrderItemLocationTypeResult(
        string? LocationType,
        string? ErrorMessage,
        ServiceResult<CreateOrderItemResponseDto>? Result);

}
