using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IWarehouseAssignmentService
{
    Task<ServiceResult> AssignAsync(
        OrderSubOrder subOrder,
        SubmitSubOrderPreparingOutboxPayload payload,
        CancellationToken cancellationToken = default);
}
