using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace API_HSN_DDM.Security;

/// <summary>DDM 對目前 bearer token 的唯一 identity 讀取入口。</summary>
public sealed class CurrentUserAccessor(IHttpContextAccessor httpContextAccessor)
{
    private ClaimsPrincipal Principal => httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal();

    public bool IsAuthenticated => Principal.Identity?.IsAuthenticated == true;

    public int? UserId => ParseInt(
        Principal.FindFirst("userId")?.Value
        ?? Principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
        ?? Principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value);

    public string? Username => Principal.FindFirst("employeeId")?.Value
        ?? Principal.FindFirst("username")?.Value
        ?? Principal.FindFirst(ClaimTypes.Name)?.Value;

    public bool IsAdmin => Principal.IsInRole("admin")
        || string.Equals(Principal.FindFirst("role")?.Value, "admin", StringComparison.OrdinalIgnoreCase);

    public bool CanAccessUser(int userId) => IsAuthenticated && (IsAdmin || UserId == userId);

    public bool CanAccessUsername(string username) => IsAuthenticated &&
        (IsAdmin || string.Equals(Username, username, StringComparison.OrdinalIgnoreCase));

    private static int? ParseInt(string? value) =>
        int.TryParse(value, out var parsed) && parsed > 0 ? parsed : null;
}
