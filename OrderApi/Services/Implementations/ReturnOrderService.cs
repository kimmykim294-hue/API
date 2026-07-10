using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class ReturnOrderService : IReturnOrderService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };
    private const int MaxConcurrentLotStatusChanges = 4;
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private static readonly string[] ActiveReturnStatuses =
    {
        ReturnOrderStatus.Pending,
        ReturnOrderStatus.Confirmed,
        ReturnOrderStatus.Intransit,
        ReturnOrderStatus.Takeout,
        ReturnOrderStatus.Arrived,
        ReturnOrderStatus.Received,
        ReturnOrderStatus.Cancelled
    };
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IWarehouseApiClient _warehouseApiClient;

    public ReturnOrderService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IWarehouseApiClient warehouseApiClient)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _warehouseApiClient = warehouseApiClient;
    }

    public async Task<ServiceResult<ReturnOrderResponseDto>> CreateReturnOrderAsync(
        CreateReturnOrderDto dto,
        IReadOnlyCollection<IFormFile> images)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: currentUser.ErrorMessage);
        }

        if (!AccessRoles.IsSupervisor(currentUser.Data!.RoleName) &&
            !AccessRoles.IsAdmin(currentUser.Data!.RoleName))
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Only Supervisor or Admin role can create return orders.");
        }

        var lotNos = dto.LotNos
            .Select(NormalizeLotNo)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (lotNos.Count == 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "At least one LotNo is required.");
        }

        var lots = await _context.OrderSubItemPrepareLots
            .AsSplitQuery()
            .Include(x => x.OrderSubItem!)
                .ThenInclude(x => x.OrderItem!)
                    .ThenInclude(x => x.Order)
            .Where(x => lotNos.Contains(x.LotNo))
            .ToListAsync();

        var foundLotNos = lots
            .Select(x => NormalizeLotNo(x.LotNo))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missingLotNos = lotNos
            .Where(x => !foundLotNos.Contains(x))
            .ToList();

        if (missingLotNos.Count > 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"LotNo not found: {string.Join(", ", missingLotNos)}.");
        }

        var lotsByLotNo = lots
            .GroupBy(x => NormalizeLotNo(x.LotNo), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.ToList(), StringComparer.OrdinalIgnoreCase);

        var returnableLots = new List<OrderSubItemPrepareLot>();
        var notCompleteLots = new List<string>();
        var nonWipPickupLots = new List<string>();

        foreach (var lotNo in lotNos)
        {
            var matchedLots = lotsByLotNo[lotNo];
            var deliveredLots = matchedLots
                .Where(x => PrepareLotStatus.IsDelivered(x.Status))
                .ToList();

            if (deliveredLots.Count == 0)
            {
                notCompleteLots.Add(lotNo);
                continue;
            }

            var wipPickupLots = deliveredLots
                .Where(x => IsWipPickupLocation(x.PickupLocation))
                .ToList();

            if (wipPickupLots.Count == 0)
            {
                nonWipPickupLots.Add(lotNo);
                continue;
            }

            if (wipPickupLots.Count > 1)
            {
                return new ServiceResult<ReturnOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: $"LotNo '{lotNo}' matched more than one DELIVERED WIP pickup lot. Please use a unique lot.");
            }

            returnableLots.Add(wipPickupLots[0]);
        }

        if (notCompleteLots.Count > 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Only DELIVERED lots can be returned. Invalid LotNo: {string.Join(", ", notCompleteLots)}.");
        }

        if (nonWipPickupLots.Count > 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Only lots with PickupLocation WIP can be returned. Invalid LotNo: {string.Join(", ", nonWipPickupLots)}.");
        }

        var originalPrepareLotIds = returnableLots.Select(x => x.Id).ToList();
        var activeReturnStatuses = new[]
        {
            ReturnOrderStatus.Pending,
            ReturnOrderStatus.Confirmed,
            ReturnOrderStatus.Intransit,
            ReturnOrderStatus.Takeout,
            ReturnOrderStatus.Arrived
        };

        var alreadyActiveLots = await _context.ReturnOrderLots
            .AsNoTracking()
            .Include(x => x.ReturnOrder)
            .Where(x => originalPrepareLotIds.Contains(x.OriginalPrepareLotId))
            .Where(x => x.ReturnOrder != null &&
                        x.ReturnOrder.ExternalSyncStatus != ReturnExternalSyncStatus.Failed &&
                        activeReturnStatuses.Contains(x.ReturnOrder.CurrentStatus))
            .Select(x => x.LotNo)
            .Distinct()
            .ToListAsync();

        if (alreadyActiveLots.Count > 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"LotNo already has an active return request: {string.Join(", ", alreadyActiveLots)}.");
        }

        var authenticatedUser = currentUser.Data!;
        var now = DateTime.UtcNow;
        var pickupReturn = dto.PickupReturn.Trim();
        var dropoffReturn = dto.DropoffReturn.Trim();
        var initialAssignPayload = await BuildReturnAssignRetryPayloadAsync(
            commands: [],
            images,
            dto.Options);
        var returnOrder = new ReturnOrder
        {
            ReturnNo = await GetNextReturnNoAsync(),
            PickupReturn = pickupReturn,
            DropoffReturnId = dto.DropoffReturnId,
            DropoffReturn = dropoffReturn,
            TimeToUseReturn = NormalizeToUtc(dto.TimeToUseReturn),
            ReasonReturn = string.IsNullOrWhiteSpace(dto.ReasonReturn) ? null : dto.ReasonReturn.Trim(),
            CurrentStatus = ReturnOrderStatus.Pending,
            ExternalSyncStatus = ReturnExternalSyncStatus.Processing,
            ExternalSyncStep = ReturnExternalSyncStep.CreateReturn,
            ExternalSyncAttemptCount = 1,
            ExternalSyncLastAttemptAt = now,
            ExternalAssignPayloadJson = JsonSerializer.Serialize(initialAssignPayload, JsonOptions),
            CreatedReturnById = authenticatedUser.UserId,
            CreatedReturnByAuthUserKey = authenticatedUser.AuthUserKey,
            CreatedReturnByName = authenticatedUser.UserName,
            CreatedReturnAt = now,
            UpdatedAt = now,
            Lots = returnableLots
                .OrderBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
                .Select(x => new ReturnOrderLot
                {
                    OriginalPrepareLotId = x.Id,
                    LotNo = NormalizeLotNo(x.LotNo),
                    CreatedAt = now
                })
                .ToList()
        };

        _context.ReturnOrders.Add(returnOrder);
        await _context.SaveChangesAsync();

        var warehouseMaterialRequestResult = await CreateWarehouseMaterialRequestAsync(
            returnableLots,
            dto.DropoffReturnId,
            dropoffReturn,
            returnOrder.ReturnNo);
        if (!warehouseMaterialRequestResult.IsSuccess || warehouseMaterialRequestResult.Data == null)
        {
            await MarkReturnExternalSyncFailedAsync(
                returnOrder,
                ReturnExternalSyncStep.MaterialRequest,
                warehouseMaterialRequestResult.ErrorMessage ?? "Cannot create material request in Warehouse API.");

            return new ServiceResult<ReturnOrderResponseDto>(
                warehouseMaterialRequestResult.Type,
                ErrorMessage: warehouseMaterialRequestResult.ErrorMessage);
        }

        await MarkReturnExternalSyncStepAsync(returnOrder, ReturnExternalSyncStep.MaterialRequest);
        await SaveReturnAssignRetryPayloadAsync(returnOrder, warehouseMaterialRequestResult.Data.Commands, initialAssignPayload);

        var reasonReturn = dto.ReasonReturn?.Trim() ?? string.Empty;
        var lotStatusResult = await ChangeWarehouseLotStatusesAsync(returnableLots, reasonReturn);
        if (!lotStatusResult.IsSuccess)
        {
            await MarkReturnExternalSyncFailedAsync(
                returnOrder,
                ReturnExternalSyncStep.ChangeStatus,
                lotStatusResult.ErrorMessage ?? "Cannot change lot status in Warehouse API.");

            return new ServiceResult<ReturnOrderResponseDto>(
                lotStatusResult.Type,
                ErrorMessage: lotStatusResult.ErrorMessage);
        }

        await MarkReturnExternalSyncStepAsync(returnOrder, ReturnExternalSyncStep.ChangeStatus);

        var assignResult = await AssignWarehouseMaterialRequestAsync(
            warehouseMaterialRequestResult.Data,
            images,
            dto.Options,
            returnOrder.ReturnNo);
        if (!assignResult.IsSuccess)
        {
            await MarkReturnExternalSyncFailedAsync(
                returnOrder,
                ReturnExternalSyncStep.Assign,
                assignResult.ErrorMessage ?? "Cannot assign material request in Warehouse API.");

            return new ServiceResult<ReturnOrderResponseDto>(
                assignResult.Type,
                ErrorMessage: assignResult.ErrorMessage);
        }

        returnOrder.ExternalSyncStatus = ReturnExternalSyncStatus.Succeeded;
        returnOrder.ExternalSyncStep = ReturnExternalSyncStep.Completed;
        returnOrder.ExternalSyncError = null;
        returnOrder.WarehouseAssignedAt = DateTime.UtcNow;
        returnOrder.UpdatedAt = returnOrder.WarehouseAssignedAt.Value;
        await _context.SaveChangesAsync();

        var response = MapReturnOrder(returnOrder, returnableLots);
        return new ServiceResult<ReturnOrderResponseDto>(ServiceResultType.Success, response);
    }

    public async Task<ServiceResult<ReturnOrderResponseDto>> RetryReturnExternalSyncAsync(int id)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: currentUser.ErrorMessage);
        }

        if (!AccessRoles.IsSupervisor(currentUser.Data!.RoleName) &&
            !AccessRoles.IsAdmin(currentUser.Data!.RoleName))
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Only Supervisor or Admin role can retry return external sync.");
        }

        var returnOrder = await _context.ReturnOrders
            .AsSplitQuery()
            .Include(x => x.Lots)
                .ThenInclude(x => x.OriginalPrepareLot)
                    .ThenInclude(x => x!.OrderSubItem!)
                        .ThenInclude(x => x.OrderItem!)
                            .ThenInclude(x => x.Order)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (returnOrder == null)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"Return order id '{id}' not found.");
        }

        if (!string.Equals(returnOrder.ExternalSyncStatus, ReturnExternalSyncStatus.Failed, StringComparison.OrdinalIgnoreCase))
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Only failed return external sync can be retried.");
        }

        var originalLots = returnOrder.Lots
            .Select(x => x.OriginalPrepareLot)
            .Where(x => x != null)
            .Cast<OrderSubItemPrepareLot>()
            .ToList();

        if (originalLots.Count == 0)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Return order lots are required for retry.");
        }

        returnOrder.ExternalSyncStatus = ReturnExternalSyncStatus.Processing;
        returnOrder.ExternalSyncError = null;
        returnOrder.ExternalSyncAttemptCount += 1;
        returnOrder.ExternalSyncLastAttemptAt = DateTime.UtcNow;
        returnOrder.UpdatedAt = returnOrder.ExternalSyncLastAttemptAt.Value;
        await _context.SaveChangesAsync();

        var retryFromStep = returnOrder.ExternalSyncStep;
        var assignPayload = DeserializeReturnAssignRetryPayload(returnOrder.ExternalAssignPayloadJson);

        if (ShouldRetryMaterialRequest(retryFromStep) ||
            (assignPayload?.Commands.Count ?? 0) == 0)
        {
            if (returnOrder.DropoffReturnId <= 0)
            {
                await MarkReturnExternalSyncFailedAsync(
                    returnOrder,
                    ReturnExternalSyncStep.MaterialRequest,
                    "DropoffReturnId is required to retry material request.");

                return new ServiceResult<ReturnOrderResponseDto>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "DropoffReturnId is required to retry material request.");
            }

            var materialRequestResult = await CreateWarehouseMaterialRequestAsync(
                originalLots,
                returnOrder.DropoffReturnId,
                returnOrder.DropoffReturn,
                returnOrder.ReturnNo);

            if (!materialRequestResult.IsSuccess || materialRequestResult.Data == null)
            {
                await MarkReturnExternalSyncFailedAsync(
                    returnOrder,
                    ReturnExternalSyncStep.MaterialRequest,
                    materialRequestResult.ErrorMessage ?? "Cannot create material request in Warehouse API.");

                return new ServiceResult<ReturnOrderResponseDto>(
                    materialRequestResult.Type,
                    ErrorMessage: materialRequestResult.ErrorMessage);
            }

            assignPayload ??= new ReturnAssignRetryPayload();
            await SaveReturnAssignRetryPayloadAsync(returnOrder, materialRequestResult.Data.Commands, assignPayload);
            await MarkReturnExternalSyncStepAsync(returnOrder, ReturnExternalSyncStep.MaterialRequest);
        }

        if (ShouldRetryChangeStatus(retryFromStep))
        {
            var lotStatusResult = await ChangeWarehouseLotStatusesAsync(originalLots, returnOrder.ReasonReturn ?? string.Empty);
            if (!lotStatusResult.IsSuccess)
            {
                await MarkReturnExternalSyncFailedAsync(
                    returnOrder,
                    ReturnExternalSyncStep.ChangeStatus,
                    lotStatusResult.ErrorMessage ?? "Cannot change lot status in Warehouse API.");

                return new ServiceResult<ReturnOrderResponseDto>(
                    lotStatusResult.Type,
                    ErrorMessage: lotStatusResult.ErrorMessage);
            }

            await MarkReturnExternalSyncStepAsync(returnOrder, ReturnExternalSyncStep.ChangeStatus);
        }

        assignPayload = DeserializeReturnAssignRetryPayload(returnOrder.ExternalAssignPayloadJson);
        var assignResult = await AssignWarehouseMaterialRequestAsync(assignPayload, returnOrder.ReturnNo);
        if (!assignResult.IsSuccess)
        {
            await MarkReturnExternalSyncFailedAsync(
                returnOrder,
                ReturnExternalSyncStep.Assign,
                assignResult.ErrorMessage ?? "Cannot assign material request in Warehouse API.");

            return new ServiceResult<ReturnOrderResponseDto>(
                assignResult.Type,
                ErrorMessage: assignResult.ErrorMessage);
        }

        returnOrder.ExternalSyncStatus = ReturnExternalSyncStatus.Succeeded;
        returnOrder.ExternalSyncStep = ReturnExternalSyncStep.Completed;
        returnOrder.ExternalSyncError = null;
        returnOrder.WarehouseAssignedAt = DateTime.UtcNow;
        returnOrder.UpdatedAt = returnOrder.WarehouseAssignedAt.Value;
        await _context.SaveChangesAsync();

        return new ServiceResult<ReturnOrderResponseDto>(
            ServiceResultType.Success,
            MapReturnOrder(returnOrder, originalLots));
    }

    private async Task<ServiceResult<ReturnWarehouseMaterialRequestOutcome>> CreateWarehouseMaterialRequestAsync(
        IReadOnlyCollection<OrderSubItemPrepareLot> returnableLots,
        int dropoffReturnId,
        string dropoffReturn,
        string returnNo)
    {
        var requestGroups = returnableLots
            .GroupBy(BuildWarehouseRequestGroupKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ReturnWarehouseMaterialRequestGroup(
                WorkOrderNo: group.First().OrderSubItem?.OrderItem?.Order?.WONo ?? string.Empty,
                PartNo: group.First().PartNo.Trim(),
                Quantity: group.Sum(x => x.Qty),
                Lots: group
                    .OrderBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .OrderBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.PartNo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var requestItems = requestGroups
            .Select(group => new WarehouseMaterialRequestApiItem
            {
                WorkOrderNo = group.WorkOrderNo,
                PartNo = group.PartNo,
                Quantity = group.Quantity,
                ReserveLocationId = dropoffReturnId,
                ReserveLocation = dropoffReturn
            })
            .ToList();

        var materialRequestResult = await _warehouseApiClient.CreateMaterialRequestAsync(
            new WarehouseMaterialRequestsApiRequest
            {
                Items = requestItems
            },
            _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);

        if (!materialRequestResult.IsSuccess || materialRequestResult.Data == null)
        {
            return new ServiceResult<ReturnWarehouseMaterialRequestOutcome>(
                ServiceResultType.ValidationError,
                ErrorMessage: materialRequestResult.ErrorMessage ?? "Cannot create material request in Warehouse API.");
        }

        var materialRequestRows = materialRequestResult.Data.Requests ?? [];
        if (materialRequestRows.Count != requestItems.Count)
        {
            return new ServiceResult<ReturnWarehouseMaterialRequestOutcome>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Warehouse API returned an unexpected material request count.");
        }

        var assignmentCommands = new List<WarehouseMaterialRequestAssignCommandApiItem>();
        for (var index = 0; index < requestItems.Count; index++)
        {
            if (materialRequestRows[index].RequestQty != requestItems[index].Quantity)
            {
                return new ServiceResult<ReturnWarehouseMaterialRequestOutcome>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: "Warehouse API returned material requests in an unexpected order.");
            }

            assignmentCommands.Add(new WarehouseMaterialRequestAssignCommandApiItem
            {
                MaterialRequestId = materialRequestRows[index].Id,
                LinkOrderNo = returnNo,
                Lots = requestGroups[index].Lots
                    .GroupBy(x => NormalizeLotNo(x.LotNo), StringComparer.OrdinalIgnoreCase)
                    .Select(group => new WarehouseMaterialRequestAssignLotApiItem
                    {
                        LotNo = group.Key,
                        Quantity = group.Sum(x => x.Qty)
                    })
                    .ToList()
            });
        }

        return new ServiceResult<ReturnWarehouseMaterialRequestOutcome>(
            ServiceResultType.Success,
            new ReturnWarehouseMaterialRequestOutcome(assignmentCommands));
    }

    private async Task<ServiceResult> ChangeWarehouseLotStatusesAsync(
        IReadOnlyCollection<OrderSubItemPrepareLot> returnableLots,
        string reasonReturn)
    {
        if (!ReturnLotChangeStatusReason.TryGetNewStatus(reasonReturn, out var newStatus, out _))
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "ReasonReturn must be one of QAHold, Scrap, or Rejected.");
        }

        var cancellationToken = _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None;
        var orderedLots = returnableLots
            .OrderBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var errors = new string?[orderedLots.Count];
        using var semaphore = new SemaphoreSlim(MaxConcurrentLotStatusChanges, MaxConcurrentLotStatusChanges);

        var tasks = orderedLots.Select(async (lot, index) =>
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                var result = await _warehouseApiClient.ChangeLotStatusAsync(
                    new WarehouseLotChangeStatusApiRequest
                    {
                        LotNo = lot.LotNo,
                        NewStatus = newStatus
                    },
                    cancellationToken);

                if (!result.IsSuccess || result.Data == null)
                {
                    errors[index] = result.ErrorMessage ?? $"Cannot change status for lot '{lot.LotNo}' in Warehouse API.";
                }
            }
            finally
            {
                semaphore.Release();
            }
        }).ToList();

        await Task.WhenAll(tasks);

        var firstError = errors.FirstOrDefault(error => !string.IsNullOrWhiteSpace(error));
        if (!string.IsNullOrWhiteSpace(firstError))
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                firstError);
        }

        return new ServiceResult(ServiceResultType.Success);
    }

    private async Task<ServiceResult> AssignWarehouseMaterialRequestAsync(
        ReturnWarehouseMaterialRequestOutcome materialRequestOutcome,
        IReadOnlyCollection<IFormFile> images,
        SubmitSubOrderPreparingOptionsDto? options,
        string returnNo)
    {
        var payload = await BuildReturnAssignRetryPayloadAsync(materialRequestOutcome.Commands, images, options);
        return await AssignWarehouseMaterialRequestAsync(payload, returnNo);
    }

    private async Task<ServiceResult> AssignWarehouseMaterialRequestAsync(
        ReturnAssignRetryPayload? payload,
        string returnNo)
    {
        if (payload == null || payload.Commands.Count == 0)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "Warehouse assignment commands are required.");
        }

        var assignImages = BuildWarehouseAssignImages(payload.Images);
        if (assignImages.Count == 0)
        {
            return new ServiceResult(ServiceResultType.ValidationError, "images is required.");
        }

        var authorizationHeader = _httpContextAccessor.HttpContext?.Request.Headers.Authorization.ToString();
        var result = await _warehouseApiClient.AssignMaterialRequestAsync(
            new WarehouseMaterialRequestAssignApiRequest
            {
                Commands = payload.Commands
                    .Select(command => new WarehouseMaterialRequestAssignCommandApiItem
                    {
                        MaterialRequestId = command.MaterialRequestId,
                        LinkOrderNo = string.IsNullOrWhiteSpace(command.LinkOrderNo) ? returnNo : command.LinkOrderNo,
                        Lots = command.Lots
                    })
                    .ToList(),
                Options = payload.Options
            },
            assignImages,
            authorizationHeader,
            _httpContextAccessor.HttpContext?.RequestAborted ?? CancellationToken.None);

        return result.IsSuccess
            ? new ServiceResult(ServiceResultType.Success)
            : new ServiceResult(ServiceResultType.ValidationError, result.ErrorMessage ?? "Cannot assign material request in Warehouse API.");
    }

    private async Task SaveReturnAssignRetryPayloadAsync(
        ReturnOrder returnOrder,
        List<WarehouseMaterialRequestAssignCommandApiItem> commands,
        ReturnAssignRetryPayload existingPayload)
    {
        existingPayload.Commands = commands;
        returnOrder.ExternalAssignPayloadJson = JsonSerializer.Serialize(existingPayload, JsonOptions);
        returnOrder.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
    }

    private static async Task<ReturnAssignRetryPayload> BuildReturnAssignRetryPayloadAsync(
        List<WarehouseMaterialRequestAssignCommandApiItem> commands,
        IReadOnlyCollection<IFormFile> images,
        SubmitSubOrderPreparingOptionsDto? options)
    {
        var assignImages = await BuildWarehouseAssignImagesAsync(images);

        return new ReturnAssignRetryPayload
        {
            Commands = commands,
            Images = assignImages
                .Select(x => new ReturnAssignRetryImagePayload
                {
                    FileName = x.FileName,
                    ContentType = x.ContentType,
                    ContentBase64 = Convert.ToBase64String(x.Content)
                })
                .ToList(),
            Options = BuildWarehouseAssignOptions(options)
        };
    }

    private static ReturnAssignRetryPayload? DeserializeReturnAssignRetryPayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ReturnAssignRetryPayload>(payloadJson, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static WarehouseMaterialRequestAssignOptionsApiRequest BuildWarehouseAssignOptions(
        SubmitSubOrderPreparingOptionsDto? options)
    {
        return new WarehouseMaterialRequestAssignOptionsApiRequest
        {
            SkipGpsValidation = options?.SkipGpsValidation ?? false,
            SkipPrintedValidation = options?.SkipPrintedValidation ?? false,
            SkipWorkOrderValidation = options?.SkipWorkOrderValidation ?? false,
            SkipLocationValidation = options?.SkipLocationValidation ?? false,
            SkipLotDuplicateValidation = options?.SkipLotDuplicateValidation ?? false,
            SkipReservedLotValidation = options?.SkipReservedLotValidation ?? false,
            SkipManualLotValidation = options?.SkipManualLotValidation ?? false,
            SkipUniquenIdValidation = options?.SkipUniquenIdValidation ?? false,
            SkipUploadImagesValidation = false
        };
    }

    private static async Task<IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem>> BuildWarehouseAssignImagesAsync(
        IReadOnlyCollection<IFormFile> images)
    {
        var result = new List<WarehouseMaterialRequestAssignImageApiItem>();
        foreach (var image in images.Where(x => x.Length > 0))
        {
            await using var stream = image.OpenReadStream();
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory);
            result.Add(new WarehouseMaterialRequestAssignImageApiItem
            {
                FileName = string.IsNullOrWhiteSpace(image.FileName) ? "image.jpg" : image.FileName,
                ContentType = string.IsNullOrWhiteSpace(image.ContentType) ? "application/octet-stream" : image.ContentType,
                Content = memory.ToArray()
            });
        }

        return result;
    }

    private static IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem> BuildWarehouseAssignImages(
        IReadOnlyCollection<ReturnAssignRetryImagePayload> images)
    {
        return images
            .Where(x => !string.IsNullOrWhiteSpace(x.ContentBase64))
            .Select(x => new WarehouseMaterialRequestAssignImageApiItem
            {
                FileName = string.IsNullOrWhiteSpace(x.FileName) ? "image.jpg" : x.FileName,
                ContentType = string.IsNullOrWhiteSpace(x.ContentType) ? "application/octet-stream" : x.ContentType,
                Content = Convert.FromBase64String(x.ContentBase64)
            })
            .ToList();
    }

    private async Task MarkReturnExternalSyncStepAsync(ReturnOrder returnOrder, string step)
    {
        returnOrder.ExternalSyncStatus = ReturnExternalSyncStatus.Processing;
        returnOrder.ExternalSyncStep = step;
        returnOrder.ExternalSyncError = null;
        returnOrder.ExternalSyncLastAttemptAt = DateTime.UtcNow;
        returnOrder.UpdatedAt = returnOrder.ExternalSyncLastAttemptAt.Value;
        await _context.SaveChangesAsync();
    }

    private async Task MarkReturnExternalSyncFailedAsync(ReturnOrder returnOrder, string step, string errorMessage)
    {
        returnOrder.ExternalSyncStatus = ReturnExternalSyncStatus.Failed;
        returnOrder.ExternalSyncStep = step;
        returnOrder.ExternalSyncError = errorMessage;
        returnOrder.ExternalSyncLastAttemptAt = DateTime.UtcNow;
        returnOrder.UpdatedAt = returnOrder.ExternalSyncLastAttemptAt.Value;
        await _context.SaveChangesAsync();
    }

    public async Task<PagedResultDto<ReturnOrderTodayListItemDto>> GetReturnOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var query = _context.ReturnOrders
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = ReturnOrderStatus.Normalize(status);
            query = query.Where(x => x.CurrentStatus == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            var likePattern = $"%{trimmedSearch}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.ReturnNo, likePattern) ||
                EF.Functions.ILike(x.PickupReturn, likePattern) ||
                EF.Functions.ILike(x.DropoffReturn, likePattern) ||
                EF.Functions.ILike(x.CurrentStatus, likePattern) ||
                (x.ReasonReturn != null && EF.Functions.ILike(x.ReasonReturn, likePattern)));
        }

        var (startUtc, endUtcExclusive) = GetDateRangeUtc(startDate, endDate);
        if (startUtc.HasValue)
        {
            query = query.Where(x => x.CreatedReturnAt >= startUtc.Value);
        }

        if (endUtcExclusive.HasValue)
        {
            query = query.Where(x => x.CreatedReturnAt < endUtcExclusive.Value);
        }

        var total = await query.CountAsync();
        var data = await query
            .OrderByDescending(x => x.CreatedReturnAt)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.ReturnNo,
                x.PickupReturn,
                x.DropoffReturn,
                x.TimeToUseReturn,
                x.ReasonReturn,
                x.CurrentStatus,
                x.ExternalSyncStatus,
                x.ExternalSyncStep,
                x.ExternalSyncError,
                x.ExternalSyncAttemptCount,
                x.ExternalSyncLastAttemptAt,
                x.WarehouseAssignedAt
            })
            .ToListAsync();

        return new PagedResultDto<ReturnOrderTodayListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = data
                .Select(x =>
                {
                    var timingState = OrderTimingCalculator.CalculateTimeToUseAlertState(
                        x.TimeToUseReturn,
                        x.CurrentStatus,
                        completeAt: null);

                    return new ReturnOrderTodayListItemDto
                    {
                        Id = x.Id,
                        ReturnNo = x.ReturnNo,
                        PickupReturn = x.PickupReturn,
                        DropoffReturn = x.DropoffReturn,
                        TimeToUseReturn = x.TimeToUseReturn,
                        TimeToUseMinutesLeft = timingState.MinutesLeft,
                        TimeToUseAlertLevel = timingState.AlertLevel,
                        IsLateNow = timingState.IsLateNow,
                        WasLate = timingState.WasLate,
                        LateAt = timingState.LateAt,
                        ReasonReturn = x.ReasonReturn,
                        CurrentStatus = x.CurrentStatus,
                        ProgressPercent = CalculateReturnProgress(x.CurrentStatus),
                        ExternalSyncStatus = x.ExternalSyncStatus,
                        ExternalSyncStep = x.ExternalSyncStep,
                        ExternalSyncError = x.ExternalSyncError,
                        ExternalSyncAttemptCount = x.ExternalSyncAttemptCount,
                        ExternalSyncLastAttemptAt = x.ExternalSyncLastAttemptAt,
                        WarehouseAssignedAt = x.WarehouseAssignedAt
                    };
                })
                .ToList()
        };
    }

    public async Task<PagedResultDto<ReturnOrderTodayListItemDto>> GetTodayReturnOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);

        var query = _context.ReturnOrders
            .AsNoTracking()
            .AsQueryable();

        query = query.Where(x => x.CreatedReturnAt >= today && x.CreatedReturnAt < tomorrow);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var normalizedStatus = ReturnOrderStatus.Normalize(status);
            query = query.Where(x => x.CurrentStatus == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var trimmedSearch = search.Trim();
            var likePattern = $"%{trimmedSearch}%";
            query = query.Where(x =>
                EF.Functions.ILike(x.ReturnNo, likePattern) ||
                EF.Functions.ILike(x.PickupReturn, likePattern) ||
                EF.Functions.ILike(x.DropoffReturn, likePattern) ||
                EF.Functions.ILike(x.CurrentStatus, likePattern) ||
                (x.ReasonReturn != null && EF.Functions.ILike(x.ReasonReturn, likePattern)));
        }

        var (startUtc, endUtcExclusive) = GetDateRangeUtc(startDate, endDate);
        if (startUtc.HasValue)
        {
            query = query.Where(x => x.CreatedReturnAt >= startUtc.Value);
        }

        if (endUtcExclusive.HasValue)
        {
            query = query.Where(x => x.CreatedReturnAt < endUtcExclusive.Value);
        }

        var total = await query.CountAsync();
        var data = await query
            .OrderByDescending(x => x.CreatedReturnAt)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new
            {
                x.Id,
                x.ReturnNo,
                x.PickupReturn,
                x.DropoffReturn,
                x.TimeToUseReturn,
                x.ReasonReturn,
                x.CurrentStatus,
                x.ExternalSyncStatus,
                x.ExternalSyncStep,
                x.ExternalSyncError,
                x.ExternalSyncAttemptCount,
                x.ExternalSyncLastAttemptAt,
                x.WarehouseAssignedAt
            })
            .ToListAsync();

        return new PagedResultDto<ReturnOrderTodayListItemDto>
        {
            Page = page,
            PageSize = pageSize,
            Total = total,
            TotalPages = (int)Math.Ceiling(total / (double)pageSize),
            Data = data
                .Select(x =>
                {
                    var timingState = OrderTimingCalculator.CalculateTimeToUseAlertState(
                        x.TimeToUseReturn,
                        x.CurrentStatus,
                        completeAt: null);

                    return new ReturnOrderTodayListItemDto
                    {
                        Id = x.Id,
                        ReturnNo = x.ReturnNo,
                        PickupReturn = x.PickupReturn,
                        DropoffReturn = x.DropoffReturn,
                        TimeToUseReturn = x.TimeToUseReturn,
                        TimeToUseMinutesLeft = timingState.MinutesLeft,
                        TimeToUseAlertLevel = timingState.AlertLevel,
                        IsLateNow = timingState.IsLateNow,
                        WasLate = timingState.WasLate,
                        LateAt = timingState.LateAt,
                        ReasonReturn = x.ReasonReturn,
                        CurrentStatus = x.CurrentStatus,
                        ProgressPercent = CalculateReturnProgress(x.CurrentStatus),
                        ExternalSyncStatus = x.ExternalSyncStatus,
                        ExternalSyncStep = x.ExternalSyncStep,
                        ExternalSyncError = x.ExternalSyncError,
                        ExternalSyncAttemptCount = x.ExternalSyncAttemptCount,
                        ExternalSyncLastAttemptAt = x.ExternalSyncLastAttemptAt,
                        WarehouseAssignedAt = x.WarehouseAssignedAt
                    };
                })
                .ToList()
        };
    }

    public async Task<ReturnOrderSummaryDto> GetReturnOrdersSummaryAsync(bool todayOnly)
    {
        var query = _context.ReturnOrders
            .AsNoTracking()
            .AsQueryable();

        var today = DateTime.UtcNow.Date;
        var tomorrow = today.AddDays(1);

        if (todayOnly)
        {
            query = query.Where(x => x.CreatedReturnAt >= today && x.CreatedReturnAt < tomorrow);
        }

        var aggregateCounts = await _context.ReturnOrders
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = todayOnly
                    ? g.Count(x => x.CreatedReturnAt >= today && x.CreatedReturnAt < tomorrow)
                    : g.Count(),
                Today = g.Count(x => x.CreatedReturnAt >= today && x.CreatedReturnAt < tomorrow)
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

        return new ReturnOrderSummaryDto
        {
            Total = aggregateCounts?.Total ?? 0,
            Today = todayOnly ? aggregateCounts?.Total ?? 0 : aggregateCounts?.Today ?? 0,
            StatusCounts = ActiveReturnStatuses
                .Select(status => new OrderStatusCountDto
                {
                    Status = status,
                    Count = statusCountsFromDb.TryGetValue(status, out var count) ? count : 0
                })
                .ToList()
        };
    }

    public async Task<ServiceResult<ReturnOrderResponseDto>> GetReturnOrderByIdAsync(int id)
    {
        var returnOrder = await _context.ReturnOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.Lots)
                .ThenInclude(x => x.OriginalPrepareLot)
                    .ThenInclude(x => x!.OrderSubItem!)
                        .ThenInclude(x => x!.OrderItem!)
                            .ThenInclude(x => x!.Order!)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (returnOrder == null)
        {
            return new ServiceResult<ReturnOrderResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"Return order id '{id}' not found.");
        }

        return new ServiceResult<ReturnOrderResponseDto>(
            ServiceResultType.Success,
            MapReturnOrder(returnOrder));
    }

    private static ReturnOrderResponseDto MapReturnOrder(
        ReturnOrder returnOrder,
        IReadOnlyCollection<OrderSubItemPrepareLot>? originalLots = null)
    {
        var originalLotsById = originalLots?.ToDictionary(x => x.Id) ?? new Dictionary<int, OrderSubItemPrepareLot>();
        if (originalLots == null)
        {
            foreach (var lot in returnOrder.Lots)
            {
                if (lot.OriginalPrepareLot != null)
                {
                    originalLotsById[lot.OriginalPrepareLot.Id] = lot.OriginalPrepareLot;
                }
            }
        }

        return new ReturnOrderResponseDto
        {
            Id = returnOrder.Id,
            ReturnNo = returnOrder.ReturnNo,
            PickupReturn = returnOrder.PickupReturn,
            DropoffReturn = returnOrder.DropoffReturn,
            TimeToUseReturn = returnOrder.TimeToUseReturn,
            ReasonReturn = returnOrder.ReasonReturn,
            CurrentStatus = returnOrder.CurrentStatus,
            ExternalSyncStatus = returnOrder.ExternalSyncStatus,
            ExternalSyncStep = returnOrder.ExternalSyncStep,
            ExternalSyncError = returnOrder.ExternalSyncError,
            ExternalSyncAttemptCount = returnOrder.ExternalSyncAttemptCount,
            ExternalSyncLastAttemptAt = returnOrder.ExternalSyncLastAttemptAt,
            WarehouseAssignedAt = returnOrder.WarehouseAssignedAt,
            CreatedReturnByName = returnOrder.CreatedReturnByName,
            CreatedReturnAt = returnOrder.CreatedReturnAt,
            Lots = returnOrder.Lots
                .OrderBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
                .Select(x =>
                {
                    originalLotsById.TryGetValue(x.OriginalPrepareLotId, out var originalLot);
                    return new ReturnOrderLotResponseDto
                    {
                        Id = x.Id,
                        OriginalPrepareLotId = x.OriginalPrepareLotId,
                        LotNo = x.LotNo,
                        PartNo = originalLot?.PartNo ?? string.Empty,
                        Qty = originalLot?.Qty ?? 0,
                        Location = originalLot?.Location,
                        Status = originalLot?.Status,
                        WorkOrderNo = originalLot?.OrderSubItem?.OrderItem?.Order?.WONo
                    };
                })
                .ToList()
        };
    }

    private static string NormalizeLotNo(string? value)
    {
        return value?.Trim() ?? string.Empty;
    }

    private static (DateTime? StartUtc, DateTime? EndUtcExclusive) GetDateRangeUtc(DateOnly? startDate, DateOnly? endDate)
    {
        DateTime? startUtc = null;
        DateTime? endUtcExclusive = null;

        if (startDate.HasValue)
        {
            startUtc = startDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        }

        if (endDate.HasValue)
        {
            endUtcExclusive = endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        }

        return (startUtc, endUtcExclusive);
    }

    private static bool IsWipPickupLocation(string? value)
    {
        return string.Equals(
            LocationTypeMapper.ToOmsLocationType(value),
            LocationTypeMapper.WorkInProcess,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildWarehouseRequestGroupKey(OrderSubItemPrepareLot lot)
    {
        var workOrderNo = lot.OrderSubItem?.OrderItem?.Order?.WONo?.Trim() ?? string.Empty;
        var partNo = lot.PartNo.Trim();
        return $"{workOrderNo}|{partNo}|{lot.PickupLocation?.Trim() ?? string.Empty}";
    }

    private static int CalculateReturnProgress(string? currentStatus)
    {
        return ReturnOrderStatus.Normalize(currentStatus) switch
        {
            ReturnOrderStatus.Pending => 0,
            ReturnOrderStatus.Confirmed => 20,
            ReturnOrderStatus.Intransit => 40,
            ReturnOrderStatus.Takeout => 60,
            ReturnOrderStatus.Arrived => 80,
            ReturnOrderStatus.Received => 100,
            ReturnOrderStatus.Cancelled => 100,
            _ => 0
        };
    }

    private static bool ShouldRetryMaterialRequest(string? step)
    {
        return string.Equals(step, ReturnExternalSyncStep.CreateReturn, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(step, ReturnExternalSyncStep.MaterialRequest, StringComparison.OrdinalIgnoreCase);
    }

    private static bool ShouldRetryChangeStatus(string? step)
    {
        return string.Equals(step, ReturnExternalSyncStep.CreateReturn, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(step, ReturnExternalSyncStep.MaterialRequest, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(step, ReturnExternalSyncStep.ChangeStatus, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> GetNextReturnNoAsync()
    {
        var sequenceValue = await _context.Database
            .SqlQueryRaw<long>("SELECT nextval('\"ReturnNoSequence\"') AS \"Value\"")
            .SingleAsync();

        return $"RTN-{sequenceValue:D4}";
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

    private ServiceResult<AuthenticatedReturnUser> GetCurrentUserFromToken()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return new ServiceResult<AuthenticatedReturnUser>(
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
            return new ServiceResult<AuthenticatedReturnUser>(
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
            return new ServiceResult<AuthenticatedReturnUser>(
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

        var roleName = GetFirstClaimValue(user,
            ClaimTypes.Role,
            "role",
            "roles");

        return new ServiceResult<AuthenticatedReturnUser>(
            ServiceResultType.Success,
            new AuthenticatedReturnUser(userId, authUserKey.Trim(), userName.Trim(), roleName?.Trim() ?? string.Empty));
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

    private sealed record ReturnWarehouseMaterialRequestGroup(
        string WorkOrderNo,
        string PartNo,
        decimal Quantity,
        List<OrderSubItemPrepareLot> Lots);

    private sealed record ReturnWarehouseMaterialRequestOutcome(
        List<WarehouseMaterialRequestAssignCommandApiItem> Commands);

    private sealed class ReturnAssignRetryPayload
    {
        public List<WarehouseMaterialRequestAssignCommandApiItem> Commands { get; set; } = new();

        public WarehouseMaterialRequestAssignOptionsApiRequest Options { get; set; } = new();

        public List<ReturnAssignRetryImagePayload> Images { get; set; } = new();
    }

    private sealed class ReturnAssignRetryImagePayload
    {
        public string FileName { get; set; } = string.Empty;

        public string? ContentType { get; set; }

        public string ContentBase64 { get; set; } = string.Empty;
    }

    private sealed record AuthenticatedReturnUser(int? UserId, string AuthUserKey, string UserName, string RoleName);
}
