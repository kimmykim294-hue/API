using OrderApi.Dtos;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IProductionPlanImportService
{
    Task<ServiceResult<ProductionPlanPreviewResponseDto>> PreviewProductionPlanAsync(
        Stream fileStream,
        string fileName,
        DateOnly? windowStart,
        DateOnly? windowEnd);

    Task<ServiceResult<ProductionPlanSaveResponseDto>> SaveProductionPlanAsync(
        ProductionPlanSaveRequestDto request,
        string uploadedBy,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanSaveResponseDto>> UpdateProductionPlanAsync(
        int importId,
        ProductionPlanSaveRequestDto request,
        string uploadedBy,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanRevisionListResponseDto>> GetProductionPlanRevisionsAsync(
        int importId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanPreviewResponseDto>> GetProductionPlansByModelAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? search,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanByDayResponseDto>> GetProductionPlansByDayAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanByLineResponseDto>> GetProductionPlansByLineAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? line,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<ProductionPlanPriorityResponseDto>> GetProductionPlansByPriorityAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
