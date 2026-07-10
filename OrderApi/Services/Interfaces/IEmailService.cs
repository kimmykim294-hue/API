namespace OrderApi.Services.Interfaces;

public interface IEmailService
{
    Task SendEmailAsync(
        string toEmails,
        string subject,
        string bodyHtml,
        string? ccEmails = null,
        CancellationToken cancellationToken = default);
}
