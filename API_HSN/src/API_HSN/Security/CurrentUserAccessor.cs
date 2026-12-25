using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace API_HSN.Security;

/// <summary>唯一讀取目前 JWT subject、使用者與 role 的 API 入口。</summary>
public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    private ClaimsPrincipal Principal => httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;

    public int? UserId => ParseInt(
        Principal.FindFirst("userId")?.Value
        ?? Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? Principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);

    public int? AccountId => ParseInt(Principal.FindFirst("accountId")?.Value);

    public string? Username => Principal.FindFirst("employeeId")?.Value
        ?? Principal.FindFirst("username")?.Value
        ?? Principal.FindFirst(ClaimTypes.Name)?.Value;

    public bool IsAdmin => Principal.IsInRole("admin")
        || string.Equals(Principal.FindFirst("role")?.Value, "admin", StringComparison.OrdinalIgnoreCase);

    public bool CanAccessUser(int userId) => IsAuthenticated
        && IdentityPolicy.CanAccessUser(UserId, IsAdmin, userId);

    public bool CanAccessUsername(string username) => IsAuthenticated
        && IdentityPolicy.CanAccessUsername(Username, IsAdmin, username);

    private static int? ParseInt(string? value) =>
        int.TryParse(value, out var parsed) && parsed > 0 ? parsed : null;
}
