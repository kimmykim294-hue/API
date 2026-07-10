using OrderApi.Dtos;
using FluentValidation;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class OrderItemsEndpoints
{
    public static void MapOrderItemsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/orderitems")
            .WithTags("OrderItems")
            .RequireAuthorization();
        // ================= GET ALL =================
        group.MapGet("/", async (int page, int pageSize, IOrderItemService orderItemService) =>
        {
            var result = await orderItemService.GetOrderItemsAsync(page == 0 ? 1 : page, pageSize == 0 ? 20 : pageSize);
            return Results.Ok(result);
        });

        // ================= GET BY ID =================
        group.MapGet("/{id:int}", async (int id, IOrderItemService orderItemService) =>
        {
            var item = await orderItemService.GetOrderItemByIdAsync(id);

            if (item == null)
                return Results.NotFound();

            return Results.Ok(item);
        });


        // ================= CREATE =================
        group.MapPost("/", async (CreateOrderItemByOrderIdDto dto, IOrderItemService orderItemService, IValidator<CreateOrderItemByOrderIdDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderItemService.CreateOrderItemAsync(dto);
            if (!result.IsSuccess)
                return Results.BadRequest(result.ErrorMessage);

            return Results.Created($"/api/orderitems/{result.Data!.Id}", result.Data);
        });


        // ================= UPDATE =================
        group.MapPut("/{id:int}", async (int id, CreateOrderItemByOrderIdDto dto, IOrderItemService orderItemService, IValidator<CreateOrderItemByOrderIdDto> validator) =>
        {
            var validation = await validator.ValidateAsync(dto);
            if (!validation.IsValid)
            {
                return Results.ValidationProblem(validation.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
            }

            var result = await orderItemService.UpdateOrderItemAsync(id, dto);
            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok("Success");
        });


        // ================= DELETE =================
        group.MapDelete("/{id:int}", async (int id, IOrderItemService orderItemService) =>
        {
            var result = await orderItemService.DeleteOrderItemAsync(id);
            if (!result.IsSuccess && result.Type == ServiceResultType.NotFound)
                return Results.NotFound();

            return Results.Ok("Success");
        }).RequireAuthorization("Admin");

    }
}
