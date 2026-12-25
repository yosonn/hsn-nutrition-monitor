using System.Diagnostics;
using System.Security.Cryptography;
using API_HSN_DDM.Services;
using Expo.HSN.Engine;

namespace Expo.HSN;

internal sealed partial class Jobs(HttpClient foodnet, ILogger<Jobs> log): BackgroundService
{
    internal static string Nonce() => Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
    sealed class Ticket(string owner,string profile,byte[] jpeg,bool visitor,bool fromGallery,string visit)
    {
        public readonly string Id=Nonce(),Owner=owner,Profile=profile,Visit=visit;
        public readonly byte[] Digest=SHA256.HashData(jpeg);
        public byte[]? Handoff;
        public string? Pickup;
        public DateTimeOffset Deadline;
        public readonly bool Visitor=visitor;
        public readonly bool FromGallery=fromGallery;
        public readonly CancellationTokenSource Cancel=new();
        public byte[] Bytes=jpeg;
        public string Status="queued";
        public ExpoResult? Result;
        public Ticket? Parent;
        public ExpoResult? Adjusted;
        public ExpoResult? Meal;
        public byte[]? After;
        public ExpoReport.PhotoAssessment? Comparison;
        public DateTimeOffset Expires=DateTimeOffset.UtcNow.AddMinutes(10);
        public string? Error;
        public bool Pending=>Status is "queued" or "running";
        public object View(int position)=>new { id=Id,status=Status,position,result=Adjusted??Result,comparison=Comparison,message=Error };
    }

    readonly object gate=new();
    readonly SemaphoreSlim signal=new(0);
    readonly List<Ticket> tickets=new();
    Ticket? active;
    string? key;
    int completed,failed;
    long lastMs;
    public bool Accepting{ get{lock(gate)return key!=null;} }
    public string? Key{get{lock(gate)return key;} }
    public void SetOpen(bool open)
    {
        lock(gate)key=open?(key??Nonce()):null;
    }
    public bool Authorized(string? v){ lock(gate)return key!=null && key==v; }
    int CountUnsafe=>tickets.Count(t=>t.Status=="queued")+(active==null?0:1);
    public int Count{get{lock(gate)return CountUnsafe;}}
    public object Stats(){lock(gate)return new {completed,failed,lastMs,busy=CountUnsafe,capacity=2};}
    public object? View(string owner,string id,bool delete,string visit)
    {
        lock(gate)
        {
            Sweep();
            var t=tickets.FirstOrDefault(t=>t.Id==id&&t.Owner==owner&&t.Visit==visit);
            if(t==null)return null;
            if(delete){Forget(t);return new {closed=true};}
            return Show(t);
        }
    }
    object Show(Ticket t)=>t.View(t.Status=="queued" ? (active==null?0:1)+tickets.TakeWhile(x=>x!=t).Count(x=>x.Status=="queued")+1:t.Status=="running"?1:0);
    public (object? Job,int Code) Submit(string owner,string profile,byte[] jpeg,bool visitor,string? access,bool fromGallery,string visit="")
    {
        lock(gate)
        {
            Sweep();
            if(visitor && !Authorized(access))return(null,403);
            var previous=tickets.FirstOrDefault(x=>x.Owner==owner&&x.Visit==visit&&x.Pending);
            if(previous!=null)return(null,409);
            if(CountUnsafe>=2)return(null,429);
            foreach(var old in tickets.Where(x=>x.Owner==owner&&x.Visit==visit).ToArray())Forget(old);
            if(tickets.Count>=256) return(null,429);
            var t=new Ticket(owner,profile,jpeg,visitor,fromGallery,visit);
            tickets.Add(t);
            signal.Release();
            return(Show(t),202);
        }
    }
    public void ClearVisitors()
    {
        lock(gate)
        {
            key=null;
            foreach(var t in tickets.Where(t=>t.Visitor).ToArray())Forget(t);
            foreach(var k in books.Where(p=>p.Value.Visitor).Select(p=>p.Key).ToArray())books.Remove(k);
        }
    }
    // The phone explicitly resubmits its image only when the owner chooses to share it.
    // Ordinary previews keep only a digest and their result, never a downloadable image.
    public string? Share(string owner,string id,byte[] bytes,string? invite,string visit="")
    {
        var hash=SHA256.HashData(bytes);
        Ticket? item;
        lock(gate)
        {
            Sweep();
            item=tickets.FirstOrDefault(t=>t.Id==id&&t.Owner==owner&&t.Visit==visit&&t.Status=="done"&&
                 CryptographicOperations.FixedTimeEquals(t.Digest,hash));
            if(item==null || (item.Visitor&&!Authorized(invite)))return null;
            if(item.Pickup!=null)return item.Pickup;
            if(tickets.Count(t=>t.Pickup!=null)>=4)return null;
        }
        var clean=ExpoImages.Reencode(bytes);
        lock(gate)
        {
            if(!tickets.Contains(item)||item.Pickup!=null||tickets.Count(t=>t.Pickup!=null)>=4||
                (item.Visitor&&!Authorized(invite))){Array.Clear(clean);return null;}
            item.Handoff=clean;
            item.Deadline=DateTimeOffset.UtcNow.AddMinutes(2);
            string pin;
            do pin=RandomNumberGenerator.GetInt32(100000,1000000).ToString();
            while(tickets.Any(t=>t.Pickup==pin));
            return item.Pickup=pin;
        }
    }
    public (byte[] Photo, object Original)? Claim(string pin)
    {
        lock(gate)
        {
            Sweep();
            var t=tickets.FirstOrDefault(t=>t.Pickup==pin);
            if(t?.Handoff==null||t.Result?.Original==null)return null;
            var bytes=t.Handoff;t.Pickup=null;t.Handoff=null;
            return (bytes,t.Result.Original);
        }
    }
    static void Withdraw(Ticket t)
    {
        if(t.Handoff!=null)Array.Clear(t.Handoff);
        t.Pickup=null;t.Handoff=null;
    }
    void Sweep(){
        var now=DateTimeOffset.UtcNow;
        foreach(var k in books.Where(p=>p.Value.Expires<=now).Select(p=>p.Key).ToArray())books.Remove(k);
        foreach(var t in tickets.Where(t=>t.Expires<=now).ToArray())Forget(t);
        foreach(var t in tickets.Where(t=>t.Pickup!=null&&t.Deadline<=now))Withdraw(t);
    }
    void Forget(Ticket t)
    {
        if(!tickets.Remove(t))return;
        if(t.Parent==null)
            foreach(var child in tickets.Where(x=>x.Parent==t).ToArray())Forget(child);
        t.Result=t.Adjusted=null;Withdraw(t);
        if(t==active){t.Cancel.Cancel();return;}
        ClearPhotos(t);t.Cancel.Dispose();
    }
    static void ClearPhotos(Ticket t)
    {
        Array.Clear(t.Bytes);t.Bytes=[];
        if(t.After!=null){Array.Clear(t.After);t.After=null;}
        t.Meal=null;
    }
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while(!stoppingToken.IsCancellationRequested)
        {
            await signal.WaitAsync(TimeSpan.FromSeconds(5),stoppingToken);
            Ticket? t;
            lock(gate)
            {
                Sweep();
                t=tickets.FirstOrDefault(x=>x.Status=="queued");
                if(t==null)continue;
                active=t;t.Status="running";
            }
            var timer=Stopwatch.StartNew();
            ExpoResult? result=null;
            ExpoReport.PhotoAssessment? comparison=null;
            byte[]? clean=null,after=null;
            int code=0;
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(t.Cancel.Token,stoppingToken);
            stop.CancelAfter(TimeSpan.FromSeconds(100));
            try
            {
                clean=ExpoImages.ForVision(t.Bytes);
                if(t.After!=null&&t.Meal!=null)
                {
                    after=ExpoImages.ForVision(t.After);
                    comparison=await ExpoReport.ComparePhotosAsync(foodnet,t.Meal,clean,after,stop.Token);
                }
                else
                {
                    var preview=await ExpoEngine.AnalyzeAsync(foodnet,clean,t.Profile,stop.Token);
                    var report=await ExpoReport.BuildAsync(preview,t.Profile,stop.Token);
                    result=preview with { Summary=report.Brief, Detail=report.Detail };
                }
            }
            catch(InvalidDataException){code=415;}
            catch(ImageRecognitionException e){code=ImageRecognitionErrorMapping.ToHttpStatus(e.Failure);}
            catch(OperationCanceledException){code=504;}
            catch(HttpRequestException){code=503;}
            catch(Exception e){code=500;log.LogWarning("Preview exception {Category}",e.GetType().Name);}
            finally
            {
                if(clean!=null&&!ReferenceEquals(clean,t.Bytes))Array.Clear(clean);
                if(after!=null&&!ReferenceEquals(after,t.After))Array.Clear(after);
                ClearPhotos(t);
                lock(gate)
                {
                    active=null;
                    if(tickets.Contains(t))
                    {
                        lastMs=timer.ElapsedMilliseconds;t.Result=result;t.Comparison=comparison;
                        t.Status=result==null&&comparison==null?"error":"done";
                        t.Expires=DateTimeOffset.UtcNow.AddMinutes(10);
                        if(t.Status=="done")completed++;
                        else
                        {
                            failed++;
                            t.Error=code switch{
                             422=>"看不清楚餐點，請讓食物填滿畫面再拍一次。",
                             415=>"圖片讀取失敗，請重新拍攝或選擇其他照片。",
                             429=>"辨識服務忙碌，請稍後再試。",
                             503=>"本機辨識服務暫停，請通知攤位人員。",
                             504=>"這次辨識時間較長，請稍後重試。",
                             _=>"這次未取得完整結果，請換張照片重試。"};
                        }
                        log.LogInformation("Preview code {Code}, elapsed {Time} ms",code,lastMs);
                    }
                    else t.Cancel.Dispose();
                }
            }
        }
    }
}

