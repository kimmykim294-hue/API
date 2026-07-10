using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OrderApi.Dtos;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Interfaces;
using Microsoft.Extensions.Options;

namespace OrderApi.Services.Implementations;

public class DashboardEmailDeliveryService : IDashboardEmailDeliveryService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly AppDbContext _context;
    private readonly IDashboardService _dashboardService;
    private readonly IEmailService _emailService;
    private readonly IOptionsMonitor<DashboardEmailSettings> _settings;
    private readonly ILogger<DashboardEmailDeliveryService> _logger;

    public DashboardEmailDeliveryService(
        AppDbContext context,
        IDashboardService dashboardService,
        IEmailService emailService,
        IOptionsMonitor<DashboardEmailSettings> settings,
        ILogger<DashboardEmailDeliveryService> logger)
    {
        _context = context;
        _dashboardService = dashboardService;
        _emailService = emailService;
        _settings = settings;
        _logger = logger;
    }

    public async Task<DashboardEmailSendResult> SendDailyOverviewAsync(
        DateOnly? reportDate = null,
        CancellationToken cancellationToken = default)
    {
        var settings = _settings.CurrentValue;
        var toEmails = await ResolveToEmailsAsync(settings, cancellationToken);
        var targetDate = reportDate ?? GetBangkokToday().AddDays(-Math.Max(0, settings.ReportLagDays));
        var trendDays = Math.Max(1, settings.TrendDays);
        var trendStartDate = targetDate.AddDays(-(trendDays - 1));

        var dailyOverview = await _dashboardService.GetOrderOverviewAsync(targetDate, targetDate);
        var userActivity = await _dashboardService.GetUserActivityTodayAsync(targetDate);
        var lineDashboard = await _dashboardService.GetOrderLineDashboardAsync(targetDate, targetDate);
        var shipmentDashboard = await _dashboardService.GetOrderShipmentDashboardAsync(targetDate, targetDate);
        var transportModeDashboard = await _dashboardService.GetOrderShipmentTransportModeDashboardAsync(targetDate, targetDate);
        var cancelDashboard = await _dashboardService.GetOrderCancelDashboardAsync(
            targetDate,
            targetDate,
            includeDailyCancelOrders: true);
        var trendOverview = trendDays > 1
            ? await _dashboardService.GetOrderOverviewAsync(trendStartDate, targetDate)
            : dailyOverview;

        var subject = $"{settings.SubjectPrefix} - {targetDate:yyyy-MM-dd}";
        var bodyHtml = BuildHtmlReport(
            targetDate,
            dailyOverview,
            userActivity,
            lineDashboard,
            shipmentDashboard,
            transportModeDashboard,
            cancelDashboard,
            trendOverview);

        await _emailService.SendEmailAsync(
            toEmails,
            subject,
            bodyHtml,
            settings.CcEmails,
            cancellationToken);

        _logger.LogInformation("Dashboard email delivery completed for {ReportDate}.", targetDate);

        return new DashboardEmailSendResult(
            targetDate,
            subject,
            toEmails,
            settings.CcEmails,
            DateTime.UtcNow);
    }

    private async Task<string> ResolveToEmailsAsync(
        DashboardEmailSettings settings,
        CancellationToken cancellationToken)
    {
        var emails = SplitEmails(settings.ToEmails).ToList();

        if (settings.SendToSupervisors)
        {
            var supervisorUsers = await _context.AppUsers
                .AsNoTracking()
                .Where(x => x.IsActive)
                .Select(x => new { x.AuthUserKey, x.RoleName })
                .ToListAsync(cancellationToken);

            var supervisorEmails = supervisorUsers
                .Where(x => AccessRoles.IsSupervisor(x.RoleName))
                .Select(x => BuildEmailFromAuthUserKey(x.AuthUserKey, settings.SupervisorEmailDomain))
                .Where(x => !string.IsNullOrWhiteSpace(x));

            emails.AddRange(supervisorEmails!);
        }

        var distinctEmails = emails
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (distinctEmails.Count == 0)
        {
            throw new InvalidOperationException("Dashboard email has no recipients. Configure DashboardEmail:ToEmails or enable DashboardEmail:SendToSupervisors.");
        }

        return string.Join(';', distinctEmails);
    }

    private static IEnumerable<string> SplitEmails(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return [];
        }

        return input.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string? BuildEmailFromAuthUserKey(string? authUserKey, string emailDomain)
    {
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        var value = authUserKey.Trim();
        if (value.Contains('@'))
        {
            return value;
        }

        var slashIndex = value.LastIndexOf('\\');
        if (slashIndex >= 0 && slashIndex < value.Length - 1)
        {
            value = value[(slashIndex + 1)..];
        }

        var domain = string.IsNullOrWhiteSpace(emailDomain)
            ? "deltaww.com"
            : emailDomain.Trim().TrimStart('@');

        return $"{value}@{domain}";
    }

    private static string BuildHtmlReport(
        DateOnly reportDate,
        OrderOverviewDashboardDto dailyOverview,
        UserActivityTodayDashboardDto userActivity,
        OrderLineDashboardDto lineDashboard,
        OrderShipmentDashboardDto shipmentDashboard,
        OrderShipmentTransportModeDashboardDto transportModeDashboard,
        OrderCancelDashboardDto cancelDashboard,
        OrderOverviewDashboardDto trendOverview)
    {
        var completionRate = Percent(dailyOverview.CompletedOnTime + dailyOverview.CompletedLate, dailyOverview.TotalOrders);
        var onTimeRate = Percent(dailyOverview.CompletedOnTime, dailyOverview.TotalOrders);
        var cancelRate = Percent(dailyOverview.CancelOrders, dailyOverview.TotalOrders);
        var topUsers = userActivity.Users
            .OrderByDescending(x => x.ActionCount)
            .ThenByDescending(x => x.OrderCount)
            .Take(10)
            .ToList();
        var topCancelUsers = userActivity.Users
            .Where(x => x.CancelledOrders > 0)
            .OrderByDescending(x => x.CancelledOrders)
            .ThenByDescending(x => x.ActionCount)
            .Take(10)
            .ToList();
        var topLines = lineDashboard.Lines
            .OrderByDescending(x => x.TotalOrders)
            .Take(10)
            .ToList();
        var topTransportModes = transportModeDashboard.DailyTransportModes
            .SelectMany(x => x.TransportModes)
            .GroupBy(x => x.TransportMode)
            .Select(x => new
            {
                TransportMode = x.Key,
                TotalShipments = x.Sum(y => y.TotalShipments)
            })
            .OrderByDescending(x => x.TotalShipments)
            .Take(10)
            .ToList();
        var topDeliveryBy = transportModeDashboard.DailyTransportModes
            .SelectMany(x => x.TransportModes)
            .SelectMany(x => x.DeliveryByBreakdown.Select(y => new
            {
                x.TransportMode,
                y.DeliveryBy,
                y.TotalShipments
            }))
            .Where(x => !string.IsNullOrWhiteSpace(x.DeliveryBy))
            .GroupBy(x => new { x.DeliveryBy, x.TransportMode })
            .Select(x => new
            {
                x.Key.DeliveryBy,
                x.Key.TransportMode,
                TotalShipments = x.Sum(y => y.TotalShipments)
            })
            .OrderByDescending(x => x.TotalShipments)
            .Take(10)
            .ToList();
        var topCancelReasons = (cancelDashboard.DailyCancelOrders ?? [])
            .GroupBy(x => string.IsNullOrWhiteSpace(x.Reason) ? "No reason" : x.Reason.Trim())
            .Select(x => new
            {
                Reason = x.Key,
                Count = x.Count()
            })
            .OrderByDescending(x => x.Count)
            .Take(10)
            .ToList();

        var sb = new StringBuilder();
        sb.Append("""
<!DOCTYPE html>
<html>
<head>
  <meta charset="utf-8" />
  <meta name="color-scheme" content="light" />
  <meta name="supported-color-schemes" content="light" />
  <style>
    body, table, td, div, p { font-family: Arial, Helvetica, sans-serif; }
    table { border-collapse: collapse; }
  </style>
</head>
<body bgcolor="#eef3f7" style="margin:0; padding:0; background-color:#eef3f7; color:#172033;">
<table role="presentation" width="100%" bgcolor="#eef3f7" style="width:100%; background-color:#eef3f7;">
<tr>
<td align="center" style="padding:24px 16px;">
<table role="presentation" width="1080" style="width:1080px; max-width:1080px;">
<tr><td>
""");

        sb.Append("<table role=\"presentation\" width=\"100%\" bgcolor=\"#123047\" style=\"width:100%; background-color:#123047; border-radius:8px;\"><tr><td style=\"padding:24px 28px;\">");
        sb.Append("<div style=\"margin:0; font-size:28px; line-height:1.2; font-weight:700; color:#ffffff;\">OMS Daily Operations Report</div>");
        sb.Append("<div style=\"margin-top:8px; color:#c9d6df; font-size:13px;\">Yesterday summary for ").Append(Html(reportDate.ToString("yyyy-MM-dd"))).Append("</div>");
        sb.Append("</td></tr></table>");

        sb.Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:separate; border-spacing:10px; margin:14px 0 8px;\"><tr>");
        AddCard(sb, "Total orders", dailyOverview.TotalOrders, "All orders created/active in report date");
        AddCard(sb, "Completion rate", completionRate, $"{dailyOverview.CompletedOnTime + dailyOverview.CompletedLate} completed", "good");
        AddCard(sb, "On-time rate", onTimeRate, $"{dailyOverview.CompletedOnTime} on time", "good");
        AddCard(sb, "Cancel rate", cancelRate, $"{dailyOverview.CancelOrders} cancelled", "danger");
        sb.Append("</tr><tr>");
        AddCard(sb, "Not complete", dailyOverview.OrdersNotComplete, "Pending after report date", "warn");
        AddCard(sb, "Shipments", shipmentDashboard.TotalShipments, $"{shipmentDashboard.AmrShipments} AMR / {shipmentDashboard.ManualShipments} manual / {shipmentDashboard.FleetShipments} fleet");
        AddCard(sb, "Active users", userActivity.UserCount, $"{userActivity.TotalActionCount} total actions");
        AddCard(sb, "Lines", lineDashboard.LineCount, $"{lineDashboard.TotalOrders} line orders");
        sb.Append("</tr></table>");

        AppendRankedBarChart(
            sb,
            "Top users by activity",
            topUsers.Select((x, index) => new BarChartRow(
                Label: DisplayUser(x),
                Value: x.ActionCount,
                Detail: $"{EmptyDash(x.DepartmentName)} | {x.OrderCount} orders | {x.CreatedOrders} created | {x.PreparedOrders} prepared | {x.CancelledOrders} cancelled",
                Rank: index + 1)),
            "#167f92");

        AppendRankedBarChart(
            sb,
            "Top lines by order volume",
            topLines.Select((x, index) => new BarChartRow(
                Label: EmptyDash(x.LineName),
                Value: x.TotalOrders,
                Detail: $"{x.OrdersPerDay:0.##} orders/day | {JoinStatusBreakdown(x.StatusBreakdown)}",
                Rank: index + 1)),
            "#2563eb");

        sb.Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:separate; border-spacing:0;\"><tr><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 8px 0 0;\">");
        AppendBarChart(
            sb,
            "Status breakdown",
            dailyOverview.StatusBreakdown
                .OrderByDescending(x => x.Count)
                .Select(x => new BarChartRow(
                    Label: x.Status,
                    Value: x.Count,
                    Detail: Percent(x.Count, dailyOverview.TotalOrders))),
            "#0f766e");
        sb.Append("</td><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 0 0 8px;\">");

        AppendBarChart(
            sb,
            "Delivery system split",
            dailyOverview.DeliverySplit
                .Where(x => x.Count > 0)
                .OrderByDescending(x => x.Count)
                .Select(x => new BarChartRow(
                    Label: x.DeliverySystem,
                    Value: x.Count,
                    Detail: Percent(x.Count, dailyOverview.TotalOrders))),
            "#7c3aed");
        sb.Append("</td></tr></table>");

        sb.Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:separate; border-spacing:0;\"><tr><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 8px 0 0;\">");
        AppendRankedBarChart(
            sb,
            "Top transport modes",
            topTransportModes.Select((x, index) => new BarChartRow(
                Label: EmptyDash(x.TransportMode),
                Value: x.TotalShipments,
                Detail: "shipments",
                Rank: index + 1)),
            "#0891b2");
        sb.Append("</td><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 0 0 8px;\">");

        AppendRankedBarChart(
            sb,
            "Top delivery owners",
            topDeliveryBy.Select((x, index) => new BarChartRow(
                Label: EmptyDash(x.DeliveryBy),
                Value: x.TotalShipments,
                Detail: $"{EmptyDash(x.TransportMode)} shipments",
                Rank: index + 1)),
            "#0d9488");
        sb.Append("</td></tr></table>");

        sb.Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:separate; border-spacing:0;\"><tr><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 8px 0 0;\">");
        AppendRankedBarChart(
            sb,
            "Top cancel users",
            topCancelUsers.Select((x, index) => new BarChartRow(
                Label: DisplayUser(x),
                Value: x.CancelledOrders,
                Detail: EmptyDash(x.DepartmentName),
                Rank: index + 1)),
            "#c2410c");
        sb.Append("</td><td width=\"50%\" style=\"width:50%; vertical-align:top; padding:0 0 0 8px;\">");

        AppendRankedBarChart(
            sb,
            "Top cancel reasons",
            topCancelReasons.Select((x, index) => new BarChartRow(
                Label: EmptyDash(x.Reason),
                Value: x.Count,
                Detail: "cancelled orders",
                Rank: index + 1)),
            "#b45309");
        sb.Append("</td></tr></table>");

        AppendTable(
            sb,
            $"Trend last {trendOverview.DailyTrend.Count} day(s)",
            new[] { "Date", "Total", "On time", "Late", "Not complete", "Cancel" },
            trendOverview.DailyTrend.Select(x => new[]
            {
                x.Date.ToString("yyyy-MM-dd"),
                x.TotalOrders.ToString(),
                x.CompletedOnTime.ToString(),
                x.CompletedLate.ToString(),
                x.OrdersNotComplete.ToString(),
                x.CancelOrders.ToString()
            }));

        sb.Append("<div style=\"color:#7a8699; font-size:12px; margin-top:18px;\">Generated automatically by OMS. Values are based on Bangkok timezone.</div>");

        sb.Append("""
</td></tr>
</table>
</td>
</tr>
</table>
</body>
</html>
""");

        return sb.ToString();
    }

    private static void AddCard(StringBuilder sb, string label, int value, string? note = null, string? tone = null)
        => AddCard(sb, label, value.ToString(), note, tone);

    private static void AddCard(StringBuilder sb, string label, string value, string? note = null, string? tone = null)
    {
        var accentColor = tone switch
        {
            "good" => "#15803d",
            "warn" => "#d97706",
            "danger" => "#c2410c",
            _ => "#167f92"
        };

        sb.Append("<td width=\"25%\" style=\"width:25%; vertical-align:top;\">")
            .Append("<table role=\"presentation\" width=\"100%\" bgcolor=\"#ffffff\" style=\"width:100%; background-color:#ffffff; border:1px solid #d9e2ea; border-left:5px solid ")
            .Append(accentColor)
            .Append("; border-radius:8px;\"><tr><td style=\"padding:14px 16px;\">")
            .Append("<div style=\"font-size:11px; color:#617083; text-transform:uppercase;\">")
            .Append(Html(label))
            .Append("</div><div style=\"font-size:28px; line-height:1.15; font-weight:700; margin-top:4px; color:#172033;\">")
            .Append(Html(value))
            .Append("</div>");

        if (!string.IsNullOrWhiteSpace(note))
        {
            sb.Append("<div style=\"font-size:12px; color:#66758a; margin-top:4px;\">").Append(Html(note)).Append("</div>");
        }

        sb.Append("</td></tr></table></td>");
    }

    private static void AppendTable(
        StringBuilder sb,
        string title,
        IReadOnlyList<string> headers,
        IEnumerable<string[]> rows)
    {
        var rowList = rows.ToList();
        var numericColumns = Enumerable.Range(0, headers.Count)
            .Where(index => rowList.Any(row =>
                row.Length > index &&
                (int.TryParse(row[index], out _) || row[index].EndsWith('%'))))
            .ToHashSet();

        sb.Append("<table role=\"presentation\" width=\"100%\" bgcolor=\"#ffffff\" style=\"width:100%; background-color:#ffffff; border:1px solid #d9e2ea; border-radius:8px; margin-top:20px;\">")
            .Append("<tr><td style=\"padding:18px;\">")
            .Append("<div style=\"margin:0 0 12px 0; font-size:18px; line-height:1.25; font-weight:700; color:#172033;\">")
            .Append(Html(title))
            .Append("</div><table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:collapse;\"><thead><tr>");

        for (var index = 0; index < headers.Count; index++)
        {
            var textAlign = numericColumns.Contains(index) ? "right" : "left";
            sb.Append("<th bgcolor=\"#f3f7fa\" style=\"background-color:#f3f7fa; color:#42526a; font-size:12px; text-transform:uppercase; border-bottom:1px solid #d9e2ea; padding:9px 10px; text-align:")
                .Append(textAlign)
                .Append(";\">")
                .Append(Html(headers[index]))
                .Append("</th>");
        }

        sb.Append("</tr></thead><tbody>");

        var anyRows = false;
        foreach (var row in rowList)
        {
            anyRows = true;
            sb.Append("<tr>");
            foreach (var cell in row)
            {
                var cellStyle = "border-bottom:1px solid #edf1f5; padding:9px 10px; font-size:13px; vertical-align:top; color:#172033;";
                if (int.TryParse(cell, out _) || cell.EndsWith('%'))
                {
                    cellStyle += " text-align:right; font-weight:700;";
                }

                if (cell.StartsWith('#'))
                {
                    cellStyle += " width:42px; color:#6b778c; font-weight:700;";
                }

                sb.Append("<td style=\"").Append(cellStyle).Append("\">").Append(Html(cell)).Append("</td>");
            }
            sb.Append("</tr>");
        }

        if (!anyRows)
        {
            sb.Append("<tr><td style=\"border-bottom:1px solid #edf1f5; padding:9px 10px; font-size:13px; color:#66758a;\" colspan=\"")
                .Append(headers.Count)
                .Append("\">No data</td></tr>");
        }

        sb.Append("</tbody></table></td></tr></table>");
    }

    private static void AppendRankedBarChart(
        StringBuilder sb,
        string title,
        IEnumerable<BarChartRow> rows,
        string accentColor)
    {
        AppendBarChart(sb, title, rows, accentColor, showRank: true);
    }

    private static void AppendBarChart(
        StringBuilder sb,
        string title,
        IEnumerable<BarChartRow> rows,
        string accentColor,
        bool showRank = false)
    {
        var chartRows = rows.ToList();
        var maxValue = Math.Max(1, chartRows.Count == 0 ? 1 : chartRows.Max(x => x.Value));

        sb.Append("<table role=\"presentation\" width=\"100%\" bgcolor=\"#ffffff\" style=\"width:100%; background-color:#ffffff; border:1px solid #d9e2ea; border-radius:8px; margin-top:20px;\">")
            .Append("<tr><td style=\"padding:18px;\">")
            .Append("<div style=\"margin:0 0 14px 0; font-size:18px; line-height:1.25; font-weight:700; color:#172033;\">")
            .Append(Html(title))
            .Append("</div>");

        if (chartRows.Count == 0)
        {
            sb.Append("<div style=\"font-size:13px; color:#66758a; padding:10px 0;\">No activity</div>");
            sb.Append("</td></tr></table>");
            return;
        }

        sb.Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:collapse;\">");

        foreach (var row in chartRows)
        {
            var widthPercent = row.Value <= 0
                ? 0
                : Math.Clamp((int)Math.Round((decimal)row.Value / maxValue * 100), 4, 100);
            var restPercent = 100 - widthPercent;
            var label = showRank && row.Rank.HasValue
                ? $"#{row.Rank.Value} {row.Label}"
                : row.Label;

            sb.Append("<tr><td style=\"padding:8px 0 4px 0;\">")
                .Append("<table role=\"presentation\" width=\"100%\" style=\"width:100%; border-collapse:collapse;\"><tr>")
                .Append("<td style=\"font-size:13px; font-weight:700; color:#172033;\">")
                .Append(Html(label))
                .Append("</td><td align=\"right\" style=\"font-size:13px; font-weight:700; color:#172033; white-space:nowrap;\">")
                .Append(row.Value)
                .Append("</td></tr>");

            if (!string.IsNullOrWhiteSpace(row.Detail))
            {
                sb.Append("<tr><td colspan=\"2\" style=\"font-size:12px; color:#66758a; padding-top:2px;\">")
                    .Append(Html(row.Detail))
                    .Append("</td></tr>");
            }

            sb.Append("<tr><td colspan=\"2\" style=\"padding-top:7px;\">")
                .Append("<table role=\"presentation\" width=\"100%\" bgcolor=\"#edf3f7\" style=\"width:100%; background-color:#edf3f7; border-collapse:collapse; border-radius:4px;\"><tr>");

            if (widthPercent > 0)
            {
                sb.Append("<td width=\"")
                    .Append(widthPercent)
                    .Append("%\" bgcolor=\"")
                    .Append(accentColor)
                    .Append("\" style=\"width:")
                    .Append(widthPercent)
                    .Append("%; background-color:")
                    .Append(accentColor)
                    .Append("; height:10px; line-height:10px; font-size:1px;\">&nbsp;</td>");
            }

            if (restPercent > 0)
            {
                sb.Append("<td width=\"")
                    .Append(restPercent)
                    .Append("%\" style=\"width:")
                    .Append(restPercent)
                    .Append("%; height:10px; line-height:10px; font-size:1px;\">&nbsp;</td>");
            }

            sb.Append("</tr></table></td></tr></table>")
                .Append("</td></tr>");
        }

        sb.Append("</table></td></tr></table>");
    }

    private static string Html(string value) => WebUtility.HtmlEncode(value ?? string.Empty);

    private static string Percent(int value, int total)
        => total <= 0 ? "0%" : $"{(decimal)value / total:P1}";

    private static string Rank(int zeroBasedIndex) => $"#{zeroBasedIndex + 1}";

    private static string EmptyDash(string value)
        => string.IsNullOrWhiteSpace(value) ? "-" : value.Trim();

    private static string DisplayUser(UserActivityTodayUserDto user)
    {
        if (!string.IsNullOrWhiteSpace(user.DisplayName))
        {
            return user.DisplayName.Trim();
        }

        return EmptyDash(user.AuthUserKey);
    }

    private static string JoinStatusBreakdown(IEnumerable<OrderOverviewStatusCountDto> statuses)
    {
        var text = string.Join(
            ", ",
            statuses
                .OrderByDescending(x => x.Count)
                .Take(3)
                .Select(x => $"{x.Status}: {x.Count}"));

        return string.IsNullOrWhiteSpace(text) ? "-" : text;
    }

    private sealed record BarChartRow(string Label, int Value, string? Detail = null, int? Rank = null);

    private static DateOnly GetBangkokToday()
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));

    private static TimeZoneInfo ResolveBangkokTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
    }
}
