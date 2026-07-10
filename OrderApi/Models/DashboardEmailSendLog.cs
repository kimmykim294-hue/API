namespace OrderApi.Models;

public class DashboardEmailSendLog
{
    public int Id { get; set; }
    public DateOnly ScheduleDate { get; set; }
    public DateOnly ReportDate { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string ToEmails { get; set; } = string.Empty;
    public string? CcEmails { get; set; }
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
