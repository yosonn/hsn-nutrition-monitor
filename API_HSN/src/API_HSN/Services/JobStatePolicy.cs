namespace API_HSN.Services;

public static class JobStatePolicy
{
    public const string Queued = "queued";
    public const string Running = "running";
    public const string Succeeded = "succeeded";
    public const string Failed = "failed";
    public const string Cancelled = "cancelled";

    public static bool CanClaim(string status, DateTime? leaseExpiresAt, DateTime utcNow, int attemptCount, int maxAttempts) =>
        attemptCount < maxAttempts
        && (status == Queued && leaseExpiresAt is null || status == Running && leaseExpiresAt <= utcNow);

    public static bool CanRenewOrComplete(string status, string? leasedBy, string workerId,
        int attemptCount, int expectedAttempt, DateTime? leaseExpiresAt, DateTime utcNow) =>
        status == Running && string.Equals(leasedBy, workerId, StringComparison.Ordinal)
        && attemptCount == expectedAttempt && leaseExpiresAt > utcNow;

    public static bool CanRetry(string status, int attemptCount, int maxAttempts) =>
        (status == Failed || status == Cancelled) && attemptCount < maxAttempts;

    public static bool IsExpiredAndExhausted(string status, DateTime? leaseExpiresAt,
        DateTime utcNow, int attemptCount, int maxAttempts) =>
        status == Running && leaseExpiresAt <= utcNow && attemptCount >= maxAttempts;

    public static int BackoffSeconds(int attemptCount) =>
        Math.Min(300, 5 * (int)Math.Pow(2, Math.Clamp(attemptCount - 1, 0, 6)));
}
