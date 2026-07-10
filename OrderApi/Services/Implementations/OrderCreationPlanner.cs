using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

internal static class OrderCreationPlanner
{
    internal static ServiceResult<OrderCreationPlan> Build(IReadOnlyCollection<CreateOrderItemDto>? items)
    {
        if (items == null || items.Count == 0)
        {
            return new ServiceResult<OrderCreationPlan>(
                ServiceResultType.ValidationError,
                ErrorMessage: "At least one item is required.");
        }

        var plannedItems = new List<OrderCreationPlanItem>();
        var stockRows = new List<RequestedOrderStockRow>();

        foreach (var item in items)
        {
            var materialNo = item.MaterialNo.Trim();
            var requestedRowsResult = BuildRequestedOrderStockRows(item, materialNo);
            if (!requestedRowsResult.IsSuccess)
            {
                return new ServiceResult<OrderCreationPlan>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: requestedRowsResult.ErrorMessage);
            }

            var requestedRows = requestedRowsResult.Data!;
            plannedItems.Add(new OrderCreationPlanItem(item, requestedRows));
            stockRows.AddRange(requestedRows);
        }

        return new ServiceResult<OrderCreationPlan>(
            ServiceResultType.Success,
            new OrderCreationPlan(plannedItems, stockRows));
    }

    internal static List<RequestedOrderStockRow> GetRequestedOrderItemAllocations(
        CreateOrderItemDto item,
        string materialNo)
    {
        var normalizedMaterialNo = string.IsNullOrWhiteSpace(materialNo)
            ? item.MaterialNo.Trim()
            : materialNo.Trim();

        if (item.Allocations is not { Count: > 0 })
        {
            return [];
        }

        return item.Allocations
            .Select(x => new RequestedOrderStockRow(
                normalizedMaterialNo,
                NormalizeSubOrderLocationType(x.LocationType),
                x.QtyRequest))
            .ToList();
    }

    internal static string? ResolvePrimaryLocationType(CreateOrderItemDto item)
    {
        var firstLocationType = item.Allocations.FirstOrDefault()?.LocationType;
        return string.IsNullOrWhiteSpace(firstLocationType)
            ? null
            : LocationTypeMapper.ToOmsLocationType(firstLocationType);
    }

    private static string NormalizeLocationPermissionKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private static string BuildPartLocationTypeKey(string? partNo, string? locationType)
    {
        return $"{(partNo ?? string.Empty).Trim().ToUpperInvariant()}|{NormalizeSubOrderLocationType(locationType)}";
    }

    private static ServiceResult<List<RequestedOrderStockRow>> BuildRequestedOrderStockRows(
        CreateOrderItemDto item,
        string materialNo)
    {
        var rows = GetRequestedOrderItemAllocations(item, materialNo);
        if (rows.Count == 0)
        {
            return new ServiceResult<List<RequestedOrderStockRow>>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Material {materialNo} allocations is required.");
        }

        var invalidLocation = rows.FirstOrDefault(x =>
            string.IsNullOrWhiteSpace(x.LocationType) ||
            string.Equals(x.LocationType, LocationTypeMapper.Unknown, StringComparison.OrdinalIgnoreCase));
        if (invalidLocation != null)
        {
            return new ServiceResult<List<RequestedOrderStockRow>>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Material {materialNo} allocation LocationType is required.");
        }

        var invalidQty = rows.FirstOrDefault(x => x.QtyRequest <= 0);
        if (invalidQty != null)
        {
            return new ServiceResult<List<RequestedOrderStockRow>>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Material {materialNo} allocation quantity must be greater than 0.");
        }

        var totalQty = rows.Sum(x => x.QtyRequest);
        if (totalQty != item.QtyRequest)
        {
            return new ServiceResult<List<RequestedOrderStockRow>>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Material {materialNo} allocation total must equal QtyRequest. QtyRequest {item.QtyRequest}, allocation total {totalQty}.");
        }

        return new ServiceResult<List<RequestedOrderStockRow>>(
            ServiceResultType.Success,
            rows
                .GroupBy(x => BuildPartLocationTypeKey(x.PartNo, x.LocationType), StringComparer.OrdinalIgnoreCase)
                .Select(g => new RequestedOrderStockRow(
                    g.First().PartNo,
                    g.First().LocationType,
                    g.Sum(x => x.QtyRequest)))
                .OrderBy(x => x.PartNo, StringComparer.OrdinalIgnoreCase)
                .ThenBy(x => x.LocationType, StringComparer.OrdinalIgnoreCase)
                .ToList());
    }

    private static string NormalizeSubOrderLocationType(string? value)
    {
        return LocationTypeMapper.ToOmsLocationType(value);
    }
}

internal sealed class OrderCreationPlan
{
    public OrderCreationPlan(
        IReadOnlyList<OrderCreationPlanItem> items,
        IReadOnlyList<RequestedOrderStockRow> stockRows)
    {
        Items = items;
        StockRows = stockRows;
    }

    public IReadOnlyList<OrderCreationPlanItem> Items { get; }

    public IReadOnlyList<RequestedOrderStockRow> StockRows { get; }
}

internal sealed class OrderCreationPlanItem
{
    public OrderCreationPlanItem(CreateOrderItemDto sourceItem, IReadOnlyList<RequestedOrderStockRow> requestedRows)
    {
        SourceItem = sourceItem;
        RequestedRows = requestedRows;
    }

    public CreateOrderItemDto SourceItem { get; }

    public IReadOnlyList<RequestedOrderStockRow> RequestedRows { get; }

    public OrderItem? OrderItem { get; set; }
}

internal sealed record RequestedOrderStockRow(
    string PartNo,
    string LocationType,
    decimal QtyRequest);
