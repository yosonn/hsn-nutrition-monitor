using System.ComponentModel;

namespace WEB_HSN.Models.Common;

public class RequestAuthInfo
{
    [DisplayName("帳號")]
    public string? RequestUserId { get; set; }

    [DisplayName("姓名")]
    public string? RequestUserName { get; set; }

    [DisplayName("員工編號")]
    public string? RequestUserEmployeeId { get; set; }

    [DisplayName("員工工號")]
    public string? RequestUserEmployeeNo { get; set; }

    [DisplayName("資源")]
    public List<string>? RequestUserResources { get; set; }

    [DisplayName("角色")]
    public List<string>? RequestUserRoles { get; set; }

    [DisplayName("Scope")]
    public List<string>? RequestUserScopes { get; set; }

    [DisplayName("客戶端 IP")]
    public string? RequestClientIp { get; set; }

    /// <summary>登入時取得的 JWT，往下游 DDM 呼叫時要放進 Authorization 標頭</summary>
    [DisplayName("存取權杖")]
    public string? AccessToken { get; set; }

    /// <summary>JWT 存放在登入 Cookie 內的宣告名稱</summary>
    public const string AccessTokenClaimType = "access_token";
}
