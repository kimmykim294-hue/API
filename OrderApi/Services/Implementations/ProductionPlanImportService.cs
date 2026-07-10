using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class ProductionPlanImportService : IProductionPlanImportService
{
    private readonly AppDbContext _db;

    private static readonly string[] LineHeaderCandidates = ["line"];
    private static readonly string[] ModelHeaderCandidates = ["model"];
    private static readonly string[] WorkOrderHeaderCandidates = ["work order", "workorder", "wo", "wo no", "wo no."];

    public ProductionPlanImportService(AppDbContext db)
    {
        _db = db;
    }

    public Task<ServiceResult<ProductionPlanPreviewResponseDto>> PreviewProductionPlanAsync(
        Stream fileStream,
        string fileName,
        DateOnly? windowStart,
        DateOnly? windowEnd)
    {
        if (fileStream == null)
        {
            return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "File stream is required."));
        }

        if (string.IsNullOrWhiteSpace(fileName))
        {
            return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "File name is required."));
        }

        if (!IsSupportedExcelFile(fileName))
        {
            return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Please upload an Excel file (.xlsx or .xlsm)."));
        }

        using var workbook = new XLWorkbook(fileStream);
        var worksheet = workbook.Worksheets.FirstOrDefault();
        if (worksheet == null)
        {
            return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Excel file does not contain any worksheet."));
        }

        var analysisResult = AnalyzeWorksheet(worksheet, windowStart, windowEnd);
        if (!analysisResult.IsValid)
        {
            return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: analysisResult.ErrorMessage));
        }

        var analysis = analysisResult.Value!;
        var items = ExtractItems(worksheet, analysis, windowStart, windowEnd);
        var sorted = items
            .OrderBy(x => x.StartDate)
            .ThenBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.WorkOrderSortKey)
            .ThenBy(x => x.EndDate)
            .ThenBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < sorted.Count; i++)
        {
            sorted[i].PriorityRank = i + 1;
        }

        var modelGroups = sorted
            .GroupBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Min(x => x.StartDate))
            .ThenBy(g => g.Min(x => x.WorkOrderSortKey))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(modelGroup =>
            {
                var orderedItems = modelGroup
                    .OrderBy(x => x.StartDate)
                    .ThenBy(x => x.WorkOrderSortKey)
                    .ThenBy(x => x.EndDate)
                    .ThenBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new ProductionPlanPreviewModelGroupDto
                {
                    Model = modelGroup.Key,
                    Total = orderedItems.Count,
                    FirstStartDate = orderedItems.Min(x => x.StartDate),
                    LastEndDate = orderedItems.Max(x => x.EndDate),
                    Items = orderedItems
                };
            })
            .ToList();

        var response = new ProductionPlanPreviewResponseDto
        {
            StartDate = windowStart,
            StartEnd = windowEnd,
            Total = sorted.Count,
            Models = modelGroups
        };

        return Task.FromResult(new ServiceResult<ProductionPlanPreviewResponseDto>(
            ServiceResultType.Success,
            response));
    }

    public async Task<ServiceResult<ProductionPlanSaveResponseDto>> SaveProductionPlanAsync(
        ProductionPlanSaveRequestDto request,
        string uploadedBy,
        CancellationToken cancellationToken = default)
    {
        if (request == null)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Request is required.");
        }

        if (string.IsNullOrWhiteSpace(request.FileName))
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "FileName is required.");
        }

        if (!request.StartDate.HasValue || !request.StartEnd.HasValue)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "StartDate and StartEnd are required.");
        }

        if (request.StartDate > request.StartEnd)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "StartDate cannot be later than StartEnd.");
        }

        if (request.Models == null || request.Models.Count == 0)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "No production plan items to save.");
        }

        var flattenedItems = request.Models
            .SelectMany(modelGroup => modelGroup.Items.Select(item => new ProductionPlanItem
            {
                Line = item.Line?.Trim() ?? string.Empty,
                Model = string.IsNullOrWhiteSpace(item.Model) ? modelGroup.Model?.Trim() ?? string.Empty : item.Model.Trim(),
                WoNo = item.WorkOrderNo?.Trim() ?? string.Empty,
                WorkOrderSortKey = item.WorkOrderSortKey,
                StartDate = item.StartDate ?? default,
                EndDate = item.EndDate ?? default,
                PriorityRank = item.PriorityRank
            }))
            .Where(x => !string.IsNullOrWhiteSpace(x.Line) &&
                        !string.IsNullOrWhiteSpace(x.Model) &&
                        !string.IsNullOrWhiteSpace(x.WoNo) &&
                        x.StartDate != default &&
                        x.EndDate != default)
            .ToList();

        if (flattenedItems.Count == 0)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "No valid production plan items found.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var import = new ProductionPlanImport
        {
            FileName = request.FileName.Trim(),
            UploadedBy = string.IsNullOrWhiteSpace(uploadedBy) ? "unknown" : uploadedBy.Trim(),
            UploadedAt = DateTime.UtcNow,
            StartDate = request.StartDate.Value,
            StartEnd = request.StartEnd.Value,
            TotalItems = flattenedItems.Count
        };

        _db.ProductionPlanImports.Add(import);
        await _db.SaveChangesAsync(cancellationToken);

        foreach (var item in flattenedItems)
        {
            item.ProductionPlanImportId = import.Id;
        }

        _db.ProductionPlanItems.AddRange(flattenedItems);
        await _db.SaveChangesAsync(cancellationToken);

        var revision = CreateRevision(
            import.Id,
            1,
            import.FileName,
            import.StartDate,
            import.StartEnd,
            import.TotalItems,
            uploadedBy,
            "Initial upload",
            flattenedItems.Count);

        _db.ProductionPlanImportRevisions.Add(revision);
        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult<ProductionPlanSaveResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanSaveResponseDto
            {
                ImportId = import.Id,
                RevisionNo = revision.RevisionNo,
                TotalItems = flattenedItems.Count,
                FileName = import.FileName
            });
    }

    public async Task<ServiceResult<ProductionPlanSaveResponseDto>> UpdateProductionPlanAsync(
        int importId,
        ProductionPlanSaveRequestDto request,
        string uploadedBy,
        CancellationToken cancellationToken = default)
    {
        if (importId <= 0)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "ImportId is required.");
        }

        if (request == null)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Request is required.");
        }

        if (string.IsNullOrWhiteSpace(request.FileName))
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "FileName is required.");
        }

        if (!request.StartDate.HasValue || !request.StartEnd.HasValue)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "StartDate and StartEnd are required.");
        }

        if (request.StartDate > request.StartEnd)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "StartDate cannot be later than StartEnd.");
        }

        if (request.Models == null || request.Models.Count == 0)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "No production plan items to save.");
        }

        var import = await _db.ProductionPlanImports
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.Id == importId, cancellationToken);

        if (import == null)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"Production plan import {importId} was not found.");
        }

        var flattenedItems = request.Models
            .SelectMany(modelGroup => modelGroup.Items.Select(item => new ProductionPlanItem
            {
                Line = item.Line?.Trim() ?? string.Empty,
                Model = string.IsNullOrWhiteSpace(item.Model) ? modelGroup.Model?.Trim() ?? string.Empty : item.Model.Trim(),
                WoNo = item.WorkOrderNo?.Trim() ?? string.Empty,
                WorkOrderSortKey = item.WorkOrderSortKey,
                StartDate = item.StartDate ?? default,
                EndDate = item.EndDate ?? default,
                PriorityRank = item.PriorityRank
            }))
            .Where(x => !string.IsNullOrWhiteSpace(x.Line) &&
                        !string.IsNullOrWhiteSpace(x.Model) &&
                        !string.IsNullOrWhiteSpace(x.WoNo) &&
                        x.StartDate != default &&
                        x.EndDate != default)
            .ToList();

        if (flattenedItems.Count == 0)
        {
            return new ServiceResult<ProductionPlanSaveResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "No valid production plan items found.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);

        var nextRevisionNo = await _db.ProductionPlanImportRevisions
            .Where(x => x.ProductionPlanImportId == import.Id)
            .Select(x => (int?)x.RevisionNo)
            .MaxAsync(cancellationToken) ?? 0;

        import.FileName = request.FileName.Trim();
        import.UploadedBy = string.IsNullOrWhiteSpace(uploadedBy) ? "unknown" : uploadedBy.Trim();
        import.UploadedAt = DateTime.UtcNow;
        import.StartDate = request.StartDate.Value;
        import.StartEnd = request.StartEnd.Value;
        import.TotalItems = flattenedItems.Count;

        var existingRevisions = await _db.ProductionPlanImportRevisions
            .Where(x => x.ProductionPlanImportId == import.Id && x.IsCurrent)
            .ToListAsync(cancellationToken);

        foreach (var existingRevision in existingRevisions)
        {
            existingRevision.IsCurrent = false;
        }

        if (existingRevisions.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        _db.ProductionPlanItems.RemoveRange(import.Items);
        await _db.SaveChangesAsync(cancellationToken);

        foreach (var item in flattenedItems)
        {
            item.ProductionPlanImportId = import.Id;
        }

        _db.ProductionPlanItems.AddRange(flattenedItems);
        await _db.SaveChangesAsync(cancellationToken);

        await SyncAppLinesAsync(flattenedItems, cancellationToken);

        var revision = CreateRevision(
            import.Id,
            nextRevisionNo + 1,
            import.FileName,
            import.StartDate,
            import.StartEnd,
            import.TotalItems,
            uploadedBy,
            "Plan updated",
            flattenedItems.Count);

        _db.ProductionPlanImportRevisions.Add(revision);
        await _db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new ServiceResult<ProductionPlanSaveResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanSaveResponseDto
            {
                ImportId = import.Id,
                RevisionNo = revision.RevisionNo,
                TotalItems = flattenedItems.Count,
                FileName = import.FileName
            });
    }

    private async Task<int> SyncAppLinesAsync(
        IReadOnlyCollection<ProductionPlanItem> items,
        CancellationToken cancellationToken)
    {
        var lineNames = items
            .Select(x => x.Line?.Trim())
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (lineNames.Count == 0)
        {
            return 0;
        }

        var existingLineNames = await _db.AppLines
            .AsNoTracking()
            .Select(x => x.LineName)
            .ToListAsync(cancellationToken);

        var existingLineNameSet = existingLineNames.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;

        var newLines = lineNames
            .Where(line => !existingLineNameSet.Contains(line))
            .Select(line => new AppLine { LineName = line, CreatedAt = now })
            .ToList();

        if (newLines.Count == 0)
        {
            return 0;
        }

        _db.AppLines.AddRange(newLines);
        await _db.SaveChangesAsync(cancellationToken);
        return newLines.Count;
    }

    public async Task<ServiceResult<ProductionPlanRevisionListResponseDto>> GetProductionPlanRevisionsAsync(
        int importId,
        CancellationToken cancellationToken = default)
    {
        if (importId <= 0)
        {
            return new ServiceResult<ProductionPlanRevisionListResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: "ImportId is required.");
        }

        var import = await _db.ProductionPlanImports
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == importId, cancellationToken);

        if (import == null)
        {
            return new ServiceResult<ProductionPlanRevisionListResponseDto>(
                ServiceResultType.NotFound,
                ErrorMessage: $"Production plan import {importId} was not found.");
        }

        var revisions = await _db.ProductionPlanImportRevisions
            .AsNoTracking()
            .Where(x => x.ProductionPlanImportId == importId)
            .OrderByDescending(x => x.RevisionNo)
            .Select(x => new ProductionPlanRevisionDto
            {
                Id = x.Id,
                ProductionPlanImportId = x.ProductionPlanImportId,
                RevisionNo = x.RevisionNo,
                UpdatedBy = x.UpdatedBy,
                UpdatedAt = x.UpdatedAt,
                Remark = x.Remark,
                ChangeCount = x.ChangeCount,
                IsCurrent = x.IsCurrent,
                FileName = x.FileName,
                StartDate = x.StartDate,
                StartEnd = x.StartEnd,
                TotalItems = x.TotalItems
            })
            .ToListAsync(cancellationToken);

        return new ServiceResult<ProductionPlanRevisionListResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanRevisionListResponseDto
            {
                ImportId = import.Id,
                FileName = import.FileName,
                Revisions = revisions
            });
    }

    public async Task<ServiceResult<ProductionPlanPreviewResponseDto>> GetProductionPlansByModelAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? search,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var orderedItems = await GetOrderedItemsAsync(startDate, endDate, importId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            orderedItems = orderedItems
                .Where(x =>
                    x.Model.Contains(keyword, StringComparison.OrdinalIgnoreCase) ||
                    x.WorkOrderNo.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var modelGroups = BuildModelGroups(orderedItems);
        var pagedModelGroups = Paginate(modelGroups, page, pageSize);
        var responseImportId = importId ?? ResolveSingleImportId(orderedItems);

        return new ServiceResult<ProductionPlanPreviewResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanPreviewResponseDto
            {
                ImportId = responseImportId,
                RevisionNo = await ResolveRevisionNoAsync(responseImportId, cancellationToken),
                StartDate = startDate,
                StartEnd = endDate,
                Page = page,
                PageSize = pageSize,
                Total = modelGroups.Count,
                Models = pagedModelGroups
            });
    }

    public async Task<ServiceResult<ProductionPlanByDayResponseDto>> GetProductionPlansByDayAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var targetStartDate = startDate;
        var targetEndDate = endDate;

        if (targetStartDate.HasValue && !targetEndDate.HasValue)
        {
            targetEndDate = targetStartDate;
        }
        else if (!targetStartDate.HasValue && targetEndDate.HasValue)
        {
            targetStartDate = targetEndDate;
        }

        var orderedItems = await GetOrderedItemsForDayViewAsync(targetStartDate, targetEndDate, importId, cancellationToken);

        var dayGroups = orderedItems
            .GroupBy(x => x.StartDate)
            .OrderBy(g => g.Key)
            .Select(dayGroup => new ProductionPlanDayGroupDto
            {
                ImportId = ResolveSingleImportId(dayGroup),
                StartDate = dayGroup.Key,
                Total = dayGroup.Count(),
                Models = BuildModelGroups(dayGroup.ToList())
            })
            .ToList();
        var pagedDayGroups = Paginate(dayGroups, page, pageSize);
        var responseImportId = importId ?? ResolveSingleImportId(orderedItems);

        return new ServiceResult<ProductionPlanByDayResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanByDayResponseDto
            {
                ImportId = responseImportId,
                RevisionNo = await ResolveRevisionNoAsync(responseImportId, cancellationToken),
                StartDate = targetStartDate,
                StartEnd = targetEndDate,
                Page = page,
                PageSize = pageSize,
                Total = dayGroups.Count,
                Days = pagedDayGroups
            });
    }

    public async Task<ServiceResult<ProductionPlanByLineResponseDto>> GetProductionPlansByLineAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? line,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var orderedItems = await GetOrderedItemsAsync(startDate, endDate, importId, cancellationToken);

        if (!string.IsNullOrWhiteSpace(line))
        {
            var normalizedLine = line.Trim();
            orderedItems = orderedItems
                .Where(x => string.Equals(x.Line, normalizedLine, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        var lineGroups = orderedItems
            .GroupBy(x => x.Line, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Min(x => x.StartDate))
            .ThenBy(g => g.Min(x => x.WorkOrderSortKey))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(lineGroup => new ProductionPlanLineGroupDto
            {
                ImportId = ResolveSingleImportId(lineGroup),
                Line = lineGroup.Key,
                Total = lineGroup.Count(),
                FirstStartDate = lineGroup.Min(x => x.StartDate),
                LastEndDate = lineGroup.Max(x => x.EndDate),
                Models = BuildModelGroups(lineGroup.ToList())
            })
            .ToList();
        var pagedLineGroups = Paginate(lineGroups, page, pageSize);
        var responseImportId = importId ?? ResolveSingleImportId(orderedItems);

        return new ServiceResult<ProductionPlanByLineResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanByLineResponseDto
            {
                ImportId = responseImportId,
                RevisionNo = await ResolveRevisionNoAsync(responseImportId, cancellationToken),
                StartDate = startDate,
                StartEnd = endDate,
                Page = page,
                PageSize = pageSize,
                Total = lineGroups.Count,
                Lines = pagedLineGroups
            });
    }

    public async Task<ServiceResult<ProductionPlanPriorityResponseDto>> GetProductionPlansByPriorityAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var orderedItems = await GetOrderedItemsAsync(startDate, endDate, importId, cancellationToken);
        var pagedItems = Paginate(orderedItems, page, pageSize);
        var responseImportId = importId ?? ResolveSingleImportId(orderedItems);

        return new ServiceResult<ProductionPlanPriorityResponseDto>(
            ServiceResultType.Success,
            new ProductionPlanPriorityResponseDto
            {
                ImportId = responseImportId,
                RevisionNo = await ResolveRevisionNoAsync(responseImportId, cancellationToken),
                StartDate = startDate,
                StartEnd = endDate,
                Page = page,
                PageSize = pageSize,
                Total = orderedItems.Count,
                Items = pagedItems
            });
    }

    private static List<ProductionPlanPreviewItemDto> ExtractItems(
        IXLWorksheet worksheet,
        WorksheetAnalysis analysis,
        DateOnly? windowStart,
        DateOnly? windowEnd)
    {
        var items = new List<ProductionPlanPreviewItemDto>();
        var startRow = Math.Max(analysis.HeaderRow, analysis.DateHeaderRow) + 1;
        var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? startRow;

        for (var rowNumber = startRow; rowNumber <= lastRow; rowNumber++)
        {
            var row = worksheet.Row(rowNumber);
            var line = GetCellText(row.Cell(analysis.LineColumn));
            var model = GetCellText(row.Cell(analysis.ModelColumn));
            var workOrderNo = GetCellText(row.Cell(analysis.WorkOrderColumn));

            if (string.IsNullOrWhiteSpace(line) &&
                string.IsNullOrWhiteSpace(model) &&
                string.IsNullOrWhiteSpace(workOrderNo))
            {
                continue;
            }

            var activeDates = new List<DateOnly>();
            foreach (var dateColumn in analysis.DateColumns)
            {
                var cell = row.Cell(dateColumn.Key);
                if (HasMeaningfulWork(cell))
                {
                    activeDates.Add(dateColumn.Value);
                }
            }

            if (activeDates.Count == 0)
            {
                continue;
            }

            var startDate = activeDates.Min();
            var endDate = activeDates.Max();

            if (!IsWithinWindow(startDate, endDate, windowStart, windowEnd))
            {
                continue;
            }

            items.Add(new ProductionPlanPreviewItemDto
            {
                Line = line,
                Model = model,
                WorkOrderNo = workOrderNo,
                WorkOrderSortKey = ExtractSortKey(workOrderNo),
                StartDate = startDate,
                EndDate = endDate
            });
        }

        return items;
    }

    private async Task<List<ProductionPlanPreviewItemDto>> GetOrderedItemsAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        CancellationToken cancellationToken)
    {
        var query = _db.ProductionPlanItems
            .AsNoTracking()
            .AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(x => x.StartDate >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(x => x.EndDate <= endDate.Value);
        }

        if (importId.HasValue && importId.Value > 0)
        {
            query = query.Where(x => x.ProductionPlanImportId == importId.Value);
        }

        var items = await query
            .Select(x => new ProductionPlanPreviewItemDto
            {
                ImportId = x.ProductionPlanImportId,
                Line = x.Line,
                Model = x.Model,
                WorkOrderNo = x.WoNo,
                WorkOrderSortKey = x.WorkOrderSortKey,
                StartDate = x.StartDate,
                EndDate = x.EndDate
            })
            .ToListAsync(cancellationToken);

        var orderedItems = items
            .OrderBy(x => x.StartDate)
            .ThenBy(x => x.EndDate)
            .ThenBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.WorkOrderSortKey)
            .ThenBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < orderedItems.Count; i++)
        {
            orderedItems[i].PriorityRank = i + 1;
        }

        return orderedItems;
    }

    private async Task<List<ProductionPlanPreviewItemDto>> GetOrderedItemsForDayViewAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        int? importId,
        CancellationToken cancellationToken)
    {
        var query = _db.ProductionPlanItems
            .AsNoTracking()
            .AsQueryable();

        if (startDate.HasValue)
        {
            query = query.Where(x => x.StartDate >= startDate.Value);
        }

        if (endDate.HasValue)
        {
            query = query.Where(x => x.StartDate <= endDate.Value);
        }

        if (importId.HasValue && importId.Value > 0)
        {
            query = query.Where(x => x.ProductionPlanImportId == importId.Value);
        }

        var items = await query
            .Select(x => new ProductionPlanPreviewItemDto
            {
                ImportId = x.ProductionPlanImportId,
                Line = x.Line,
                Model = x.Model,
                WorkOrderNo = x.WoNo,
                WorkOrderSortKey = x.WorkOrderSortKey,
                StartDate = x.StartDate,
                EndDate = x.EndDate
            })
            .ToListAsync(cancellationToken);

        var orderedItems = items
            .OrderBy(x => x.StartDate)
            .ThenBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.WorkOrderSortKey)
            .ThenBy(x => x.EndDate)
            .ThenBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < orderedItems.Count; i++)
        {
            orderedItems[i].PriorityRank = i + 1;
        }

        return orderedItems;
    }

    private static List<ProductionPlanPreviewModelGroupDto> BuildModelGroups(IEnumerable<ProductionPlanPreviewItemDto> items)
    {
        return items
            .GroupBy(x => x.Model, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Min(x => x.StartDate))
            .ThenBy(g => g.Min(x => x.WorkOrderSortKey))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(modelGroup =>
            {
                var orderedItems = modelGroup
                    .OrderBy(x => x.StartDate)
                    .ThenBy(x => x.WorkOrderSortKey)
                    .ThenBy(x => x.EndDate)
                    .ThenBy(x => x.WorkOrderNo, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new ProductionPlanPreviewModelGroupDto
                {
                    ImportId = ResolveSingleImportId(orderedItems),
                    Model = modelGroup.Key,
                    Total = orderedItems.Count,
                    FirstStartDate = orderedItems.Min(x => x.StartDate),
                    LastEndDate = orderedItems.Max(x => x.EndDate),
                    Items = orderedItems
                };
            })
            .ToList();
    }

    private static List<T> Paginate<T>(IReadOnlyList<T> items, int page, int pageSize)
    {
        var safePage = page < 1 ? 1 : page;
        var safePageSize = pageSize < 1 ? 20 : pageSize;
        return items
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToList();
    }

    private static ProductionPlanImportRevision CreateRevision(
        int importId,
        int revisionNo,
        string fileName,
        DateOnly startDate,
        DateOnly startEnd,
        int totalItems,
        string updatedBy,
        string? remark,
        int changeCount)
    {
        return new ProductionPlanImportRevision
        {
            ProductionPlanImportId = importId,
            RevisionNo = revisionNo,
            FileName = fileName,
            StartDate = startDate,
            StartEnd = startEnd,
            TotalItems = totalItems,
            UpdatedBy = string.IsNullOrWhiteSpace(updatedBy) ? "unknown" : updatedBy.Trim(),
            UpdatedAt = DateTime.UtcNow,
            Remark = remark,
            ChangeCount = changeCount,
            IsCurrent = true
        };
    }

    private static int? ResolveSingleImportId(IEnumerable<ProductionPlanPreviewItemDto> items)
    {
        var distinctImportIds = items
            .Select(x => x.ImportId)
            .Distinct()
            .Take(2)
            .ToList();

        if (distinctImportIds.Count != 1)
        {
            return null;
        }

        return distinctImportIds[0] > 0 ? distinctImportIds[0] : null;
    }

    private async Task<int?> ResolveRevisionNoAsync(int? importId, CancellationToken cancellationToken)
    {
        if (!importId.HasValue || importId.Value <= 0)
        {
            return null;
        }

        return await _db.ProductionPlanImportRevisions
            .AsNoTracking()
            .Where(x => x.ProductionPlanImportId == importId && x.IsCurrent)
            .Select(x => (int?)x.RevisionNo)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static bool IsWithinWindow(DateOnly startDate, DateOnly endDate, DateOnly? windowStart, DateOnly? windowEnd)
    {
        if (!windowStart.HasValue && !windowEnd.HasValue)
        {
            return true;
        }

        if (windowStart.HasValue && windowEnd.HasValue)
        {
            return startDate >= windowStart.Value && endDate <= windowEnd.Value;
        }

        if (windowStart.HasValue)
        {
            return endDate >= windowStart.Value;
        }

        return startDate <= windowEnd!.Value;
    }

    private static WorksheetAnalysisResult AnalyzeWorksheet(
        IXLWorksheet worksheet,
        DateOnly? windowStart,
        DateOnly? windowEnd)
    {
        var usedRange = worksheet.RangeUsed();
        if (usedRange == null)
        {
            return WorksheetAnalysisResult.Fail("Worksheet does not contain any data.");
        }

        var lastRow = usedRange.LastRow().RowNumber();
        var lastColumn = usedRange.LastColumn().ColumnNumber();
        var scanRows = Math.Min(25, lastRow);

        var headerRow = FindHeaderRow(worksheet, scanRows, lastColumn);
        if (headerRow == null)
        {
            return WorksheetAnalysisResult.Fail("Could not detect the header row for Line / Model / Work Order.");
        }

        var dateHeaderRow = FindDateHeaderRow(worksheet, scanRows, lastColumn);
        if (dateHeaderRow == null)
        {
            return WorksheetAnalysisResult.Fail("Could not detect the date header row.");
        }

        var lineColumn = FindHeaderColumn(worksheet.Row(headerRow.Value), LineHeaderCandidates);
        var modelColumn = FindHeaderColumn(worksheet.Row(headerRow.Value), ModelHeaderCandidates);
        var workOrderColumn = FindHeaderColumn(worksheet.Row(headerRow.Value), WorkOrderHeaderCandidates);

        if (lineColumn == null || modelColumn == null || workOrderColumn == null)
        {
            return WorksheetAnalysisResult.Fail("Could not detect Line / Model / Work Order columns.");
        }

        var allDateColumns = new SortedDictionary<int, DateOnly>();
        for (var col = 1; col <= lastColumn; col++)
        {
            var dateValue = TryGetDateOnly(worksheet.Cell(dateHeaderRow.Value, col));
            if (dateValue.HasValue)
            {
                allDateColumns[col] = dateValue.Value;
            }
        }

        var dateColumns = FilterDateColumns(GetBestContiguousDateColumns(allDateColumns), windowStart, windowEnd);
        if (dateColumns.Count == 0)
        {
            return WorksheetAnalysisResult.Fail("Could not detect any date columns.");
        }

        return WorksheetAnalysisResult.Ok(new WorksheetAnalysis(
            headerRow.Value,
            dateHeaderRow.Value,
            lineColumn.Value,
            modelColumn.Value,
            workOrderColumn.Value,
            dateColumns));
    }

    private static IReadOnlyDictionary<int, DateOnly> FilterDateColumns(
        IReadOnlyDictionary<int, DateOnly> dateColumns,
        DateOnly? windowStart,
        DateOnly? windowEnd)
    {
        if (!windowStart.HasValue && !windowEnd.HasValue)
        {
            return dateColumns;
        }

        return dateColumns
            .Where(pair =>
            {
                if (windowStart.HasValue && pair.Value < windowStart.Value)
                {
                    return false;
                }

                if (windowEnd.HasValue && pair.Value > windowEnd.Value)
                {
                    return false;
                }

                return true;
            })
            .ToDictionary(pair => pair.Key, pair => pair.Value);
    }

    private static IReadOnlyDictionary<int, DateOnly> GetBestContiguousDateColumns(
        IReadOnlyDictionary<int, DateOnly> dateColumns)
    {
        if (dateColumns.Count == 0)
        {
            return dateColumns;
        }

        var ordered = dateColumns
            .OrderBy(pair => pair.Key)
            .ToList();

        var bestStartIndex = 0;
        var bestLength = 1;
        var currentStartIndex = 0;

        for (var i = 1; i < ordered.Count; i++)
        {
            var previousColumn = ordered[i - 1].Key;
            var currentColumn = ordered[i].Key;

            if (currentColumn == previousColumn + 1)
            {
                var currentLength = i - currentStartIndex + 1;
                if (currentLength > bestLength)
                {
                    bestLength = currentLength;
                    bestStartIndex = currentStartIndex;
                }
            }
            else
            {
                currentStartIndex = i;
            }
        }

        var bestBlock = ordered
            .Skip(bestStartIndex)
            .Take(bestLength)
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        return bestBlock.Count >= 2 ? bestBlock : dateColumns;
    }

    private static int? FindHeaderRow(IXLWorksheet worksheet, int scanRows, int lastColumn)
    {
        var bestRow = (int?)null;
        var bestScore = 0;

        for (var row = 1; row <= scanRows; row++)
        {
            var score = 0;
            var range = worksheet.Row(row).Cells(1, lastColumn);
            foreach (var cell in range)
            {
                var text = Normalize(cell.GetString());
                if (IsHeaderMatch(text, LineHeaderCandidates) ||
                    IsHeaderMatch(text, ModelHeaderCandidates) ||
                    IsHeaderMatch(text, WorkOrderHeaderCandidates))
                {
                    score++;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestRow = row;
            }
        }

        return bestScore >= 2 ? bestRow : null;
    }

    private static int? FindDateHeaderRow(IXLWorksheet worksheet, int scanRows, int lastColumn)
    {
        var bestRow = (int?)null;
        var bestScore = 0;

        for (var row = 1; row <= scanRows; row++)
        {
            var score = 0;
            for (var col = 1; col <= lastColumn; col++)
            {
                if (TryGetDateOnly(worksheet.Cell(row, col)).HasValue)
                {
                    score++;
                }
            }

            if (score > bestScore)
            {
                bestScore = score;
                bestRow = row;
            }
        }

        return bestScore >= 2 ? bestRow : null;
    }

    private static int? FindHeaderColumn(IXLRow row, IReadOnlyCollection<string> candidates)
    {
        foreach (var cell in row.Cells())
        {
            var text = Normalize(cell.GetString());
            if (IsHeaderMatch(text, candidates))
            {
                return cell.Address.ColumnNumber;
            }
        }

        return null;
    }

    private static bool IsHeaderMatch(string actual, IReadOnlyCollection<string> candidates)
    {
        if (string.IsNullOrWhiteSpace(actual))
        {
            return false;
        }

        return candidates.Any(candidate =>
        {
            var normalizedCandidate = Normalize(candidate);
            return actual == normalizedCandidate || actual.Contains(normalizedCandidate, StringComparison.OrdinalIgnoreCase);
        });
    }

    private static bool HasMeaningfulWork(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return false;
        }

        if (cell.DataType == XLDataType.Number)
        {
            return cell.GetDouble() > 0;
        }

        var text = cell.GetString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        if (text is "-" or "." or ":" or "0")
        {
            return false;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) && amount > 0;
    }

    private static DateOnly? TryGetDateOnly(IXLCell cell)
    {
        if (cell.IsEmpty())
        {
            return null;
        }

        if (cell.DataType == XLDataType.DateTime)
        {
            return DateOnly.FromDateTime(cell.GetDateTime());
        }

        if (cell.DataType == XLDataType.Number && cell.Style.DateFormat.Format.Length > 0)
        {
            try
            {
                return DateOnly.FromDateTime(cell.GetDateTime());
            }
            catch
            {
                // ignore and fall through to string parsing
            }
        }

        var text = cell.GetString().Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var cultures = new[] { CultureInfo.InvariantCulture, CultureInfo.CurrentCulture, new CultureInfo("en-US") };
        foreach (var culture in cultures)
        {
            if (DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var parsed))
            {
                return DateOnly.FromDateTime(parsed);
            }
        }

        return null;
    }

    private static long ExtractSortKey(string? workOrderNo)
    {
        if (string.IsNullOrWhiteSpace(workOrderNo))
        {
            return long.MaxValue;
        }

        var digits = new string(workOrderNo.Where(char.IsDigit).ToArray());
        return long.TryParse(digits, out var value) ? value : long.MaxValue;
    }

    private static string GetCellText(IXLCell cell)
    {
        return cell.GetString().Trim();
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return new string(value
            .Trim()
            .ToLowerInvariant()
            .Where(ch => !char.IsWhiteSpace(ch) && ch != '_' && ch != '-' && ch != '.')
            .ToArray());
    }

    private static bool IsSupportedExcelFile(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return extension.Equals(".xlsx", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".xlsm", StringComparison.OrdinalIgnoreCase);
    }

    private sealed record WorksheetAnalysis(
        int HeaderRow,
        int DateHeaderRow,
        int LineColumn,
        int ModelColumn,
        int WorkOrderColumn,
        IReadOnlyDictionary<int, DateOnly> DateColumns);

    private sealed record WorksheetAnalysisResult(bool IsValid, WorksheetAnalysis? Value, string? ErrorMessage)
    {
        public static WorksheetAnalysisResult Ok(WorksheetAnalysis value) => new(true, value, null);

        public static WorksheetAnalysisResult Fail(string errorMessage) => new(false, null, errorMessage);
    }
}
