// Local compatibility helper for older configuration call sites.
// It reads process/user environment variables only and performs no network I/O.
namespace MchUtility
{
    public static class StringUtility
    {
        public static string GetEnvironmentVariable(string name) =>
            Environment.GetEnvironmentVariable(name) ?? string.Empty;
    }
}
