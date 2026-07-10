using OrderApi.Domain;

namespace OrderApi.Services.Common;

public static class OrderTimingCalculator
{
    public const int ConfirmPreparingWindowMinutes = 30;
    private const int NonWipConfirmLeadDays = 1;
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();

    public static TimeToUseAlertState CalculateTimeToUseAlertState(
        DateTime? timeToUse,
        string? currentStatus,
        DateTime? completeAt)
    {
        if (!timeToUse.HasValue)
        {
            return TimeToUseAlertState.None;
        }

        var remaining = timeToUse.Value - DateTime.UtcNow;
        var minutesLeft = (int)Math.Floor(remaining.TotalMinutes);
        var normalizedStatus = currentStatus?.Trim() ?? string.Empty;

        if (TryParseOrderStatus(normalizedStatus, out var status) &&
            status is OrderStatus.COMPLETE)
        {
            if (completeAt.HasValue && completeAt.Value > timeToUse.Value)
            {
                return new TimeToUseAlertState(
                    null,
                    "LATE_COMPLETED",
                    false,
                    true,
                    completeAt.Value);
            }

            return new TimeToUseAlertState(
                null,
                "DONE",
                false,
                false,
                null);
        }

        if (TryParseOrderStatus(normalizedStatus, out status) &&
            (status is OrderStatus.CANCEL or OrderStatus.REJECT))
        {
            return new TimeToUseAlertState(
                null,
                "DONE",
                false,
                false,
                null);
        }

        if (remaining <= TimeSpan.Zero)
        {
            return new TimeToUseAlertState(
                minutesLeft,
                "LATE_NOW",
                true,
                false,
                timeToUse.Value);
        }

        if (remaining.TotalMinutes <= 10)
        {
            return new TimeToUseAlertState(
                minutesLeft,
                "WARNING_10",
                false,
                false,
                null);
        }

        if (remaining.TotalMinutes <= 20)
        {
            return new TimeToUseAlertState(
                minutesLeft,
                "WARNING_20",
                false,
                false,
                null);
        }

        return new TimeToUseAlertState(
            minutesLeft,
            "NORMAL",
            false,
            false,
            null);
    }

    public static ConfirmPreparingWindowState CalculateConfirmPreparingWindowState(
        DateTime? timeToUse,
        string? currentStatus)
    {
        return CalculateConfirmPreparingWindowState(timeToUse, currentStatus, ConfirmPreparingWindowMinutes);
    }

    public static ConfirmPreparingWindowState CalculateConfirmPreparingWindowState(
        DateTime? timeToUse,
        string? currentStatus,
        string? locationType)
    {
        if (IsWipLocationType(locationType))
        {
            return CalculateConfirmPreparingWindowState(timeToUse, currentStatus, ConfirmPreparingWindowMinutes);
        }

        return CalculateDateBasedConfirmPreparingWindowState(timeToUse, currentStatus, NonWipConfirmLeadDays);
    }

    public static ConfirmPreparingWindowState CalculateConfirmPreparingWindowState(
        DateTime? timeToUse,
        string? currentStatus,
        int confirmPreparingWindowMinutes)
    {
        if (!timeToUse.HasValue)
        {
            return ConfirmPreparingWindowState.None;
        }

        var confirmAvailableAt = timeToUse.Value.AddMinutes(-confirmPreparingWindowMinutes);
        if (!TryParseOrderStatus(currentStatus?.Trim() ?? string.Empty, out var status) ||
            status != OrderStatus.ORDER_PLACED)
        {
            return new ConfirmPreparingWindowState(confirmAvailableAt, null, false);
        }

        var remaining = confirmAvailableAt - DateTime.UtcNow;
        var canConfirmNow = remaining <= TimeSpan.Zero;
        var minutesLeft = canConfirmNow ? 0 : (int)Math.Ceiling(remaining.TotalMinutes);

        return new ConfirmPreparingWindowState(confirmAvailableAt, minutesLeft, canConfirmNow);
    }

    private static ConfirmPreparingWindowState CalculateDateBasedConfirmPreparingWindowState(
        DateTime? timeToUse,
        string? currentStatus,
        int leadDays)
    {
        if (!timeToUse.HasValue)
        {
            return ConfirmPreparingWindowState.None;
        }

        var timeToUseUtc = NormalizeUtc(timeToUse.Value);
        var currentUtc = DateTime.UtcNow;
        var timeToUseBangkokDate = TimeZoneInfo.ConvertTimeFromUtc(timeToUseUtc, BangkokTimeZone).Date;
        var confirmAvailableBangkokDate = timeToUseBangkokDate.AddDays(-leadDays);
        var confirmAvailableAtUtc = TimeZoneInfo.ConvertTimeToUtc(
            DateTime.SpecifyKind(confirmAvailableBangkokDate, DateTimeKind.Unspecified),
            BangkokTimeZone);

        if (!TryParseOrderStatus(currentStatus?.Trim() ?? string.Empty, out var status) ||
            status != OrderStatus.ORDER_PLACED)
        {
            return new ConfirmPreparingWindowState(confirmAvailableAtUtc, null, false);
        }

        var currentBangkokDate = TimeZoneInfo.ConvertTimeFromUtc(currentUtc, BangkokTimeZone).Date;
        var canConfirmNow = currentBangkokDate >= confirmAvailableBangkokDate;
        var minutesLeft = canConfirmNow
            ? 0
            : (int)Math.Ceiling((confirmAvailableAtUtc - currentUtc).TotalMinutes);

        return new ConfirmPreparingWindowState(confirmAvailableAtUtc, minutesLeft, canConfirmNow);
    }

    public static OrderTimingState CalculateOrderTimingState(
        DateTime? timeToUse,
        string? currentStatus,
        DateTime? completeAt)
    {
        var alertState = CalculateTimeToUseAlertState(timeToUse, currentStatus, completeAt);
        var confirmState = CalculateConfirmPreparingWindowState(timeToUse, currentStatus);

        return new OrderTimingState(
            alertState.MinutesLeft,
            alertState.AlertLevel,
            alertState.IsLateNow,
            alertState.WasLate,
            alertState.LateAt,
            confirmState.ConfirmAvailableAt,
            confirmState.MinutesLeft,
            confirmState.CanConfirmNow);
    }

    private static bool TryParseOrderStatus(string value, out OrderStatus status)
    {
        return OrderStatusMapper.TryFromDb(value, out status);
    }

    private static bool IsWipLocationType(string? locationType)
    {
        return string.Equals(LocationTypeMapper.ToOmsLocationType(locationType), LocationTypeMapper.WorkInProcess, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeLocationTypeKey(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private static DateTime NormalizeUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => value
        };
    }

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
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
    }

    public sealed record TimeToUseAlertState(
        int? MinutesLeft,
        string AlertLevel,
        bool IsLateNow,
        bool WasLate,
        DateTime? LateAt)
    {
        public static TimeToUseAlertState None { get; } = new(
            null,
            "NORMAL",
            false,
            false,
            null);
    }

    public sealed record ConfirmPreparingWindowState(
        DateTime? ConfirmAvailableAt,
        int? MinutesLeft,
        bool CanConfirmNow)
    {
        public static ConfirmPreparingWindowState None { get; } = new(null, null, false);
    }

    public sealed record OrderTimingState(
        int? TimeToUseMinutesLeft,
        string TimeToUseAlertLevel,
        bool IsLateNow,
        bool WasLate,
        DateTime? LateAt,
        DateTime? ConfirmAvailableAt,
        int? ConfirmMinutesLeft,
        bool CanConfirmNow);
}
