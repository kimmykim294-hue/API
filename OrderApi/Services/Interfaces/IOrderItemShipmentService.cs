using OrderApi.Dtos;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IOrderItemShipmentService
{
    Task<ServiceResult<CreateShipmentLotsResponseDto>> CreateShipmentLotsAsync(CreateShipmentLotsDto dto);
    Task<ServiceResult<ShipmentDetailResponseDto>> GetShipmentByIdAsync(string shipmentId);
    Task<ServiceResult> ArriveShipmentLotsAsync(string shipmentId, ArriveShipmentLotsDto dto);
    Task<ServiceResult> CompleteShipmentLotsAsync(string shipmentId, CompleteShipmentLotsDto dto);
}
