namespace WEB_HSN.Services.Hsn;

public static class AdminUiPolicy
{
    public static bool IsAdmin(IEnumerable<string>? roles) =>
        roles?.Any(role => string.Equals(role, "admin", StringComparison.OrdinalIgnoreCase)) == true;
}
