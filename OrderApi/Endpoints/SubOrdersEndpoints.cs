using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Text.Json;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class SubOrdersEndpoints
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private static readonly JsonSerializerOptions FormJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static void MapSubOrdersEndpoints(this WebApplication app)
    {
        app.MapGet("/api/ordersub/todo-list/order-placed/today", async (
            int page,
            int pageSize,
            string? search,
            IOrderSubOrderService subOrderService) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED),
                locationType: null,
                startDate: today,
                endDate: today,
                filterByTimeToUseDate: true);

            return Results.Ok(ToCompactSubOrdersResponse(result));
        })
        .WithTags("Orders")
        .RequireAuthorization();

        app.MapGet("/api/ordersub/needed/today", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            IOrderSubOrderService subOrderService) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                locationType: null,
                startDate: today,
                endDate: today,
                filterByTimeToUseDate: true);

            return Results.Ok(ToCompactSubOrdersResponse(result));
        })
        .WithTags("Orders")
        .RequireAuthorization();

        app.MapGet("/api/ordersub/needed/tomorrow", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            IOrderSubOrderService subOrderService) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
            var targetDate = today.AddDays(1);
            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                locationType: null,
                startDate: targetDate,
                endDate: targetDate,
                filterByTimeToUseDate: true);

            return Results.Ok(ToCompactSubOrdersResponse(result));
        })
        .WithTags("Orders")
        .RequireAuthorization();

        app.MapGet("/api/ordersub/needed/day-after-tomorrow", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            IOrderSubOrderService subOrderService) =>
        {
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
            var targetDate = today.AddDays(2);
            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                locationType: null,
                startDate: targetDate,
                endDate: targetDate,
                filterByTimeToUseDate: true);

            return Results.Ok(ToCompactSubOrdersResponse(result));
        })
        .WithTags("Orders")
        .RequireAuthorization();

        app.MapGet("/api/ordersub/summary", async (bool? today, IOrderSubOrderService subOrderService) =>
        {
            var result = await subOrderService.GetSubOrdersSummaryAsync(today == true);
            return Results.Ok(result);
        })
        .WithTags("Orders")
        .RequireAuthorization();

        var group = app.MapGroup("/api/sub-orders")
            .WithTags("Orders")
            .RequireAuthorization();

        group.MapGet("/", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            string? locationType,
            DateOnly? startDate,
            DateOnly? endDate,
            IOrderSubOrderService subOrderService) =>
        {
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                locationType,
                startDate,
                endDate);

            return Results.Ok(new
            {
                result.Page,
                result.PageSize,
                result.Total,
                result.TotalPages,
                data = result.Data.Select(x => new
                {
                    x.Id,
                    x.OrderId,
                    x.OrderNo,
                    x.SubOrderNo,
                    x.CurrentStatus,
                    x.ProgressPercent,
                    x.TimeToUseMinutesLeft,
                    x.TimeToUseAlertLevel,
                    x.IsLateNow,
                    x.WasLate,
                    x.LateAt,
                    woNo = x.WONo,
                    x.Line,
                    x.DropoffStation,
                    x.TimeToUse,
                    x.ArriveAt,
                    x.CancelAt,
                    x.CancelByName,
                    x.CancelReason
                })
            });
        });

        group.MapGet("/Today", async (
            int page,
            int pageSize,
            string? search,
            string? status,
            string? locationType,
            IOrderSubOrderService subOrderService) =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var result = await subOrderService.GetSubOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                locationType,
                startDate: today,
                endDate: today);

            return Results.Ok(ToCompactSubOrdersResponse(result));
        });

        group.MapGet("/{id:int}", async (int id, IOrderSubOrderService subOrderService) =>
        {
            var subOrder = await subOrderService.GetSubOrderByIdAsync(id);
            return subOrder == null ? Results.NotFound() : Results.Ok(subOrder);
        });

        group.MapPost("/{id:int}/prepare/confirm", async (
            int id,
            ConfirmPreparingDto dto,
            IOrderSubOrderService subOrderService,
            IValidator<ConfirmPreparingDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await subOrderService.ConfirmPreparingAsync(id, dto);
            return ToEndpointResult(result);
        });

        group.MapPost("/{id:int}/prepare/submit", async (
            int id,
            [FromForm] string? requestJson,
            HttpRequest request,
            IOrderSubOrderService subOrderService,
            IValidator<SubmitSubOrderPreparingDto> validator,
            ILoggerFactory loggerFactory) =>
        {
            var logger = loggerFactory.CreateLogger("SubmitPreparingEndpoint");
            var form = request.HasFormContentType ? await request.ReadFormAsync() : null;
            LogSubmitPreparingIncomingFormAsync(id, request, requestJson, form, logger);

            var parsedFormResult = ParseSubmitPreparingFormAsync(request, requestJson, form);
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

            var result = await subOrderService.SubmitPreparingAsync(id, dto, parsedFormResult.Images);
            return ToSubmitPreparingEndpointResult(result);
        })
        .DisableAntiforgery();

        group.MapPost("/{id:int}/tms/retry", async (
            int id,
            IOrderSubOrderService subOrderService) =>
        {
            var result = await subOrderService.RetryTmsDispatchAsync(id);
            return ToSubmitPreparingEndpointResult(result);
        });

        group.MapPost("/{id:int}/cancel", async (
            int id,
            CancelOrderDto dto,
            IOrderSubOrderService subOrderService,
            IValidator<CancelOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await subOrderService.CancelOrderAsync(id, dto);
            return ToEndpointResult(result);
        });

        group.MapPost("/{id:int}/reject", async (
            int id,
            RejectOrderDto dto,
            IOrderSubOrderService subOrderService,
            IValidator<RejectOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await subOrderService.RejectOrderAsync(id, dto);
            return ToEndpointResult(result);
        });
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

    private static IResult ToEndpointResult(ServiceResult result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok("Success");
        }

        return result.Type switch
        {
            ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
            ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
            _ => Results.BadRequest(result.ErrorMessage)
        };
    }

    private static IResult ToSubmitPreparingEndpointResult(ServiceResult result)
    {
        if (result.IsSuccess)
        {
            return Results.Ok(new
            {
                status = OrderIntegrationRequestStatuses.Succeeded,
                message = (string?)null
            });
        }

        return Results.BadRequest(new
        {
            status = OrderIntegrationRequestStatuses.Failed,
            message = result.ErrorMessage
        });
    }

    private static void LogSubmitPreparingIncomingFormAsync(
        int id,
        HttpRequest request,
        string? requestJson,
        IFormCollection? form,
        ILogger logger)
    {
        if (form == null)
        {
            logger.LogInformation(
                "Submit prepare incoming form for SubOrder {SubOrderId}: request is not form content. ContentType={ContentType}",
                id,
                request.ContentType);
            return;
        }

        var files = form.Files
            .Select(file => $"{file.Name}|{file.FileName}|{file.ContentType}|{file.Length}")
            .ToList();

        logger.LogInformation(
            "Submit prepare incoming form for SubOrder {SubOrderId}: ContentType={ContentType}, FormKeys={FormKeys}, RequestJsonLength={RequestJsonLength}, FromFormImageCount={FromFormImageCount}, FormFileCount={FormFileCount}, Files={Files}",
            id,
            request.ContentType,
            string.Join(", ", form.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)),
            requestJson?.Length ?? 0,
            GetSubmitPreparingImages(form).Count,
            form.Files.Count,
            string.Join(", ", files));

        logger.LogInformation(
            "Submit prepare incoming values for SubOrder {SubOrderId}: requestJson={RequestJson}, prepareAt={PrepareAt}, pickupLocation={PickupLocation}, transportMode={TransportMode}, options={Options}, items={Items}",
            id,
            requestJson,
            GetFirstFormValue(form, "prepareAt"),
            GetFirstFormValue(form, "pickupLocation"),
            GetFirstFormValue(form, "transportMode"),
            GetFirstFormValue(form, "options"),
            GetFirstFormValue(form, "items"));
    }

    private static (SubmitSubOrderPreparingDto? Dto, IReadOnlyCollection<IFormFile> Images, string? ErrorMessage) ParseSubmitPreparingFormAsync(
        HttpRequest request,
        string? requestJson,
        IFormCollection? form)
    {
        if (string.IsNullOrWhiteSpace(requestJson))
        {
            return (null, Array.Empty<IFormFile>(), "requestJson is required.");
        }

        if (!request.HasFormContentType || form == null)
        {
            return (null, Array.Empty<IFormFile>(), "requestJson must be sent as multipart/form-data.");
        }

        try
        {
            return (
                JsonSerializer.Deserialize<SubmitSubOrderPreparingDto>(requestJson, FormJsonOptions),
                GetSubmitPreparingImages(form),
                null);
        }
        catch (JsonException ex)
        {
            return (null, Array.Empty<IFormFile>(), $"requestJson is invalid: {ex.Message}");
        }
    }

    private static IReadOnlyCollection<IFormFile> GetSubmitPreparingImages(IFormCollection form)
    {
        var knownImageFields = form.Files.GetFiles("images")
            .Concat(form.Files.GetFiles("Images"));

        return knownImageFields
            .Concat(form.Files)
            .Where(file => file.Length > 0)
            .Distinct()
            .ToList();
    }

    private static T? DeserializeFormJson<T>(IFormCollection form, string key)
    {
        var rawValue = GetFirstFormValue(form, key);
        return string.IsNullOrWhiteSpace(rawValue)
            ? default
            : JsonSerializer.Deserialize<T>(rawValue, FormJsonOptions);
    }

    private static string? GetFirstFormValue(IFormCollection form, string key)
    {
        return form.TryGetValue(key, out var values) && values.Count > 0
            ? values[0]
            : null;
    }

    private static DateTime? ParseNullableDateTime(string? value)
    {
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
            ? parsed
            : null;
    }

    private static object ToCompactSubOrdersResponse(GetSubOrdersResponseDto result)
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
                x.OrderId,
                x.OrderNo,
                x.SubOrderNo,
                x.CurrentStatus,
                x.ProgressPercent,
                x.TimeToUseMinutesLeft,
                x.TimeToUseAlertLevel,
                x.IsLateNow,
                x.WasLate,
                x.LateAt,
                woNo = x.WONo,
                x.Line,
                x.DropoffStation,
                x.TimeToUse,
                x.ArriveAt,
                x.CancelAt,
                x.CancelByName,
                x.CancelReason
            })
        };
    }
}
