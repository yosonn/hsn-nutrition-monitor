namespace API_HSN.Security;

/// <summary>與 HTTP context 無關的 owner/admin 判斷，供 API 與離線契約測試共用。</summary>
public static class IdentityPolicy
{
    public static bool CanAccessUser(int? currentUserId, bool isAdmin, int? requestedUserId) =>
        isAdmin || (currentUserId.HasValue && requestedUserId.HasValue
            && currentUserId.Value == requestedUserId.Value);

    public static bool CanAccessUsername(string? currentUsername, bool isAdmin, string? requestedUsername) =>
        isAdmin || (!string.IsNullOrWhiteSpace(currentUsername)
            && !string.IsNullOrWhiteSpace(requestedUsername)
            && string.Equals(currentUsername, requestedUsername, StringComparison.OrdinalIgnoreCase));
}
