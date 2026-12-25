using System.Text.Json.Serialization;

namespace WEB_HSN.Dtos.Hsn;

/// <summary>
/// DDM 的 /auth/* 走的是 ApiResult 格式，比 ResponseModel 多一個 error 欄位，
/// 錯誤訊息（例如「帳號已存在」「password 最少需 8 字元」）就放在裡面。
/// </summary>
public class AuthResponse<T>
{
    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("results")]
    public List<T>? Results { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}

public class LoginResultDto
{
    public string? Token { get; set; }
    public DateTime? ExpiresAt { get; set; }

    /// <summary>登入帳號（後端仍以 employeeId 為欄位名）</summary>
    public string? Username { get; set; }

    /// <summary>顯示用姓名。不可命名為 UserName：與 Username 只差大小寫會被 JSON 判定為衝突</summary>
    public string? DisplayName { get; set; }

    public int? UserId { get; set; }
    public string Role { get; set; } = "user";
}

public class AccountDto
{
    public int AccountId { get; set; }
    public string? Username { get; set; }
    public string? DisplayName { get; set; }
    public int? UserId { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLogin { get; set; }
}
