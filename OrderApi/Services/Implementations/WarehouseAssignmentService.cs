using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class WarehouseAssignmentService : IWarehouseAssignmentService
{
    private readonly IWarehouseApiClient _warehouseApiClient;
    private readonly ILogger<WarehouseAssignmentService> _logger;

    public WarehouseAssignmentService(
        IWarehouseApiClient warehouseApiClient,
        ILogger<WarehouseAssignmentService> logger)
    {
        _warehouseApiClient = warehouseApiClient;
        _logger = logger;
    }

    public async Task<ServiceResult> AssignAsync(
        OrderSubOrder subOrder,
        SubmitSubOrderPreparingOutboxPayload payload,
        CancellationToken cancellationToken = default)
    {
        var commandsByMaterialRequestId = BuildCommands(subOrder, payload);
        if (commandsByMaterialRequestId.Count == 0)
        {
            return new ServiceResult(ServiceResultType.Success);
        }

        var assignImages = payload.Images
            .Where(x => !string.IsNullOrWhiteSpace(x.ContentBase64))
            .Select(x => new WarehouseMaterialRequestAssignImageApiItem
            {
                FileName = string.IsNullOrWhiteSpace(x.FileName) ? "image.jpg" : x.FileName.Trim(),
                ContentType = string.IsNullOrWhiteSpace(x.ContentType) ? "application/octet-stream" : x.ContentType.Trim(),
                Content = Convert.FromBase64String(x.ContentBase64)
            })
            .ToList();

        var assignOptions = BuildWarehouseAssignOptions(
            payload.Options,
            assignImages.Count > 0);

        var result = await _warehouseApiClient.AssignMaterialRequestAsync(
            new WarehouseMaterialRequestAssignApiRequest
            {
                Commands = commandsByMaterialRequestId.Values
                    .Select(command => new WarehouseMaterialRequestAssignCommandApiItem
                    {
                        MaterialRequestId = command.MaterialRequestId,
                        LinkOrderNo = command.LinkOrderNo,
                        Lots = command.Lots
                    })
                    .ToList(),
                Options = assignOptions
                },
            assignImages,
            payload.AuthorizationHeader,
            cancellationToken);

        if (!result.IsSuccess)
        {
            _logger.LogWarning(
                "Warehouse assignment failed for SubOrder {SubOrderId}. Error={ErrorMessage}",
                subOrder.Id,
                result.ErrorMessage);
        }

        return result.IsSuccess
            ? new ServiceResult(ServiceResultType.Success)
            : new ServiceResult(ServiceResultType.ValidationError, result.ErrorMessage);
    }

    private static Dictionary<int, WarehouseMaterialRequestAssignCommandApiItem> BuildCommands(
        OrderSubOrder subOrder,
        SubmitSubOrderPreparingOutboxPayload payload)
    {
        var subItemMap = subOrder.SubItems.ToDictionary(x => x.Id, x => x);
        var commands = new Dictionary<int, WarehouseMaterialRequestAssignCommandApiItem>();

        foreach (var requestItem in payload.Items)
        {
            if (!subItemMap.TryGetValue(requestItem.OrderSubItemId, out var subItem))
            {
                continue;
            }

            var materialRequestId = subItem.OrderItem?.MaterialRequestId;
            if (!materialRequestId.HasValue || materialRequestId.Value <= 0 || requestItem.QtyPrepare <= 0)
            {
                continue;
            }

            if (!commands.TryGetValue(materialRequestId.Value, out var command))
            {
                command = new WarehouseMaterialRequestAssignCommandApiItem
                {
                    MaterialRequestId = materialRequestId.Value,
                    LinkOrderNo = subOrder.Order?.OrderNo ?? string.Empty
                };
                commands[materialRequestId.Value] = command;
            }

            command.Lots.AddRange(requestItem.Lots
                .Where(lot => !string.IsNullOrWhiteSpace(lot.LotNo) && lot.Qty > 0)
                .Select(lot => new WarehouseMaterialRequestAssignLotApiItem
                {
                    LotNo = lot.LotNo.Trim(),
                    Quantity = lot.Qty
                }));
        }

        foreach (var command in commands.Values)
        {
            command.Lots = command.Lots
                .GroupBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
                .Select(g => new WarehouseMaterialRequestAssignLotApiItem
                {
                    LotNo = g.Key,
                    Quantity = g.Sum(x => x.Quantity)
                })
                .ToList();
        }

        return commands;
    }

    private static WarehouseMaterialRequestAssignOptionsApiRequest BuildWarehouseAssignOptions(
        SubmitSubOrderPreparingOptionsDto? requestedOptions,
        bool hasUploadedImages)
    {
        var safeOptions = requestedOptions ?? new SubmitSubOrderPreparingOptionsDto();

        return new WarehouseMaterialRequestAssignOptionsApiRequest
        {
            SkipGpsValidation = safeOptions.SkipGpsValidation,
            SkipPrintedValidation = safeOptions.SkipPrintedValidation,
            SkipWorkOrderValidation = safeOptions.SkipWorkOrderValidation,
            SkipLocationValidation = safeOptions.SkipLocationValidation,
            SkipLotDuplicateValidation = safeOptions.SkipLotDuplicateValidation,
            SkipReservedLotValidation = safeOptions.SkipReservedLotValidation,
            SkipManualLotValidation = safeOptions.SkipManualLotValidation,
            SkipUniquenIdValidation = safeOptions.SkipUniquenIdValidation,
            SkipUploadImagesValidation = safeOptions.SkipUploadImagesValidation && !hasUploadedImages
        };
    }
}
