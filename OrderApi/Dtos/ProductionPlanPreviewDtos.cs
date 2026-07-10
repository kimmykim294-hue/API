namespace OrderApi.Dtos;

public class ProductionPlanPreviewResponseDto
{
    public int? ImportId { get; set; }

    public int? RevisionNo { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? StartEnd { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public int Total { get; set; }

    public List<ProductionPlanPreviewModelGroupDto> Models { get; set; } = new();
}

public class ProductionPlanByDayResponseDto
{
    public int? ImportId { get; set; }

    public int? RevisionNo { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? StartEnd { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public int Total { get; set; }

    public List<ProductionPlanDayGroupDto> Days { get; set; } = new();
}

public class ProductionPlanByLineResponseDto
{
    public int? ImportId { get; set; }

    public int? RevisionNo { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? StartEnd { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public int Total { get; set; }

    public List<ProductionPlanLineGroupDto> Lines { get; set; } = new();
}

public class ProductionPlanDayGroupDto
{
    public int? ImportId { get; set; }

    public DateOnly StartDate { get; set; }

    public string DayText => StartDate.ToString("dd MMM");

    public int Total { get; set; }

    public List<ProductionPlanPreviewModelGroupDto> Models { get; set; } = new();
}

public class ProductionPlanLineGroupDto
{
    public int? ImportId { get; set; }

    public string Line { get; set; } = string.Empty;

    public int Total { get; set; }

    public List<ProductionPlanPreviewModelGroupDto> Models { get; set; } = new();

    public DateOnly? FirstStartDate { get; set; }

    public DateOnly? LastEndDate { get; set; }

    public string DateRangeText => FirstStartDate.HasValue && LastEndDate.HasValue
        ? $"{FirstStartDate:dd MMM} - {LastEndDate:dd MMM}"
        : string.Empty;
}

public class ProductionPlanPriorityResponseDto
{
    public int? ImportId { get; set; }

    public int? RevisionNo { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? StartEnd { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;

    public int Total { get; set; }

    public List<ProductionPlanPreviewItemDto> Items { get; set; } = new();
}

public class ProductionPlanPreviewModelGroupDto
{
    public int? ImportId { get; set; }

    public string Model { get; set; } = string.Empty;

    public int Total { get; set; }

    public List<ProductionPlanPreviewItemDto> Items { get; set; } = new();

    public DateOnly? FirstStartDate { get; set; }

    public DateOnly? LastEndDate { get; set; }

    public string DateRangeText => FirstStartDate.HasValue && LastEndDate.HasValue
        ? $"{FirstStartDate:dd MMM} - {LastEndDate:dd MMM}"
        : string.Empty;
}

public class ProductionPlanPreviewItemDto
{
    public int? ImportId { get; set; }

    public int PriorityRank { get; set; }

    public string Line { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string WorkOrderNo { get; set; } = string.Empty;

    public long WorkOrderSortKey { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public string DateRangeText => $"{StartDate:dd MMM} - {EndDate:dd MMM}";
}

public class ProductionPlanSaveRequestDto
{
    public string FileName { get; set; } = string.Empty;

    public DateOnly? StartDate { get; set; }

    public DateOnly? StartEnd { get; set; }

    public List<ProductionPlanSaveModelGroupRequestDto> Models { get; set; } = new();
}

public class ProductionPlanSaveModelGroupRequestDto
{
    public string Model { get; set; } = string.Empty;

    public List<ProductionPlanSaveItemRequestDto> Items { get; set; } = new();
}

public class ProductionPlanSaveItemRequestDto
{
    public int PriorityRank { get; set; }

    public string Line { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string WorkOrderNo { get; set; } = string.Empty;

    public long WorkOrderSortKey { get; set; }

    public DateOnly? StartDate { get; set; }

    public DateOnly? EndDate { get; set; }
}

public class ProductionPlanSaveResponseDto
{
    public int ImportId { get; set; }

    public int RevisionNo { get; set; }

    public int TotalItems { get; set; }

    public string FileName { get; set; } = string.Empty;
}

public class ProductionPlanRevisionDto
{
    public int Id { get; set; }

    public int ProductionPlanImportId { get; set; }

    public int RevisionNo { get; set; }

    public string UpdatedBy { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }

    public string? Remark { get; set; }

    public int ChangeCount { get; set; }

    public bool IsCurrent { get; set; }

    public string FileName { get; set; } = string.Empty;

    public DateOnly StartDate { get; set; }

    public DateOnly StartEnd { get; set; }

    public int TotalItems { get; set; }
}

public class ProductionPlanRevisionListResponseDto
{
    public int ImportId { get; set; }

    public string FileName { get; set; } = string.Empty;

    public List<ProductionPlanRevisionDto> Revisions { get; set; } = new();
}
