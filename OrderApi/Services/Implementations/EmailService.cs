using System.Net;
using System.Net.Mail;
using System.Text;
using Microsoft.Extensions.Options;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class EmailService : IEmailService
{
    private readonly IOptionsMonitor<EmailSettings> _settings;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IOptionsMonitor<EmailSettings> settings, ILogger<EmailService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public async Task SendEmailAsync(
        string toEmails,
        string subject,
        string bodyHtml,
        string? ccEmails = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var settings = _settings.CurrentValue;
        using var client = new SmtpClient(settings.Host, settings.Port)
        {
            EnableSsl = settings.EnableSsl
        };

        if (!string.IsNullOrWhiteSpace(settings.EmailUserName))
        {
            client.Credentials = new NetworkCredential(settings.EmailUserName, settings.Password);
        }

        using var message = new MailMessage
        {
            From = new MailAddress(
                string.IsNullOrWhiteSpace(settings.EmailAddress) ? settings.EmailUserName : settings.EmailAddress,
                string.IsNullOrWhiteSpace(settings.DisplayName) ? "Order Dashboard" : settings.DisplayName),
            Subject = subject,
            Body = bodyHtml,
            IsBodyHtml = true,
            BodyEncoding = Encoding.UTF8,
            SubjectEncoding = Encoding.UTF8
        };

        AddRecipients(message.To, toEmails);

        if (!string.IsNullOrWhiteSpace(ccEmails))
        {
            AddRecipients(message.CC, ccEmails);
        }

        await client.SendMailAsync(message);

        _logger.LogInformation("Dashboard email sent. To: {To} CC: {Cc}", toEmails, ccEmails);
    }

    private void AddRecipients(MailAddressCollection list, string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        var emails = input.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var text in emails)
        {
            try
            {
                if (text.Contains('<') && text.Contains('>'))
                {
                    var open = text.IndexOf('<');
                    var close = text.IndexOf('>', open + 1);
                    if (open > 0 && close > open)
                    {
                        var name = text[..open].Trim('"', ' ');
                        var email = text[(open + 1)..close].Trim();
                        list.Add(new MailAddress(email, name));
                        continue;
                    }
                }

                list.Add(new MailAddress(text));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipped invalid email recipient: {Email}", text);
            }
        }
    }
}
