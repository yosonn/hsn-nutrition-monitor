using MudBlazor;
using MudBlazor.Services;
using WEB_HSN.Components;
using WEB_HSN.Config;
using WEB_HSN.Dtos.Hsn;
using WEB_HSN.Interfaces.Hsn;
using WEB_HSN.Models.Common;
using WEB_HSN.Services.Hsn;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Antiforgery;
using System.Security.Claims;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.DataProtection;
using HSN.Exhibition;

var builder = WebApplication.CreateBuilder(args);
var expoDesk = Environment.GetEnvironmentVariable("HSN_EXPO_DESK") == "1";
if (expoDesk)
{
    var local = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
    if (!((local == "http://127.0.0.1:5095" && HsnSvcConfig.BaseUrl == "http://127.0.0.1:5221") ||
          (local == "http://127.0.0.1:15905" && HsnSvcConfig.BaseUrl == "http://127.0.0.1:15222")))
        throw new InvalidOperationException("展場接收頁僅能在指定的本機環境啟動。");
    builder.Services.AddDataProtection().SetApplicationName("HSN-Exhibition-" + local);
    builder.Services.AddAntiforgery(o=>o.Cookie.Name="WEB_HSN_Expo_Xsrf");
}
builder.Services.AddSingleton(new ExpoBridge(expoDesk));
builder.Services.AddScoped<ExpoPickup>();

// 全站提示（Snackbar）統一規格：右上角、填色樣式、可手動關閉，且顯示 6 秒後自動淡出
builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.TopRight;
    config.SnackbarConfiguration.VisibleStateDuration = 6000;   // 顯示 6 秒
    config.SnackbarConfiguration.ShowTransitionDuration = 300;  // 淡入 0.3 秒
    config.SnackbarConfiguration.HideTransitionDuration = 500;  // 淡出 0.5 秒
    config.SnackbarConfiguration.RequireInteraction = false;    // 不需互動即自動關閉
    config.SnackbarConfiguration.SnackbarVariant = Variant.Filled;
    config.SnackbarConfiguration.ShowCloseIcon = true;
    config.SnackbarConfiguration.NewestOnTop = true;
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddHubOptions(options =>
    {
        options.MaximumReceiveMessageSize = 1024 * 1024 * 15;
    });

builder.Services.AddSingleton<NutritionService>();
builder.Services.AddHttpClient();

// AI 影像辨識專用：HttpClient 預設逾時是 100 秒，但 GPU 推論實測要 46～118 秒，
// 剛好橫跨這條線，導致辨識時好時壞 —— 失敗時後端其實已辨識成功，
// 是前端先斷線（DDM 日誌記為 HTTP 499）。
// 這裡設得比 DDM 對 GPU 的 300 秒還長，讓逾時由內層先觸發，
// 前端才收得到明確的錯誤訊息，而不是連線被自己掐斷。
builder.Services.AddHttpClient(WEB_HSN.Services.Hsn.HsnService.GpuHttpClientName,
    client => client.Timeout = WEB_HSN.Services.Hsn.HsnService.GpuHttpClientTimeout);

builder.Services.AddScoped<IHsnService, HsnService>();
// 拍照辨識跨頁面狀態保存器：與 circuit 同生命週期，讓辨識可背景執行、換頁不中斷
builder.Services.AddScoped<WEB_HSN.Services.Hsn.FoodRecognitionState>();

builder.Services.AddHttpContextAccessor();

const string authSessionClient = "AuthSession";
builder.Services.AddHttpClient(authSessionClient, client =>
{
    client.BaseAddress = new Uri(HsnSvcConfig.BaseUrl);
    client.Timeout = TimeSpan.FromSeconds(6);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    .RemoveAllLoggers();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/api/auth/logout";
        // This app has no scaffolded Identity pages. Keep role checks in authorization middleware.
        options.Events.OnRedirectToAccessDenied = context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            else
                context.Response.Redirect("/?access=denied");
            return Task.CompletedTask;
        };
        options.Cookie.Name = expoDesk ? "WEB_HSN_Expo_Auth" : "WEB_HSN_Auth";
        options.Events.OnValidatePrincipal = async context =>
        {
            var token = context.Principal?.FindFirst(RequestAuthInfo.AccessTokenClaimType)?.Value;
            if (!string.IsNullOrEmpty(token))
            {
                var factory = context.HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>();
                using var client = factory.CreateClient(authSessionClient);
                using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/session");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                try
                {
                    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                        context.HttpContext.RequestAborted);
                    if (response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)) return;
                }
                catch (HttpRequestException) { return; }
                catch (OperationCanceledException) when (!context.HttpContext.RequestAborted.IsCancellationRequested) { return; }
            }
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        };
    });
var app = builder.Build();
if (expoDesk)
{
    app.Use(async (ctx,next)=>{
        if (!IPAddress.Loopback.Equals(ctx.Connection.RemoteIpAddress) ||
            !IPAddress.Loopback.Equals(ctx.Connection.LocalIpAddress) ||
            ctx.Request.Host.Value != $"127.0.0.1:{ctx.Connection.LocalPort}")
        {
            ctx.Response.StatusCode=403;
            return;
        }
        await next();
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// 帶著登入取得的 JWT 建立 Cookie；後續頁面呼叫 DDM 時會從宣告取回權杖
static async Task SignInAsync(HttpContext httpContext, string employeeId, string? displayName, LoginResultDto login)
{
    var role = string.Equals(login.Role, "admin", StringComparison.OrdinalIgnoreCase) ? "admin" : "user";
    var claims = new List<Claim>
    {
        new(ClaimTypes.NameIdentifier, employeeId),
        new("preferred_username", employeeId),
        new("employeeId", employeeId),
        new(ClaimTypes.GivenName, displayName ?? login.DisplayName ?? employeeId),
        new(RequestAuthInfo.AccessTokenClaimType, login.Token ?? string.Empty),
        new(ClaimTypes.Role, role)
    };

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    var properties = new AuthenticationProperties
    {
        IsPersistent = true,
        // Cookie 不要活得比 JWT 久，否則會出現「看起來已登入但每支 API 都 401」
        ExpiresUtc = login.ExpiresAt.HasValue
            ? new DateTimeOffset(DateTime.SpecifyKind(login.ExpiresAt.Value, DateTimeKind.Utc))
            : DateTimeOffset.UtcNow.AddHours(24)
    };

    await httpContext.SignInAsync(
        CookieAuthenticationDefaults.AuthenticationScheme,
        new ClaimsPrincipal(identity),
        properties);
}

static IResult RedirectToLoginWithError(string message, bool registerMode = false) =>
    Results.Redirect($"/login?error={Uri.EscapeDataString(message)}{(registerMode ? "&mode=register" : "")}");

app.MapPost("/api/auth/login", async (
    HttpContext httpContext,
    [FromForm] string employeeId,
    [FromForm] string password,
    [FromServices] IHsnService hsnService) =>
{
    if (string.IsNullOrWhiteSpace(employeeId) || string.IsNullOrWhiteSpace(password))
        return RedirectToLoginWithError("請輸入帳號與密碼。");

    var (login, error) = await hsnService.LoginAsync(employeeId.Trim(), password);
    if (login?.Token == null)
        return RedirectToLoginWithError(error ?? "帳號或密碼錯誤。");

    await SignInAsync(httpContext, employeeId.Trim(), login.DisplayName, login);
    return Results.Redirect("/");
});

app.MapPost("/api/auth/register", async (
    HttpContext httpContext,
    [FromForm] string employeeId,
    [FromForm] string userName,
    [FromForm] string password,
    [FromForm] string confirmPassword,
    [FromServices] IHsnService hsnService) =>
{
    if (string.IsNullOrWhiteSpace(employeeId) || string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        return RedirectToLoginWithError("請完整填寫所有註冊資料。", registerMode: true);

    if (password != confirmPassword)
        return RedirectToLoginWithError("兩次輸入的密碼不一致。", registerMode: true);

    employeeId = employeeId.Trim();

    var (success, registerError) = await hsnService.RegisterAsync(employeeId, password, userName.Trim());
    if (!success)
        return RedirectToLoginWithError(registerError ?? "註冊失敗。", registerMode: true);

    // 註冊成功後立刻登入，取得可用的 JWT
    var (login, loginError) = await hsnService.LoginAsync(employeeId, password);
    if (login?.Token == null)
        return RedirectToLoginWithError(loginError ?? "註冊成功，但自動登入失敗，請手動登入。");

    await SignInAsync(httpContext, employeeId, userName.Trim(), login);
    return Results.Redirect("/");
});

app.MapPost("/api/auth/logout", async (HttpContext httpContext, IAntiforgery antiforgery) =>
{
    try { await antiforgery.ValidateRequestAsync(httpContext); }
    catch (AntiforgeryValidationException) { return Results.BadRequest(); }
    await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    return Results.Redirect("/login");
}).RequireAuthorization();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
