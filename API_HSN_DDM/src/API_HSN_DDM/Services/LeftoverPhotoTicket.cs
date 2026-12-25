using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace API_HSN_DDM.Services;

// A save can reuse its preview without running image comparison a second time.
public sealed class LeftoverPhotoTicket(IDataProtectionProvider dataProtection)
{
    private readonly ITimeLimitedDataProtector _protector =
        dataProtection.CreateProtector("HSN.LeftoverPhotoPreview.v1").ToTimeLimitedDataProtector();

    public string Issue(int userId, int logId, byte[] after) =>
        _protector.Protect(PhotoIdentity(userId, logId, after), TimeSpan.FromMinutes(30));

    public bool Matches(string? ticket, int userId, int logId, byte[] after)
    {
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 1024) return false;
        try
        {
            return _protector.Unprotect(ticket) == PhotoIdentity(userId, logId, after);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return false;
        }
    }

    private static string PhotoIdentity(int userId, int logId, byte[] after) =>
        string.Create(CultureInfo.InvariantCulture, $"{userId}/{logId}/{Convert.ToHexString(SHA256.HashData(after))}");
}
