using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using OrderApi.Dtos;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class ReturnOrdersEndpoints
{
    private static readonly JsonSerializerOptions FormJsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public static void MapReturnOrdersEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/returns")
            .WithTags("Returns")
            .RequireAuthorization();

        group.MapPost("/", async (
            [FromForm] string? requestJson,
            [FromForm] List<IFormFile>? images,
            HttpRequest request,
            IReturnOrderService returnOrderService,
            IValidator<CreateReturnOrderDto> validator) =>
        {
            var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
            var parsedFormResult = ParseCreateReturnOrderForm(request, requestJson, images, form);
            if (parsedFormResult.ErrorMessage != null)
            {
                return Results.BadRequest(parsedFormResult.ErrorMessage);
            }

            var dto = parsedFormResult.Dto;
            if (dto == null)
            {
                return Results.BadRequest("requestJson is invalid.");
            }

            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await returnOrderService.CreateReturnOrderAsync(dto, parsedFormResult.Images);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Created($"/api/returns/{result.Data!.Id}", result.Data);
        })
        .Accepts<CreateReturnOrderFormDto>("multipart/form-data")
        .DisableAntiforgery();

        group.MapGet("/", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            DateOnly? startDate,
            DateOnly? endDate,
            IReturnOrderService returnOrderService) =>
        {
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await returnOrderService.GetReturnOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                startDate,
                endDate);

            return Results.Ok(ToCompactReturnOrdersResponse(result));
        });

        group.MapGet("/today", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            DateOnly? startDate,
            DateOnly? endDate,
            IReturnOrderService returnOrderService) =>
        {
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await returnOrderService.GetTodayReturnOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                startDate,
                endDate);

            return Results.Ok(ToCompactReturnOrdersResponse(result));
        });

        group.MapGet("/summary", async (bool? today, IReturnOrderService returnOrderService) =>
        {
            var result = await returnOrderService.GetReturnOrdersSummaryAsync(today == true);
            return Results.Ok(result);
        });

        group.MapGet("/{id:int}", async (int id, IReturnOrderService returnOrderService) =>
        {
            var result = await returnOrderService.GetReturnOrderByIdAsync(id);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok(result.Data);
        });

        group.MapPost("/{id:int}/external-sync/retry", async (int id, IReturnOrderService returnOrderService) =>
        {
            var result = await returnOrderService.RetryReturnExternalSyncAsync(id);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok(result.Data);
        });

    }

    private static object ToCompactReturnOrdersResponse(PagedResultDto<ReturnOrderTodayListItemDto> result)
    {
        return new
        {
            result.Page,
            result.PageSize,
            result.Total,
            result.TotalPages,
            data = result.Data.Select(x => new
            {
                x.Id,
                orderNo = x.ReturnNo,
                returnNo = x.ReturnNo,
                pickup = x.PickupReturn,
                pickupReturn = x.PickupReturn,
                reason = x.ReasonReturn,
                reasonReturn = x.ReasonReturn,
                dropoffStation = x.DropoffReturn,
                dropoffReturn = x.DropoffReturn,
                timeToUse = x.TimeToUseReturn,
                timeToUseReturn = x.TimeToUseReturn,
                timeToUseMinutesLeft = x.TimeToUseMinutesLeft,
                timeToUseAlertLevel = x.TimeToUseAlertLevel,
                isLateNow = x.IsLateNow,
                wasLate = x.WasLate,
                lateAt = x.LateAt,
                currentStatus = x.CurrentStatus,
                progressPercent = x.ProgressPercent,
                externalSyncStatus = x.ExternalSyncStatus,
                externalSyncStep = x.ExternalSyncStep,
                externalSyncError = x.ExternalSyncError,
                externalSyncAttemptCount = x.ExternalSyncAttemptCount,
                externalSyncLastAttemptAt = x.ExternalSyncLastAttemptAt,
                warehouseAssignedAt = x.WarehouseAssignedAt
            })
        };
    }

    private static (CreateReturnOrderDto? Dto, IReadOnlyCollection<IFormFile> Images, string? ErrorMessage) ParseCreateReturnOrderForm(
        HttpRequest request,
        string? requestJson,
        IReadOnlyCollection<IFormFile>? explicitImages,
        IFormCollection? form)
    {
        if (!request.HasFormContentType || form == null)
        {
            return (null, Array.Empty<IFormFile>(), "requestJson must be sent as multipart/form-data.");
        }

        requestJson = string.IsNullOrWhiteSpace(requestJson)
            ? GetFirstFormValue(form, "requestJson")
            : requestJson;

        if (string.IsNullOrWhiteSpace(requestJson))
        {
            return (null, Array.Empty<IFormFile>(), "requestJson is required.");
        }

        var images = GetReturnOrderImages(form, explicitImages);
        if (images.Count == 0)
        {
            return (null, Array.Empty<IFormFile>(), "images is required.");
        }

        try
        {
            return (
                JsonSerializer.Deserialize<CreateReturnOrderDto>(requestJson, FormJsonOptions),
                images,
                null);
        }
        catch (JsonException ex)
        {
            return (null, Array.Empty<IFormFile>(), $"requestJson is invalid: {ex.Message}");
        }
    }

    private static IReadOnlyCollection<IFormFile> GetReturnOrderImages(
        IFormCollection form,
        IReadOnlyCollection<IFormFile>? explicitImages)
    {
        var knownImageFields = form.Files.GetFiles("images")
            .Concat(form.Files.GetFiles("Images"));

        var boundImages = explicitImages ?? Array.Empty<IFormFile>();

        return knownImageFields
            .Concat(boundImages)
            .Concat(form.Files)
            .Where(file => file.Length > 0)
            .Distinct()
            .ToList();
    }

    private static string? GetFirstFormValue(IFormCollection form, string key)
    {
        return form.TryGetValue(key, out var values) && values.Count > 0
            ? values[0]
            : null;
    }
}
