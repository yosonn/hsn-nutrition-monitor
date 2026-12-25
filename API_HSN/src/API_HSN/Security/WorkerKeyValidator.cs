using System.Security.Cryptography;
using System.Text;

namespace API_HSN.Security;

public sealed class WorkerKeyValidator(IConfiguration configuration)
{
    public WorkerKeyCheck Check(HttpRequest request)
    {
        var expected = Environment.GetEnvironmentVariable("HSN_WORKER_KEY")
            ?? configuration["HSN_WORKER_KEY"];
        if (string.IsNullOrWhiteSpace(expected)) return WorkerKeyCheck.NotConfigured;

        var supplied = request.Headers["X-HSN-Worker-Key"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(supplied)) return WorkerKeyCheck.Invalid;
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var suppliedHash = SHA256.HashData(Encoding.UTF8.GetBytes(supplied));
        return CryptographicOperations.FixedTimeEquals(expectedHash, suppliedHash)
            ? WorkerKeyCheck.Valid
            : WorkerKeyCheck.Invalid;
    }
}

public enum WorkerKeyCheck
{
    Valid,
    Invalid,
    NotConfigured
}
