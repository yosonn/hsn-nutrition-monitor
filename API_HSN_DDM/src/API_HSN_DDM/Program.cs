using API_HSN_DDM.Configs;
using API_HSN_DDM.Contracts;
using API_HSN_DDM.EndPoints;
using API_HSN_DDM.Exceptions;
using API_HSN_DDM.Extensions;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Services;
using API_HSN_DDM.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using System.Net;
using System.Text;

// The exhibition package must stay immutable. Log event metadata only: never request URLs,
// user identities, access tokens, free-form message properties, photo data or exception bodies.
const string eventLine = "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext} {EventId} {StatusCode} {ExceptionType} {ErrorCode}{NewLine}";
var runtimeLog = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "log", "ddm-.log"));
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Warning()
    .WriteTo.Console(outputTemplate: eventLine)
    .WriteTo.File(runtimeLog, outputTemplate: eventLine, rollingInterval: RollingInterval.Day,
        fileSizeLimitBytes: 2 * 1024 * 1024, rollOnFileSizeLimit: true, retainedFileCountLimit: 7)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog();

builder.Services.AddControllers();
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
});
builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();

// Swagger + JWT 支援
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API_HSN_DDM", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "輸入 JWT Token（不需加 Bearer 前綴）"
    });
    c.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserAccessor>();

// JWT 驗證（與 API_HSN 共用同一組 JwtSettings）
var jwtSection = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSection["SecretKey"];
if (string.IsNullOrWhiteSpace(secretKey))
    throw new InvalidOperationException("JwtSettings:SecretKey must be supplied through user-secrets or environment variables.");
var issuer = jwtSection["Issuer"];
var audience = jwtSection["Audience"];
if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
    throw new InvalidOperationException("JwtSettings:Issuer and JwtSettings:Audience are required.");
const string authSessionClient = "AuthSession";
var authUnavailable = new object();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = issuer,
            ValidAudience = audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey))
        };
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var factory = ctx.HttpContext.RequestServices.GetRequiredService<IHttpClientFactory>();
                using var client = factory.CreateClient(authSessionClient);
                using var request = new HttpRequestMessage(HttpMethod.Get, "/auth/session");
                request.Headers.TryAddWithoutValidation("Authorization", ctx.Request.Headers.Authorization.ToString());
                try
                {
                    using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                        ctx.HttpContext.RequestAborted);
                    if (response.StatusCode == HttpStatusCode.NoContent) return;
                    if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    {
                        ctx.Fail("The account session expired or was revoked.");
                        return;
                    }
                }
                catch (HttpRequestException) { }
                catch (OperationCanceledException) when (!ctx.HttpContext.RequestAborted.IsCancellationRequested) { }

                ctx.HttpContext.Items[authUnavailable] = true;
                ctx.Fail("The account service is unavailable.");
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                var unavailable = ctx.HttpContext.Items.ContainsKey(authUnavailable);
                ctx.Response.StatusCode = unavailable ? 503 : 401;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsJsonAsync(
                    new { status = 0, description = "Failed", results = (object?)null,
                        error = unavailable ? "帳號驗證服務暫時無法使用" : "登入已失效，請重新登入" });
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("admin"));
});

// 初始化設定
HsnConfig.Initialize(builder.Configuration);
if (!Uri.TryCreate(HsnConfig.HsnServiceDomain, UriKind.Absolute, out _))
    throw new InvalidOperationException("HSN_SERVICE_DOMAIN must be supplied through user-secrets or environment variables.");

builder.Services.AddHttpClient(authSessionClient, client =>
{
    client.BaseAddress = new Uri(HsnConfig.HsnServiceDomain);
    client.Timeout = TimeSpan.FromSeconds(5);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false })
    .RemoveAllLoggers();

// === 註冊 HTTP 客戶端 ===
// HSN 後端服務
// 不跟隨轉址：跨 origin 轉址會讓 Authorization header 被丟掉，
// 結果是上游回一個查不出原因的 401。寧可讓 307 直接浮出來。
builder.Services.AddHttpClient<IHsnHttpServices, HsnHttpServices>(client =>
{
    client.BaseAddress = new Uri(HsnConfig.HsnServiceDomain);
})
.ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

builder.Services.Configure<QwenVlmOptions>(builder.Configuration.GetSection("QwenVlm"));
builder.Services.Configure<DifyOptions>(builder.Configuration.GetSection("Dify"));
builder.Services.AddHttpClient("LocalOllama", client =>
{
    client.BaseAddress = new Uri("http://127.0.0.1:11435");
    client.Timeout = TimeSpan.FromSeconds(100);
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });
builder.Services.AddSingleton<MealNutritionEstimator>();
builder.Services.AddSingleton<NutritionJobSignal>();
builder.Services.AddSingleton<LocalReportRanker>();
builder.Services.AddDataProtection();
builder.Services.AddSingleton<LeftoverPhotoTicket>();
builder.Services.AddTransient<IImageRecognitionProvider>(sp => sp.GetRequiredService<QwenVlmImageRecognitionProvider>());
builder.Services.AddHttpClient<QwenVlmImageRecognitionProvider>(client =>
{
    if (Uri.TryCreate(builder.Configuration["QwenVlm:BaseUrl"], UriKind.Absolute, out var baseAddress))
        client.BaseAddress = baseAddress;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(builder.Configuration.GetValue<int?>("QwenVlm:TimeoutSeconds") ?? 300, 5, 600));
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddHttpClient<INutritionWorkflowClient, DifyNutritionWorkflowClient>(client =>
{
    if (Uri.TryCreate(builder.Configuration["Dify:BaseUrl"], UriKind.Absolute, out var baseAddress))
        client.BaseAddress = baseAddress;
    client.Timeout = TimeSpan.FromSeconds(Math.Clamp(builder.Configuration.GetValue<int?>("Dify:TimeoutSeconds") ?? 300, 5, 600));
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false });

var enableFakeWorker = builder.Configuration.GetValue<bool>("AiJobs:EnableFakeWorker");
var enableLocalWorker = builder.Configuration.GetValue<bool>("AiJobs:EnableLocalWorker");
if (!LocalNutritionJobPolicy.ValidWorkerConfiguration(enableFakeWorker, enableLocalWorker))
    throw new InvalidOperationException("Fake worker and local nutrition worker cannot be enabled together.");
if (enableFakeWorker || enableLocalWorker)
{
    builder.Services.AddHttpClient<IAiJobWorkerClient, AiJobWorkerClient>(client =>
    {
        client.BaseAddress = new Uri(HsnConfig.HsnServiceDomain);
        client.Timeout = TimeSpan.FromSeconds(30);
    }).RemoveAllLoggers();
}
if (enableFakeWorker) builder.Services.AddHostedService<FakeAiJobWorker>();
if (enableLocalWorker)
{
    builder.Services.AddSingleton<LocalNutritionLabelReader>();
    builder.Services.AddHostedService<LocalNutritionJobWorker>();
}

// 開放大型圖片上傳
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 50 * 1024 * 1024; // 50 MB
});

// 註冊端點
builder.Services.AddScoped<NutritionAnalysisQueue>();
builder.Services.AddTransient<IEndPoint, HsnEndPoints>();
builder.Services.AddTransient<IEndPoint, UserEndPoints>();
builder.Services.AddTransient<IEndPoint, HealthEndPoints>();
builder.Services.AddTransient<IEndPoint, DiseaseEndPoints>();
builder.Services.AddTransient<IEndPoint, RestrictionEndPoints>();
builder.Services.AddTransient<IEndPoint, RecipeEndPoints>();
builder.Services.AddTransient<IEndPoint, FoodSafetyEndPoints>();
builder.Services.AddTransient<IEndPoint, PhotoEndPoints>();
builder.Services.AddTransient<IEndPoint, AuthEndPoints>();
builder.Services.AddTransient<IEndPoint, AiJobEndPoints>();
builder.Services.AddTransient<IEndPoint, NutritionProductEndPoints>();
builder.Services.AddTransient<IEndPoint, NutritionAlertEndPoints>();
builder.Services.AddTransient<IEndPoint, UsageReportEndPoints>();
builder.Services.AddScoped<API_HSN_DDM.Models.ILogService, API_HSN_DDM.Services.LogService>();

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "API_HSN_DDM v1");
});

app.UseHealthChecks("/healthz");

app.UseExceptionHandler(ueh =>
{
    ueh.Run(async context =>
    {
        var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        app.Logger.LogError("Unhandled DDM exception type {ExceptionType}", ex?.GetType().Name ?? "Unknown");

        // 上游 API_HSN 回 401 時，直透回前端（不寄信）
        if (ex is UpstreamUnauthorizedException)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            context.Response.ContentType = "application/json; charset=utf-8";
            await context.Response.WriteAsJsonAsync(new { status = 0, description = "Failed", results = (object?)null, error = "未提供 Token 或 Token 無效" });
            return;
        }

        // 先寫入 500 回應，確保 client 一定收到錯誤格式
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsJsonAsync(new { status = 0, description = "Failed", results = (object?)null, error = "伺服器內部錯誤" });

    });
});

app.UseAuthentication();
app.UseAuthorization();

app.MapEndpoints();

// 404 fallback
app.Use(async (ctx, next) =>
{
    await next(ctx);
    if (ctx.Response.StatusCode == 404 && !ctx.Response.HasStarted)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsJsonAsync(new { status = 0, description = "Not Found", results = (object?)null, error = $"路由 '{ctx.Request.Path}' 不存在" });
    }
});

app.Run();
