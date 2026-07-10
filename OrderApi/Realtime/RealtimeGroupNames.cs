namespace OrderApi.Realtime;

public static class RealtimeGroupNames
{
    public static string User(string authUserKey) => $"user:{Normalize(authUserKey)}";

    public static string DropoffStation(string dropoffStation) => $"dropoff:{Normalize(dropoffStation)}";

    public static string Role(string roleName) => $"role:{Normalize(roleName)}";

    public static string Permission(string permissionKey) => $"permission:{Normalize(permissionKey)}";

    public static string Order(int orderId) => $"order:{orderId}";

    public static string LocationType(string locationType) => $"location-type:{Normalize(locationType)}";

    private static string Normalize(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().ToLowerInvariant();
    }
}
