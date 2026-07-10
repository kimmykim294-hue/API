using OrderApi.Dtos;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class ShipmentsEndpoints
{
    public static void MapShipmentsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/shipments")
            .WithTags("Shipments")
            .RequireAuthorization();

        group.MapPost("", async (
            CreateShipmentLotsDto dto,
            IOrderItemShipmentService shipmentService) =>
        {
            var result = await shipmentService.CreateShipmentLotsAsync(dto);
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

        group.MapGet("/{shipmentId}", async (
            string shipmentId,
            IOrderItemShipmentService shipmentService) =>
        {
            var result = await shipmentService.GetShipmentByIdAsync(shipmentId);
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

        group.MapPost("/{shipmentId}/arrived", async (
            string shipmentId,
            ArriveShipmentLotsDto dto,
            IOrderItemShipmentService shipmentService) =>
        {
            var result = await shipmentService.ArriveShipmentLotsAsync(shipmentId, dto);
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

        group.MapPost("/{shipmentId}/complete", async (
            string shipmentId,
            CompleteShipmentLotsDto dto,
            IOrderItemShipmentService shipmentService) =>
        {
            var result = await shipmentService.CompleteShipmentLotsAsync(shipmentId, dto);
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
    }
}
