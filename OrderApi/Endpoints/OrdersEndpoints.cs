using OrderApi.Dtos;
using OrderApi.Domain;
using FluentValidation;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class OrdersEndpoints
{
    public static void MapOrdersEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/orders")
            .WithTags("Orders")
            .RequireAuthorization();

        // ================= GET ALL =================
        group.MapGet("/", async (int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate, IOrderService orderService) =>
        {
            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await orderService.GetOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                startDate,
                endDate);
            return Results.Ok(ToCompactOrdersResponse(result));
        });

        // ================= GET SUMMARY =================
        group.MapGet("/summary", async (bool? today, IOrderService orderService) =>
        {
            var result = await orderService.GetOrdersSummaryAsync(today == true);
            return Results.Ok(result);
        });

        // ================= GET TODAY =================
        group.MapGet("/today", async (int page, int pageSize, string? search, string? status, IOrderService orderService) =>
        {
            var result = await orderService.GetTodayOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status);
            return Results.Ok(ToCompactOrdersResponse(result));
        });

        // ================= GET ORDERS NEEDED BY TIME TO USE =================
        group.MapGet("/needed/today", async (int page, int pageSize, string? search, string? status, IOrderService orderService) =>
        {
            var result = await orderService.GetOrdersNeededByDateAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                dayOffset: 0);
            return Results.Ok(result);
        });

        group.MapGet("/needed/tomorrow", async (int page, int pageSize, string? search, string? status, IOrderService orderService) =>
        {
            var result = await orderService.GetOrdersNeededByDateAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                dayOffset: 1);
            return Results.Ok(result);
        });

        group.MapGet("/needed/day-after-tomorrow", async (int page, int pageSize, string? search, string? status, IOrderService orderService) =>
        {
            var result = await orderService.GetOrdersNeededByDateAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                status,
                dayOffset: 2);
            return Results.Ok(result);
        });

        // ================= GET TODO LIST ORDER PLACED TODAY =================
        group.MapGet("/todo-list/order-placed/today", async (int page, int pageSize, string? search, IOrderService orderService) =>
        {
            var result = await orderService.GetTodayOrdersAsync(
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search,
                OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED));
            return Results.Ok(result);
        });

        // ================= GET SUB ORDERS BY CURRENT USER SCOPE =================
        group.MapGet("/my-lines", async (
            int page,
            int pageSize,
            string? search,
            string? status,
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
                locationType: null,
                startDate,
                endDate);

            return Results.Ok(result);
        });


        // ================= GET BY ID =================
        group.MapGet("/{id:int}", async (int id, IOrderService orderService) =>
        {
            var order = await orderService.GetOrderByIdAsync(id);
            if (order == null)
                return Results.NotFound();
            return Results.Ok(order);
        });

        // ================= CLONE DRAFT =================
        group.MapGet("/{id:int}/clone-draft", async (int id, IOrderService orderService) =>
        {
            var draft = await orderService.GetCreateOrderDraftAsync(id);
            if (draft == null)
            {
                return Results.NotFound();
            }

            return Results.Ok(draft);
        });

        // ================= GET LOTS BY SUB ORDER =================
        group.MapGet("/lots", async (int subOrderId, int? orderItemId, IOrderService orderService) =>
        {
            var orderLots = await orderService.GetOrderLotsBySubOrderIdAsync(subOrderId, orderItemId);
            if (orderLots == null)
            {
                return Results.NotFound();
            }

            return Results.Ok(orderLots);
        });

        // ================= REFRESH PICKUP LOCATIONS =================
        //group.MapPost("/{id:int}/pickup-locations/refresh", async (int id, IOrderService orderService) =>
        //{
        //    var order = await orderService.RefreshOrderPickupLocationsAsync(id);
        //    if (order == null)
        //        return Results.NotFound();

        //    return Results.Ok(order);
        //});

        // ================= SEARCH PREPARE LOTS =================
        //group.MapPost("/prepare/lots/search", async (SearchPrepareLotsDto dto, IOrderService orderService) =>
        //{
         //   var result = await orderService.SearchPrepareLotsAsync(dto);
         //   if (!result.IsSuccess)
         //   {
         //       return result.Type switch
         //       {
         //           ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
         //           ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
         //           _ => Results.BadRequest(result.ErrorMessage)
         //      };
         //  }

         //   return Results.Ok(result.Data);
        //});

        // ================= GET STEP LOGS BY ORDER =================
        group.MapGet("/{id:int}/step-logs", async (
            int id,
            int page,
            int pageSize,
            string? search,
            IOrderStepLogService orderStepLogService) =>
        {
            var result = await orderStepLogService.GetOrderStepLogsByOrderIdAsync(
                id,
                page == 0 ? 1 : page,
                pageSize == 0 ? 20 : pageSize,
                search);

            return Results.Ok(result);
        });


        // ================= CREATE =================
        group.MapPost("/", async (CreateOrderDto dto, IOrderService orderService, IValidator<CreateOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderService.CreateOrderAsync(dto);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Created($"/api/orders/{result.Data!.Id}", result.Data);
        });

        // ================= RETRY WAREHOUSE MATERIAL REQUEST =================
        group.MapPost("/{id:int}/warehouse-material-request/retry", async (
            int id,
            IOrderService orderService) =>
        {
            var result = await orderService.RetryWarehouseMaterialRequestAsync(id);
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

        // ================= UPDATE =================
        group.MapPut("/{id:int}", async (int id, CreateOrderDto dto, IOrderService orderService, IValidator<CreateOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderService.UpdateOrderAsync(id, dto);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok("Success");
        });

        // ================= RETRY TMS DISPATCH =================
        //group.MapPost("/{id:int}/tms/retry", async (
        //    int id,
        //    IOrderIntegrationRequestProcessorService integrationProcessor) =>
        //{
        //    var result = await integrationProcessor.SyncTmsDispatchAsync(id);
        //    if (!result.IsSuccess)
        //    {
        //        return result.Type switch
        //        {
        //            ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
        //            ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
        //            _ => Results.BadRequest(result.ErrorMessage)
        //        };
        //    }

        //    return Results.Ok("Success");
        //});

        // ================= CANCEL ORDER =================
        group.MapPost("/{id:int}/cancel", async (
            int id,
            CancelOrderDto dto,
            IOrderService orderService,
            IValidator<CancelOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderService.CancelOrderAsync(id, dto);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok("Success");
        });

        // ================= REJECT ORDER =================
        group.MapPost("/{id:int}/reject", async (
            int id,
            RejectOrderDto dto,
            IOrderService orderService,
            IValidator<RejectOrderDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderService.RejectOrderAsync(id, dto);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok("Success");
        });


        // ================= DELETE =================
        group.MapDelete("/{id:int}", async (int id, IOrderService orderService) =>
        {
            var result = await orderService.DeleteOrderAsync(id);
            if (!result.IsSuccess && result.Type == ServiceResultType.NotFound)
                return Results.NotFound();

            return Results.Ok("Success");
        });

    }

    private static object ToCompactOrdersResponse(GetOrdersResponseDto result)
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
                x.OrderNo,
                x.Line,
                x.WONo,
                x.OrderType,
                x.DropoffStation,
                x.TimeToUse,
                x.TimeToUseMinutesLeft,
                x.TimeToUseAlertLevel,
                x.IsLateNow,
                x.WasLate,
                x.LateAt,
                x.CurrentStatus,
                x.ProgressPercent,
                x.CancelAt,
                x.CancelByName,
                x.CancelReason
            })
        };
    }
}
