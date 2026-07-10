namespace OrderApi.Models;

public sealed record DashboardEmailSendResult(
    DateOnly ReportDate,
    string Subject,
    string ToEmails,
    string? CcEmails,
    DateTime SentAtUtc);
