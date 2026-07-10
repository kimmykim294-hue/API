namespace OrderApi.Models;

public class DashboardEmailSettings
{
    public bool Enabled { get; set; } = true;
    public string ToEmails { get; set; } = string.Empty;
    public string? CcEmails { get; set; }
    public bool SendToSupervisors { get; set; }
    public string SupervisorEmailDomain { get; set; } = "deltaww.com";
    public string SubjectPrefix { get; set; } = "Daily Dashboard";
    public int SendHour { get; set; } = 8;
    public int SendMinute { get; set; } = 0;
    public int ReportLagDays { get; set; } = 1;
    public int TrendDays { get; set; } = 7;
    public int PollSeconds { get; set; } = 30;
}
