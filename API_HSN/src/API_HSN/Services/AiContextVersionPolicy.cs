namespace API_HSN.Services;

public static class AiContextVersionPolicy
{
    public static string Fingerprint(long version)
    {
        if (version <= 0) throw new ArgumentOutOfRangeException(nameof(version));
        return $"ctx-v1:{version}";
    }

    public static bool IsCurrent(string? fingerprint, long version) =>
        version > 0 && string.Equals(fingerprint, Fingerprint(version), StringComparison.Ordinal);
}
