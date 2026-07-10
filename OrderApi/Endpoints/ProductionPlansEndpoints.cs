using OrderApi.Dtos;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;
using System.Security.Claims;

namespace OrderApi.Endpoints;

public static class ProductionPlansEndpoints
{
    public static void MapProductionPlansEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/production-plans")
            .WithTags("Production Plans")
            .RequireAuthorization();

        group.MapPost("/excel/preview", async (
            IFormFile file,
            DateOnly? windowStart,
            DateOnly? windowEnd,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService) =>
        {
            if (!await accessPolicyService.CanUpdateProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (file == null || file.Length == 0)
            {
                return Results.BadRequest("Please upload an Excel file.");
            }

            if (windowStart.HasValue && windowEnd.HasValue && windowStart > windowEnd)
            {
                return Results.BadRequest("windowStart cannot be later than windowEnd.");
            }

            await using var stream = file.OpenReadStream();
            var result = await importService.PreviewProductionPlanAsync(
                stream,
                file.FileName,
                windowStart,
                windowEnd);

            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok(result.Data);
        })
        .DisableAntiforgery();

        group.MapPost("/excel/confirm", async (
            ProductionPlanSaveRequestDto request,
            ClaimsPrincipal user,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService) =>
        {
            if (!await accessPolicyService.CanUpdateProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (request == null)
            {
                return Results.BadRequest("Request body is required.");
            }

            if (!request.StartDate.HasValue || !request.StartEnd.HasValue)
            {
                return Results.BadRequest("StartDate and StartEnd are required.");
            }

            if (request.StartDate > request.StartEnd)
            {
                return Results.BadRequest("StartDate cannot be later than StartEnd.");
            }

            var uploadedBy = ResolveUploadedBy(user);
            var result = await importService.SaveProductionPlanAsync(request, uploadedBy);

            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok(new
            {
                importId = result.Data?.ImportId,
                revisionNo = result.Data?.RevisionNo,
                totalItems = result.Data?.TotalItems,
                fileName = result.Data?.FileName
            });
        });

        group.MapPut("/{importId:int}", async (
            int importId,
            ProductionPlanSaveRequestDto request,
            ClaimsPrincipal user,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService) =>
        {
            if (!await accessPolicyService.CanUpdateProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (importId <= 0)
            {
                return Results.BadRequest("ImportId is required.");
            }

            if (request == null)
            {
                return Results.BadRequest("Request body is required.");
            }

            if (!request.StartDate.HasValue || !request.StartEnd.HasValue)
            {
                return Results.BadRequest("StartDate and StartEnd are required.");
            }

            if (request.StartDate > request.StartEnd)
            {
                return Results.BadRequest("StartDate cannot be later than StartEnd.");
            }

            var uploadedBy = ResolveUploadedBy(user);
            var result = await importService.UpdateProductionPlanAsync(importId, request, uploadedBy);

            if (!result.IsSuccess)
            {
                return result.Type switch
                {
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
            }

            return Results.Ok(new
            {
                importId = result.Data?.ImportId,
                revisionNo = result.Data?.RevisionNo,
                totalItems = result.Data?.TotalItems,
                fileName = result.Data?.FileName
            });
        });

        group.MapGet("/{importId:int}/revisions", async (
            int importId,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService) =>
        {
            if (!await accessPolicyService.CanViewProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (importId <= 0)
            {
                return Results.BadRequest("ImportId is required.");
            }

            var result = await importService.GetProductionPlanRevisionsAsync(importId);
            return result.IsSuccess
                ? Results.Ok(result.Data)
                : result.Type switch
                {
                    ServiceResultType.NotFound => Results.NotFound(result.ErrorMessage),
                    ServiceResultType.ValidationError => Results.BadRequest(result.ErrorMessage),
                    _ => Results.BadRequest(result.ErrorMessage)
                };
        });

        group.MapGet("/by-model", async (
            DateOnly? startDate,
            DateOnly? endDate,
            string? search,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService,
            int? importId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            if (!await accessPolicyService.CanViewProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await importService.GetProductionPlansByModelAsync(startDate, endDate, search, importId, page, pageSize);
            return result.IsSuccess
                ? Results.Ok(result.Data)
                : Results.BadRequest(result.ErrorMessage);
        });

        group.MapGet("/by-day", async (
            DateOnly? startDate,
            DateOnly? endDate,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService,
            int? importId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            if (!await accessPolicyService.CanViewProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await importService.GetProductionPlansByDayAsync(startDate, endDate, importId, page, pageSize);
            return result.IsSuccess
                ? Results.Ok(result.Data)
                : Results.BadRequest(result.ErrorMessage);
        });

        group.MapGet("/by-line", async (
            DateOnly? startDate,
            DateOnly? endDate,
            string? line,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService,
            int? importId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            if (!await accessPolicyService.CanViewProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await importService.GetProductionPlansByLineAsync(startDate, endDate, line, importId, page, pageSize);
            return result.IsSuccess
                ? Results.Ok(result.Data)
                : Results.BadRequest(result.ErrorMessage);
        });

        group.MapGet("/priority", async (
            DateOnly? startDate,
            DateOnly? endDate,
            IAccessPolicyService accessPolicyService,
            IProductionPlanImportService importService,
            int? importId = null,
            int page = 1,
            int pageSize = 20) =>
        {
            if (!await accessPolicyService.CanViewProductionPlansAsync())
            {
                return Results.Forbid();
            }

            if (startDate.HasValue && endDate.HasValue && startDate > endDate)
            {
                return Results.BadRequest("startDate cannot be later than endDate.");
            }

            var result = await importService.GetProductionPlansByPriorityAsync(startDate, endDate, importId, page, pageSize);
            return result.IsSuccess
                ? Results.Ok(result.Data)
                : Results.BadRequest(result.ErrorMessage);
        });
    }

    private static string ResolveUploadedBy(ClaimsPrincipal user)
    {
        return user.FindFirst(ClaimTypes.Name)?.Value
            ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.Identity?.Name
            ?? "unknown";
    }
}
