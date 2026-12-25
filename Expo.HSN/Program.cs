using System.Net;
using System.Security.Cryptography;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using QRCoder;
using Expo.HSN;
using Expo.HSN.Engine;
using HSN.Exhibition;

public partial class Program
{
    private static readonly byte[] SigningKey=RandomNumberGenerator.GetBytes(32);
    private static SocketsHttpHandler LocalOnly()=>new(){
        AllowAutoRedirect=false,UseCookies=false,UseProxy=false,ConnectTimeout=TimeSpan.FromSeconds(3),
        PooledConnectionLifetime=TimeSpan.FromMinutes(4)};
    private static IResult Error(int code,string message)=>Results.Json(new{message},statusCode:code);
    private static string Sign(string id)=>Convert.ToHexString(HMACSHA256.HashData(SigningKey, System.Text.Encoding.ASCII.GetBytes(id)));
    private static string? Session(HttpContext c,bool create=false)
    {
        var value=c.Request.Cookies["expo-session"];
        if(value?.Length==112&&CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.ASCII.GetBytes(Sign(value[..48])),System.Text.Encoding.ASCII.GetBytes(value[48..])))return value[..48];
        if(!create)return null;
        string id=Jobs.Nonce();
        c.Response.Cookies.Append("expo-session",id+Sign(id),Cookie(c));
        return id;
    }
    static string Visit(HttpContext c) => c.Request.Headers["X-HSN-Visit"].ToString();
    static bool ValidVisit(string value) => value.Length == 32 && value.All(char.IsAsciiHexDigit);
    static CookieOptions Cookie(HttpContext c)=>new(){Path="/",HttpOnly=true,SameSite=SameSiteMode.Lax,Secure=c.Request.IsHttps};
    static bool Local(HttpContext c)=>c.Connection.LocalIpAddress?.Equals(IPAddress.Loopback)==true;
    static bool Desk(HttpContext c)=>Local(c)&&c.Connection.LocalPort==5089;
    static IResult Png(string value)
    {
        using var qr=QRCodeGenerator.GenerateQrCode(value,QRCodeGenerator.ECCLevel.M);
        using var code=new PngByteQRCode(qr);
        return Results.Bytes(code.GetGraphic(8),"image/png");
    }
    public static async Task Main(string[] args)
    {
        if(args.Length==3&&args[0]=="--samples"){ExpoImages.Prepare(args[1],args[2]);return;}
        var lan=Venue.Load();
        var apiKey=Environment.GetEnvironmentVariable("QWENVLM_API_KEY");
        Environment.SetEnvironmentVariable("QWENVLM_API_KEY",null);
        if(string.IsNullOrEmpty(apiKey)||apiKey.Length<16)throw new InvalidOperationException("請使用展場啟動器。");
        var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions{ContentRootPath=AppContext.BaseDirectory,EnvironmentName="Production"});
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders().AddSimpleConsole(o=>o.SingleLine=true);
        builder.Logging.AddFilter("Microsoft",LogLevel.Error).AddFilter("System.Net.Http",LogLevel.None);
        builder.WebHost.ConfigureKestrel(options=>{
            options.AddServerHeader=false;
            options.Limits.MaxRequestBodySize=ExpoImages.Limit;
            options.Limits.MaxConcurrentConnections=90;
            options.Limits.RequestHeadersTimeout=TimeSpan.FromSeconds(10);
            options.Limits.KeepAliveTimeout=TimeSpan.FromSeconds(25);
            options.Listen(IPAddress.Loopback,5088);options.Listen(IPAddress.Loopback,5089);
            if(lan!=null) options.Listen(lan.Address,lan.Port,x=>{if(lan.Certificate!=null)x.UseHttps(lan.Certificate);});
        });
        var foodnet=new HttpClient(LocalOnly()){BaseAddress=new Uri("http://127.0.0.1:18010/"),Timeout=TimeSpan.FromSeconds(90)};
        foodnet.DefaultRequestHeaders.Add("x-api-key",apiKey);
        builder.Services.AddHttpClient("health",x=>x.Timeout=TimeSpan.FromSeconds(3)).ConfigurePrimaryHttpMessageHandler(LocalOnly);
        builder.Services.AddSingleton(foodnet);
        builder.Services.AddSingleton<Jobs>();builder.Services.AddHostedService(sp=>sp.GetRequiredService<Jobs>());
        var deskPort=Environment.GetEnvironmentVariable("HSN_EXPO_WEB_PORT") switch{
            "5095"=>5095,"15905"=>15905,_=>throw new InvalidOperationException("請由展場啟動器啟動。")};
        builder.Services.AddSingleton(sp=>new ServicesHealth(sp.GetRequiredService<IHttpClientFactory>(),sp.GetRequiredService<Jobs>(),
            sp.GetRequiredService<IHostApplicationLifetime>(),lan,deskPort));
        builder.Services.AddHostedService(sp=>sp.GetRequiredService<ServicesHealth>());
        ConfigureLimits(builder);
        var app=builder.Build();
        MapRoutes(app,lan,new ExpoBridge(true),deskPort);
        await app.RunAsync();
    }
    internal static void ConfigureLimits(WebApplicationBuilder builder)
    {
        builder.Services.AddRateLimiter(o=>{
            o.GlobalLimiter=PartitionedRateLimiter.Create<HttpContext,string>(ctx=>RateLimitPartition.GetFixedWindowLimiter(
                (ctx.Connection.RemoteIpAddress?.ToString()??"local")+
                    (Desk(ctx)?(ctx.Request.Path=="/desk/claim"?":pickup":":control"):
                        ctx.Request.Path.StartsWithSegments("/api/visit")?":journal":":preview")+":"+ctx.Request.Method,
                s=>new FixedWindowRateLimiterOptions{PermitLimit=s.EndsWith(":journal:POST")?30:s.EndsWith(":POST")?15:190,Window=TimeSpan.FromMinutes(1)}));
            o.OnRejected=async (ctx,ct)=>{
                var response=ctx.HttpContext.Response;
                response.StatusCode=StatusCodes.Status429TooManyRequests;
                var seconds = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retry)
                    ? Math.Clamp((int)Math.Ceiling(retry.TotalSeconds), 1, 60) : 60;
                response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
                await response.WriteAsJsonAsync(new { message=$"這段時間操作較多，請約 {seconds} 秒後再試。" },ct);
            };
        });
    }
    internal static void MapRoutes(WebApplication app,Venue? Lan,ExpoBridge? bridge=null,int deskPort=5095)
    {
        var jobs=app.Services.GetRequiredService<Jobs>();
        var health=app.Services.GetRequiredService<ServicesHealth>();
        var serial=new SemaphoreSlim(3,3);
        var samples=ExpoImages.Gallery.Select(x=>new{id=x.Id,name=x.Name,url="/samples/"+x.Id+".jpg",after=ExpoImages.HasAfter(x.Id)?"/samples/"+x.Id+"-after.jpg":null}).ToArray();
        var profiles=ExpoSafety.Choices.Select(p=>new {p.Id,p.Name,p.Group}).ToArray();
        app.Use(async(c,next)=>{
            var req=c.Request;var res=c.Response;var headers=res.Headers;
            headers.CacheControl="private, no-store";headers.Pragma="no-cache";
            headers["Content-Security-Policy"]="default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data: blob:; media-src 'self' blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'; object-src 'none'";
            headers["X-Content-Type-Options"]="nosniff";headers["Referrer-Policy"]="no-referrer";
            headers["Permissions-Policy"]="camera=(self), microphone=(), geolocation=()";
            var addr=c.Connection;
            bool local=Local(c)&&addr.RemoteIpAddress?.Equals(IPAddress.Loopback)==true;
            bool allowed=local?req.Host.Value=="127.0.0.1:"+addr.LocalPort:
                Lan!=null&&addr.LocalIpAddress?.Equals(Lan.Address)==true&&Lan.Accepts(addr.RemoteIpAddress)&&
                string.Equals(req.Host.Value,Lan.Host,StringComparison.OrdinalIgnoreCase);
            if(!allowed){res.StatusCode=403;return;}
            if(req.Method!="GET"&&(req.Headers["X-HSN"]!="1"||req.Headers.Origin!=req.Scheme+"://"+req.Host.Value))
            {res.StatusCode=403;return;}
            if(Desk(c)!=req.Path.StartsWithSegments("/desk") && req.Path!="/" && req.Path!="/app.css"&&req.Path!="/app.js")
            {res.StatusCode=404;return;}
            if(req.Headers.ContainsKey("X-HSN-Visit")&&!ValidVisit(Visit(c))){res.StatusCode=400;return;}
            if(!local&&(req.Path.StartsWithSegments("/api/jobs")||req.Path.StartsWithSegments("/api/visit"))&&req.Method=="POST"&&!jobs.Authorized(req.Cookies["expo-invite"]))
            {await Error(403,"現場已暫停或換碼，請洽攤位人員再掃碼。").ExecuteAsync(c);return;}
            try{await next();}
            catch(OperationCanceledException)when(c.RequestAborted.IsCancellationRequested){}
            catch(Exception e)when(!res.HasStarted){
                app.Logger.LogWarning("Request failed {Kind}",e.GetType().Name);
                await Error(400,"請重新整理再試一次。").ExecuteAsync(c);
            }
        });
        app.UseRateLimiter();
        IResult Asset(string area,string name,string mime)=>Results.File(Path.Combine(AppContext.BaseDirectory,area,name),mime);
        app.MapGet("/join/{token}",(HttpContext c,string token)=>{
            if(Local(c)||!jobs.Authorized(token))return Results.Text("此體驗碼已停用，請向工作人員索取現場 QR Code。","text/plain; charset=utf-8",statusCode:403);
            c.Response.Cookies.Append("expo-invite",token,Cookie(c));
            return Results.Redirect("/");
        });
        app.MapGet("/",(HttpContext c)=>{
            if(!Local(c)&&!jobs.Authorized(c.Request.Cookies["expo-invite"]))
                return Results.Text("請掃描展示桌上的體驗 QR Code 進入。","text/plain; charset=utf-8",statusCode:403);
            if(!Desk(c))Session(c,true);
            return Asset(Desk(c)?"desk":"wwwroot","index.html","text/html; charset=utf-8");
        });
        app.MapGet("/app.css",(HttpContext c)=>Asset(Desk(c)?"desk":"wwwroot","app.css","text/css; charset=utf-8"));
        app.MapGet("/app.js",(HttpContext c)=>Asset(Desk(c)?"desk":"wwwroot","app.js","application/javascript; charset=utf-8"));
        app.MapGet("/menu-v1.webp",()=>Asset("wwwroot","menu-v1.webp","image/webp"));
        app.MapGet("/samples/{file}",(string file)=>samples.Any(s=>s.id+".jpg"==file||s.after=="/samples/"+file)?Asset("samples",file,"image/jpeg"):Results.NotFound());
        app.MapGet("/api/status",(HttpContext c)=>Results.Json(new{ready=health.Ready,accepting=Local(c)||jobs.Authorized(c.Request.Cookies["expo-invite"]),busy=jobs.Count,capacity=2,profiles,samples,foods=ExpoCorrections.List}));
        app.MapPost("/api/jobs",async Task<IResult>(HttpContext c)=>{
            var request=c.Request;
            var id=Session(c);
            if(id==null)return Error(403,"請重新整理體驗頁。");
            if(!health.Ready)return Error(503,"辨識服務尚未就緒，請稍候。");
            // Keep simulated allergies and medication choices out of URLs.
            // Older guest clients can still submit through the query string.
            var header=request.Headers["X-HSN-Profile"];
            var legacy=request.Query["profile"];
            if(header.Count>1||legacy.Count>1||(header.Count>0&&legacy.Count>0))
                return Error(400,"請確認飲食設定。");
            var profile=header.Count==1 ? header.ToString() : legacy.ToString();
            if(!ExpoSafety.Valid(profile))return Error(400,"請選擇體驗情境。");
            if(request.ContentType is not ("image/jpeg" or "image/png" or "image/webp"))return Error(415,"請選擇可讀取的照片。");
            var preset=request.Query["sample"].ToString();
            var sample=samples.FirstOrDefault(x=>x.id==preset);
            if(preset.Length>0 && (sample==null||request.ContentLength is >0 || request.Headers.TransferEncoding.Count>0))
                return Error(400,"請重新選擇範例。");
            if(sample==null && request.ContentLength is not (>=32 and <=ExpoImages.Limit))return Error(413,"照片大小不符，請重拍或縮小後再試。");
            if(!await serial.WaitAsync(0,c.RequestAborted))return Error(429,"有多人上傳，請稍候。");
            try{
                using var limit=CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
                limit.CancelAfter(TimeSpan.FromSeconds(20));
                byte[] bytes;
                if(sample!=null)
                    bytes=await ExpoImages.ReadSampleAsync(sample.id,limit.Token);
                else {
                    bytes=new byte[(int)request.ContentLength!.Value];
                    await request.Body.ReadExactlyAsync(bytes,limit.Token);
                }
                if(bytes.Length>ExpoImages.Limit || sample==null &&
                    !API_HSN_DDM.Services.ImageInputValidator.IsSupportedImage(bytes,request.ContentType))
                    return Error(415,"讀不到這張照片，請換一張。");
                var (job,code)=jobs.Submit(id,profile,bytes,!Local(c),request.Cookies["expo-invite"],sample!=null,Visit(c));
                return job==null?Error(code,code switch{409=>"已有辨識進行中，請稍候。",403=>"展場已暫停，請重新掃碼。",_=>"目前已滿，請稍後再試。"}):Results.Json(job,statusCode:202);
            }finally{serial.Release();}
        });
        app.MapMethods("/api/jobs/{id}",["GET","DELETE"],(HttpContext c,string id)=>{
            var visit=Visit(c);
            var found=jobs.View(Session(c)??"",id,c.Request.Method=="DELETE",visit);
            return found==null?Error(404,"這次體驗已結束。"):Results.Json(found);
        });
        app.MapPost("/api/jobs/{id}/share",async Task<IResult>(HttpContext c,string id)=>{
            var req=c.Request;var owner=Session(c);
            var preset=req.Query["sample"].ToString();
            var sample=samples.FirstOrDefault(x=>x.id==preset);
            if(owner==null||req.ContentType is not ("image/jpeg" or "image/png" or "image/webp")||
               (preset.Length>0 && (sample==null||req.ContentLength is >0||req.Headers.TransferEncoding.Count>0))||
               (sample==null&&req.ContentLength is not (>=32 and <=ExpoImages.Limit)))return Error(400,"請重選餐點。");
            if(!await serial.WaitAsync(0,c.RequestAborted))return Error(429,"請稍後再試。");
            byte[] bytes=[];
            try{
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
                timeout.CancelAfter(TimeSpan.FromSeconds(20));
                if(sample!=null) bytes=await ExpoImages.ReadSampleAsync(sample.id,timeout.Token);
                else
                {
                    bytes=new byte[(int)req.ContentLength!.Value];
                    await req.Body.ReadExactlyAsync(bytes,timeout.Token);
                    if(!API_HSN_DDM.Services.ImageInputValidator.IsSupportedImage(bytes,req.ContentType))
                        return Error(415,"照片格式不符。");
                }
                var pin=jobs.Share(owner,id,bytes,req.Cookies["expo-invite"],Visit(c));
                return pin==null?Error(409,"暫時無法交接，請重掃體驗碼或稍後再試。"):Results.Json(new{pin});
            }finally{Array.Clear(bytes);serial.Release();}
        });
        MapMealComparison(app,jobs,health,serial);
        MapVisits(app,jobs);
        app.MapPost("/desk/claim", (HttpContext context,Pickup item)=>{
            var nonce=context.Request.Headers["X-HSN-Nonce"].ToString();
            if (bridge==null || !ExpoBridge.ValidPin(item.Pin) || !ExpoBridge.ValidNonce(nonce) ||
                !ExpoBridge.Matches(context.Request.Headers["X-HSN-Proof"].ToString(),bridge.Request(nonce,item.Pin)))
                return Error(403,"請登入展場 HSN 取件。");
            var receipt=jobs.Claim(item.Pin);
            if(receipt==null)return Error(404,"代碼錯誤、已取件或已失效。");
            var payload=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new {
                receipt.Value.Photo, Data=receipt.Value.Original
            });
            Array.Clear(receipt.Value.Photo);
            context.Response.Headers["X-HSN-Proof"]=bridge.Reply(nonce,payload);
            return Results.Bytes(payload,"application/json");
        });
        app.MapGet("/desk/status",()=>Results.Json(new{
            kind="HSN-Expo-1", version="20261219.2",pid=Environment.ProcessId,deskPort,
            health.Ready,health.Full,health.Ddm,health.Api,health.Studio,health.Model,health.Time,
            queue=jobs.Stats(),address=Lan?.Host,encrypted=Lan?.Port==443,
            accepting=jobs.Accepting,code=jobs.Key?[..8]
        }));
        app.MapPost("/desk/{action}",(string action)=>{
            if(action=="open"&&Lan!=null&&health.Ready&&Lan.Connected)jobs.SetOpen(true);
            else if(action=="pause")jobs.SetOpen(false);
            else if(action=="clear")jobs.ClearVisitors();
            else if(action=="shutdown"){
                jobs.ClearVisitors();
                _=Task.Run(async()=>{await Task.Delay(350);app.Lifetime.StopApplication();});
            }
            else return Error(409,"先完成展場網路檢查。");
            return Results.Ok();
        });
        app.MapGet("/desk/qr.png",()=>Lan!=null&&jobs.Key is string key?Png(Lan.Url(key)):Results.NotFound());
        app.MapPost("/desk/wifi/qr",(Wifi wifi)=>{
            if(string.IsNullOrWhiteSpace(wifi.Name)||wifi.Name.Length>32||wifi.Pass is not {Length:>=8 and <=63}||wifi.Name.Any(char.IsControl)||wifi.Pass.Any(char.IsControl))
                return Error(400,"請填寫展場專用 Wi-Fi 名稱與密碼。");
            static string Escape(string v)=>string.Concat(v.Select(ch=>";,:\"\\".Contains(ch)?"\\"+ch:ch.ToString()));
            return Png($"WIFI:T:WPA;S:{Escape(wifi.Name)};P:{Escape(wifi.Pass)};;");
        });
    }
    public record Wifi(string Name,string Pass);
    public record Pickup(string Pin);
}


