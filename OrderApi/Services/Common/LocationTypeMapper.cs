namespace OrderApi.Services.Common;

public static class LocationTypeMapper
{
    public const string Warehouse = "WAREHOUSE";
    public const string Busrun = "BUSRUN";
    public const string WorkInProcess = "WORK_IN_PROCESS";
    public const string Production = "PRODUCTION";
    public const string Preassembly = "PREASSEMBLY";
    public const string Smt = "SMT";
    public const string Ptm = "PTM";
    public const string Unknown = "UNKNOWN";

    public static string ToOmsLocationType(string? value)
    {
        var key = NormalizeKey(value);
        return key switch
        {
            "" => Unknown,
            "WAREHOUSE" => Warehouse,
            "BUSRUN" => Busrun,
            "WIP" => WorkInProcess,
            "WORK_IN_PROCESS" => WorkInProcess,
            "PRODUCTION" => Production,
            "PREASSEMBLY" => Preassembly,
            "SMT" => Smt,
            "STM" => Smt,
            "PTM" => Ptm,
            _ => key
        };
    }

    public static string ToPermissionKey(string? value)
    {
        var omsLocationType = ToOmsLocationType(value);
        return string.Equals(omsLocationType, Unknown, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : omsLocationType;
    }

    public static string ToWarehouseQueryLocationType(string? value)
    {
        return ToOmsLocationType(value) switch
        {
            Warehouse => "Warehouse",
            Busrun => "Busrun",
            WorkInProcess => "Work In Process",
            Production => "Production",
            Preassembly => "Preassembly",
            Smt => "SMT",
            Ptm => "PTM",
            _ => string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim()
        };
    }

    public static bool IsBusrun(string? value)
    {
        return string.Equals(ToOmsLocationType(value), Busrun, StringComparison.OrdinalIgnoreCase);
    }

    public static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = new string(value
            .Trim()
            .ToUpperInvariant()
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')
            .ToArray());

        return string.Join(
            "_",
            normalized.Split('_', StringSplitOptions.RemoveEmptyEntries));
    }
}
