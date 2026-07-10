using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderDailyOverviewDirtyQueueService : IOrderDailyOverviewDirtyQueueService
{
    private readonly AppDbContext _context;

    public OrderDailyOverviewDirtyQueueService(AppDbContext context)
    {
        _context = context;
    }

    public async Task EnqueueDateAsync(DateOnly summaryDate, CancellationToken cancellationToken = default)
    {
        await EnqueueDatesAsync(new[] { summaryDate }, cancellationToken);
    }

    public async Task EnqueueDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default)
    {
        var normalizedDates = summaryDates
            .Distinct()
            .ToList();

        if (normalizedDates.Count == 0)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var existingEntries = await _context.OrderDailyOverviewRefreshQueues
            .Where(x => normalizedDates.Contains(x.SummaryDate))
            .ToDictionaryAsync(x => x.SummaryDate, cancellationToken);

        foreach (var summaryDate in normalizedDates)
        {
            if (existingEntries.TryGetValue(summaryDate, out var existingEntry))
            {
                existingEntry.UpdatedAt = now;
                continue;
            }

            _context.OrderDailyOverviewRefreshQueues.Add(new OrderDailyOverviewRefreshQueue
            {
                SummaryDate = summaryDate,
                EnqueuedAt = now,
                UpdatedAt = now
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
