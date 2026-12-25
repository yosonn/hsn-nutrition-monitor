using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace API_HSN_DDM.EndPoints
{
    public class AuthEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var g = app.MapGroup("/auth").RequireAuthorization();

            g.MapGet("/session", () => Results.NoContent());

            g.MapPost("/login", async (IHsnHttpServices svc, [FromBody] LoginRequest req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
                    return DdmResult.Fail("username/password 不得為空");

                var result = await svc.LoginAsync(req.Username, req.Password);
                if (result == null) return DdmResult.Fail("帳號或密碼錯誤", 401);
                return Results.Ok(result);
            }).AllowAnonymous();

            // 自助註冊：新使用者手上不可能有 token，因此必須開放匿名
            g.MapPost("/register", async (IHsnHttpServices svc, [FromBody] RegisterRequest req) =>
            {
                var err = ValidateUsername(req.Username) ?? ValidatePassword(req.Password);
                if (err != null) return DdmResult.Fail(err);

                var result = await svc.RegisterAsync(req.Username, req.Password, req.DisplayName);
                if (result == null) return DdmResult.Fail("新增失敗", 500);
                return Results.Ok(result);
            }).AllowAnonymous();

            g.MapPost("/change-password", async (IHsnHttpServices svc, CurrentUserAccessor current, [FromBody] ChangePasswordRequest req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Username)
                    || string.IsNullOrWhiteSpace(req.OldPassword)
                    || string.IsNullOrWhiteSpace(req.NewPassword))
                    return DdmResult.Fail("所有欄位均不得為空");

                if (req.OldPassword == req.NewPassword)
                    return DdmResult.Fail("新密碼不可與舊密碼相同");

                var err = ValidatePassword(req.NewPassword);
                if (err != null) return DdmResult.Fail(err);
                if (!current.CanAccessUsername(req.Username))
                    return DdmResult.Fail("禁止修改其他使用者密碼", 403);

                var result = await svc.ChangePasswordAsync(req.Username, req.OldPassword, req.NewPassword);
                if (result == null) return DdmResult.Fail("修改失敗", 500);
                return Results.Ok(result);
            });

            g.MapGet("/accounts", async (IHsnHttpServices svc) =>
            {
                var result = await svc.GetAccountListAsync();
                if (result == null) return DdmResult.Fail("查詢失敗", 500);
                return Results.Ok(result);
            }).RequireAuthorization("AdminOnly");

            g.MapDelete("/account", async (IHsnHttpServices svc, CurrentUserAccessor current, [FromQuery] string username) =>
            {
                if (string.IsNullOrWhiteSpace(username))
                    return DdmResult.Fail("username 不得為空");
                if (!current.IsAdmin)
                    return DdmResult.Fail("需要管理員權限", 403);

                var result = await svc.DeleteAccountAsync(username);
                if (result == null) return DdmResult.Fail("操作失敗", 500);
                return Results.Ok(result);
            }).RequireAuthorization("AdminOnly");
        }

        private static string? ValidateUsername(string? username)
        {
            if (string.IsNullOrWhiteSpace(username)) return "username 不得為空";
            if (username.Length < 3 || username.Length > 50) return "username 長度需為 3-50 字元";
            return null;
        }

        private static string? ValidatePassword(string? password)
        {
            if (string.IsNullOrWhiteSpace(password)) return "password 不得為空";
            if (password.Length < 8) return "password 最少需 8 字元";
            if (!Regex.IsMatch(password, @"[a-zA-Z]")) return "password 需包含英文字母";
            if (!Regex.IsMatch(password, @"[0-9]")) return "password 需包含數字";
            return null;
        }
    }

    file static class DdmResult
    {
        public static IResult Fail(string error, int statusCode = 400) =>
            Results.Json(new { status = 0, description = "Failed", results = (object?)null, error }, statusCode: statusCode);
    }

    public record LoginRequest(string Username, string Password);
    // 注意：屬性名不可與 Username 只差大小寫，Web 版 JSON 選項不分大小寫會判定為衝突
    public record RegisterRequest(string Username, string Password, string? DisplayName = null);
    public record ChangePasswordRequest(string Username, string OldPassword, string NewPassword);
}
