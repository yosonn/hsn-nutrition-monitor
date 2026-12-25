using System.Security.Cryptography;
using System.Text;

namespace HSN.Exhibition;

// Both processes are started together. No shared credential is stored on disk,
// put in a URL, or supplied to a browser. Authenticate both directions.
internal sealed class ExpoBridge
{
    private readonly byte[]? key;
    internal bool Enabled => key != null;
    internal ExpoBridge(bool enabled)
    {
        if (!enabled) return;
        var value = Environment.GetEnvironmentVariable("HSN_EXPO_BRIDGE");
        Environment.SetEnvironmentVariable("HSN_EXPO_BRIDGE", null);
        if (value?.Length != 64) throw new InvalidOperationException("請由展場啟動器啟動。");
        key = Convert.FromHexString(value);
    }

    internal static bool ValidPin(string? pin) => pin is { Length: 6 } && pin.All(char.IsAsciiDigit);
    internal static string NewNonce() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    internal static bool ValidNonce(string? nonce) => nonce is { Length: 48 } && nonce.All(char.IsAsciiHexDigit);
    private byte[] Compute(string payload) => HMACSHA256.HashData(key!, Encoding.ASCII.GetBytes(payload));
    internal string Request(string nonce, string pin) => Convert.ToHexString(Compute($"collect/{nonce}/{pin}"));
    internal string Reply(string nonce, byte[] body) =>
        Convert.ToHexString(Compute($"receipt/{nonce}/{Convert.ToHexString(SHA256.HashData(body))}"));
    internal static bool Matches(string actual,string expected) =>
        actual.Length == 64 && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(actual), Encoding.ASCII.GetBytes(expected));
}
