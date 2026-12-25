using System.Security.Cryptography;
using API_HSN_DDM.Services;
using Expo.HSN;
using Expo.HSN.Engine;
using Microsoft.AspNetCore.Http.Features;

public partial class Program
{
    // Raw, bounded concatenation avoids multipart buffering to disk. Each photo is
    // capped separately. A sample name can only select a whitelisted local PNG.
    private static void MapMealComparison(WebApplication app, Jobs jobs, ServicesHealth health, SemaphoreSlim serial)
    {
        app.MapPost("/api/jobs/{id}/leftover", async Task<IResult>(HttpContext c,string id)=>
        {
            if(Session(c) is not { } owner || !ValidVisit(Visit(c)) || id.Length!=48 || !id.All(char.IsAsciiHexDigit))
                return Results.NotFound();
            if(!health.Ready)return Error(503,"辨識服務尚未就緒，請稍候。");
            var req=c.Request;
            var name=req.Query["sample"].ToString();
            var preset=name.Length>0;
            var example=req.Query["example"].ToString()=="1";
            if((preset && !ExpoImages.Gallery.Any(x=>x.Id==name)) || (example&&(!preset||!ExpoImages.HasAfter(name))))
                return Error(400,"請重新選擇餐後照片。");
            if(req.Headers.TransferEncoding.Count!=0 || req.ContentType!="application/octet-stream")
                return Error(415,"請重新選擇照片。");
            if(!int.TryParse(req.Headers["X-HSN-Before-Size"].ToString(),out var prefix) ||
               (preset?prefix!=0:prefix is <32 or >ExpoImages.Limit))
                return Error(400,"請重新選擇餐前照片。");
            var length=req.ContentLength??0;
            if(length<0 || length>ExpoImages.Limit*2 ||
               (example?length!=0:length-prefix is <32 or >ExpoImages.Limit))
                return Error(413,"餐後照片太大或不完整，請重拍或縮小後再試。");
            if(length>ExpoImages.Limit)
            {
                if(c.Features.Get<IHttpMaxRequestBodySizeFeature>() is not {IsReadOnly:false} size)
                    return Error(413,"請縮小照片後重試。");
                size.MaxRequestBodySize=ExpoImages.Limit*2L;
            }
            if(!await serial.WaitAsync(0,c.RequestAborted))return Error(429,"有多人上傳，請稍候。");
            byte[]? before=null,after=null;
            try
            {
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted);
                timeout.CancelAfter(TimeSpan.FromSeconds(30));
                before=preset?await ExpoImages.ReadSampleAsync(name,timeout.Token):new byte[prefix];
                if(!preset)await req.Body.ReadExactlyAsync(before,timeout.Token);
                after=example?await ExpoImages.ReadSampleAsync(name,timeout.Token,true):new byte[(int)length-prefix];
                if(!example)await req.Body.ReadExactlyAsync(after,timeout.Token);
                if(!ImageInputValidator.TryDetectContentType(after,out _) || !ImageInputValidator.TryDetectContentType(before,out _))
                    return Error(415,"讀不到照片，請重新選擇。");
                var (job,code)=jobs.Compare(owner,Visit(c),id,before,after,c.Request.Cookies["expo-invite"]);
                if(job==null)return Error(code,code switch{
                    403=>"本次體驗已結束。",
                    404=>"餐前紀錄已過期或照片不符，請重新辨識。",
                    409=>"這份餐點正在比對，請稍候。",
                    _=>"目前已滿，請稍後再試。"});
                before=after=null; // Ownership passes to the bounded worker.
                return Results.Json(job,statusCode:202);
            }
            finally
            {
                if(before!=null)Array.Clear(before);
                if(after!=null)Array.Clear(after);
                serial.Release();
            }
        });
    }
}

namespace Expo.HSN
{
    internal sealed partial class Jobs
    {
        internal (object? Job,int Code) Compare(string owner,string visit,string id,byte[] before,byte[] after,string? invite)
        {
            var hash=SHA256.HashData(before);
            lock(gate)
            {
                Sweep();
                var meal=tickets.FirstOrDefault(t=>t.Id==id && t.Owner==owner && t.Visit==visit && t.Status=="done" && t.Parent==null);
                if(meal?.Result==null || !CryptographicOperations.FixedTimeEquals(hash,meal.Digest))return(null,404);
                if(meal.Visitor&&!Authorized(invite))return(null,403);
                if(tickets.Any(t=>t.Owner==owner && t.Visit==visit && t.Pending))return(null,409);
                if(CountUnsafe>=2)return(null,429);
                foreach(var old in tickets.Where(t=>t.Parent==meal).ToArray())Forget(old);
                if(tickets.Count>=256)return(null,429);
                var job=new Ticket(owner,meal.Profile,before,meal.Visitor,false,visit)
                  { Parent=meal, After=after, Meal=meal.Adjusted??meal.Result };
                tickets.Add(job);signal.Release();
                return(Show(job),202);
            }
        }
    }
}
