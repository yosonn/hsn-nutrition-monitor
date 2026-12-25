using API_HSN.Configs;
using API_HSN.DataBase;
using API_HSN.EndPoints;
using API_HSN.Extensions;
using API_HSN.Helpers;
using API_HSN.Interfaces;
using API_HSN.Services;
using API_HSN.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<DataContext>(options => options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));
builder.Services.AddScoped<IHSNServices, HSNServices>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<IAiJobService, AiJobService>();
builder.Services.AddScoped<INutritionProductService, NutritionProductService>();
builder.Services.AddScoped<INutritionAlertService, NutritionAlertService>();
builder.Services.AddScoped<FoodSafetyService>();
builder.Services.AddScoped<IUsageReportService, UsageReportService>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserAccessor>();
builder.Services.AddSingleton<WorkerKeyValidator>();

builder.Services.AddTransient<IEndpoint, HSNEndPoints>();
builder.Services.AddTransient<IEndpoint, AuthEndPoints>();
builder.Services.AddTransient<IEndpoint, AiJobEndPoints>();
builder.Services.AddTransient<IEndpoint, NutritionProductEndPoints>();
builder.Services.AddTransient<IEndpoint, NutritionAlertEndPoints>();
builder.Services.AddTransient<IEndpoint, FoodSafetyEndPoints>();
builder.Services.AddTransient<IEndpoint, UsageReportEndPoints>();

builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.Configure<Microsoft.AspNetCore.Http.Json.JsonOptions>(options =>
{
    options.SerializerOptions.NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString;
});

// Swagger + JWT 支援
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API_HSN", Version = "v1" });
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

// JWT 驗證 — 401 回傳統一 JSON 格式
var jwtSection = builder.Configuration.GetSection("JwtSettings");
var secretKey = jwtSection["SecretKey"];
if (string.IsNullOrWhiteSpace(secretKey))
    throw new InvalidOperationException("JwtSettings:SecretKey must be supplied through user-secrets or environment variables.");
var issuer = jwtSection["Issuer"];
var audience = jwtSection["Audience"];
if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience))
    throw new InvalidOperationException("JwtSettings:Issuer and JwtSettings:Audience are required.");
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
                var auth = ctx.HttpContext.RequestServices.GetRequiredService<AuthService>();
                if (!await auth.IsSessionCurrentAsync(ctx.Principal, ctx.HttpContext.RequestAborted))
                    ctx.Fail("The account session expired or was revoked.");
            },
            OnChallenge = async ctx =>
            {
                ctx.HandleResponse();
                ctx.Response.StatusCode = 401;
                ctx.Response.ContentType = "application/json; charset=utf-8";
                await ctx.Response.WriteAsJsonAsync(
                    ApiResult.Build(0, "Failed", null, "未提供 Token 或 Token 無效"));
            }
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => policy.RequireRole("admin"));
});

var app = builder.Build();

// Optional local bootstrap: only upgrades an existing account named by the
// environment variable; it never creates an account or logs the username.
using (var bootstrapScope = app.Services.CreateScope())
{
    await bootstrapScope.ServiceProvider.GetRequiredService<AuthService>().BootstrapConfiguredAdminAsync();
}

// 不啟用 UseHttpsRedirection：本服務只被 API_HSN_DDM 以內部 http 呼叫，
// 轉址會讓 HttpClient 因為 origin 改變而丟掉 Authorization header，
// 上游收不到 token 就變成無頭 401。對外的 HTTPS 由反向代理負責。

app.UseSwagger();
app.UseSwaggerUI();
app.UseHealthChecks("/healthz");

app.UseExceptionHandler(ueh =>
{
    ueh.Run(async context =>
    {
        var ex = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        app.Logger.LogError("Unhandled API exception type {ExceptionType}", ex?.GetType().Name ?? "Unknown");
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.StatusCode = 500;
        await context.Response.WriteAsJsonAsync(
            ApiResult.Build(0, "Internal Server Error", null, "伺服器內部錯誤"));
    });
});

app.UseAuthentication();
app.UseAuthorization();
app.MapEndpoints();

// 404 fallback — 路由不存在時回傳統一 JSON
app.Use(async (ctx, next) =>
{
    await next(ctx);
    if (ctx.Response.StatusCode == 404 && !ctx.Response.HasStarted)
    {
        ctx.Response.ContentType = "application/json; charset=utf-8";
        await ctx.Response.WriteAsJsonAsync(
            ApiResult.Build(0, "Not Found", null, $"路由 '{ctx.Request.Path}' 不存在"));
    }
});

app.Run();
