using API_HSN.Helpers;
using API_HSN.Interfaces;
using API_HSN.Services;
using API_HSN.Security;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace API_HSN.EndPoints
{
    public class AuthEndPoints : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var g = app.MapGroup("/auth");

            g.MapGet("/session", () => Results.NoContent()).RequireAuthorization();

            g.MapPost("/login", async (
                AuthService authSvc,
                [FromBody] LoginRequest req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Username) || string.IsNullOrWhiteSpace(req.Password))
                    return ApiResult.Fail("username/password 不得為空");

                var (result, error) = await authSvc.LoginAsync(req.Username, req.Password);
                if (result == null)
                    return ApiResult.Fail(error ?? "帳號或密碼錯誤", 401);

                return ApiResult.Ok(result);
            }).AllowAnonymous();

            // 自助註冊：新使用者手上不可能有 token，因此必須開放匿名
            g.MapPost("/register", async (
                AuthService authSvc,
                [FromBody] RegisterRequest req) =>
            {
                var err = ValidateUsername(req.Username) ?? ValidatePassword(req.Password);
                if (err != null) return ApiResult.Fail(err);

                var (account, error) = await authSvc.RegisterAsync(req.Username, req.Password, req.DisplayName);
                if (account == null)
                    return ApiResult.Fail(error ?? "新增失敗", 409);

                return ApiResult.Ok(account);
            }).AllowAnonymous();

            g.MapPost("/change-password", async (
                AuthService authSvc,
                CurrentUserAccessor current,
                [FromBody] ChangePasswordRequest req) =>
            {
                if (string.IsNullOrWhiteSpace(req.Username)
                    || string.IsNullOrWhiteSpace(req.OldPassword)
                    || string.IsNullOrWhiteSpace(req.NewPassword))
                    return ApiResult.Fail("所有欄位均不得為空");

                if (req.OldPassword == req.NewPassword)
                    return ApiResult.Fail("新密碼不可與舊密碼相同");

                var err = ValidatePassword(req.NewPassword);
                if (err != null) return ApiResult.Fail(err);

                if (!current.CanAccessUsername(req.Username))
                    return ApiResult.Fail("禁止修改其他使用者密碼", 403);

                var (success, error) = await authSvc.ChangePasswordAsync(req.Username, req.OldPassword, req.NewPassword);
                if (!success)
                    return ApiResult.Fail(error ?? "密碼修改失敗");

                return ApiResult.Ok(new { message = "密碼修改成功" });
            }).RequireAuthorization();

            g.MapGet("/accounts", async (AuthService authSvc) =>
            {
                var list = await authSvc.GetAccountListAsync();
                return ApiResult.Ok(list);
            }).RequireAuthorization("AdminOnly");

            g.MapDelete("/account", async (
                AuthService authSvc,
                CurrentUserAccessor current,
                [FromQuery] string username) =>
            {
                if (string.IsNullOrWhiteSpace(username))
                    return ApiResult.Fail("username 不得為空");

                if (!current.IsAdmin)
                    return ApiResult.Fail("需要管理員權限", 403);

                var (success, error) = await authSvc.DeleteAccountAsync(username);
                if (!success)
                    return ApiResult.Fail(error ?? "找不到帳號", 404);

                return ApiResult.Ok(new { message = $"帳號 '{username}' 已停用" });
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

    public record LoginRequest(string Username, string Password);
    // 注意：屬性名不可與 Username 只差大小寫，Web 版 JSON 選項不分大小寫會判定為衝突
    public record RegisterRequest(string Username, string Password, string? DisplayName = null);
    public record ChangePasswordRequest(string Username, string OldPassword, string NewPassword);
}
