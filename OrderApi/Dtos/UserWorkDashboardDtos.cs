namespace OrderApi.Dtos;

public class UserWorkRoleDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalWorkSegments { get; set; }
    public List<UserWorkRoleSummaryDto> Roles { get; set; } = [];
}

public class UserWorkRoleSummaryDto
{
    public string RoleGroup { get; set; } = string.Empty;
    public int ActiveUsers { get; set; }
    public int TotalCount { get; set; }
    public int OnTimeCount { get; set; }
    public int LateCount { get; set; }
    public int PendingCount { get; set; }
    public List<UserWorkMetricSummaryDto> Metrics { get; set; } = [];
}

public class UserWorkMetricSummaryDto
{
    public string MetricType { get; set; } = string.Empty;
    public int ActiveUsers { get; set; }
    public int TotalCount { get; set; }
    public int OnTimeCount { get; set; }
    public int LateCount { get; set; }
    public int PendingCount { get; set; }
    public int? AvgDurationSeconds { get; set; }
    public List<UserWorkUserSummaryDto> Users { get; set; } = [];
}

public class UserWorkUserSummaryDto
{
    public string UserAuthUserKey { get; set; } = string.Empty;
    public string UserDisplayName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public int OnTimeCount { get; set; }
    public int LateCount { get; set; }
    public int PendingCount { get; set; }
    public int? AvgDurationSeconds { get; set; }
}
