using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;

namespace Expo.HSN;

internal record Venue(IPAddress Address,int Port,string Host,X509Certificate2? Certificate)
{
    public virtual bool Connected=>OnAdapter(Address);
    public static Venue? Load()
    {
        var ip=Environment.GetEnvironmentVariable("HSN_EXPO_IP");
        if(string.IsNullOrEmpty(ip))return null;
        var port=Environment.GetEnvironmentVariable("HSN_EXPO_PORT");
        var addr=IPAddress.Parse(ip);
        if(!OnAdapter(addr))throw new InvalidOperationException("找不到獨立的 I225-LM 展場網路。");
        if(port=="5088")return new(addr,5088,ip+":5088",null);
        if(port!="443")throw new InvalidOperationException("不支援此連接埠。");
        var domain=Environment.GetEnvironmentVariable("HSN_EXPO_HOST")??"";
        if(Uri.CheckHostName(domain)!=UriHostNameType.Dns||!domain.Contains('.')) throw new InvalidOperationException("請填寫憑證的 DNS 名稱。");
        using var store=new X509Store(StoreName.My,StoreLocation.CurrentUser);
        store.Open(OpenFlags.ReadOnly|OpenFlags.OpenExistingOnly);
        var cert=store.Certificates.Find(X509FindType.FindByThumbprint,Environment.GetEnvironmentVariable("HSN_EXPO_CERT")??"",false).OfType<X509Certificate2>().Single();
        using var chain=new X509Chain();
        chain.ChainPolicy.DisableCertificateDownloads=true;
        chain.ChainPolicy.RevocationMode=X509RevocationMode.Offline;
        chain.ChainPolicy.ApplicationPolicy.Add(new System.Security.Cryptography.Oid("1.3.6.1.5.5.7.3.1"));
        if(!cert.HasPrivateKey||cert.Subject==cert.Issuer||!cert.MatchesHostname(domain,false,false)||!chain.Build(cert))throw new InvalidOperationException("憑證、有效期、名稱或離線信任鏈不符。");
        return new(addr,443,domain,cert);
    }
    public static bool OnAdapter(IPAddress addr)
    {
        try
        {
            var a=addr.GetAddressBytes();
            if(a.Length!=4||a[0]!=192||a[1]!=168||a[3] is 0 or 255)return false;
            var adapters=NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.OperationalStatus==OperationalStatus.Up).ToArray();
            // Windows launcher separately verifies the campus adapter and its default route.
            // Never bind that interface, even during a two-cable rehearsal.
            if(adapters.Any(n=>n.Description.Contains("I219-LM",StringComparison.OrdinalIgnoreCase)&&
                n.GetIPProperties().UnicastAddresses.Any(v=>v.Address.AddressFamily==AddressFamily.InterNetwork&&
                v.Address.GetAddressBytes().AsSpan(0,3).SequenceEqual(a.AsSpan(0,3)))))return false;
            return adapters.Any(n=>n.Description.Contains("I225-LM",StringComparison.OrdinalIgnoreCase)&&
                n.GetIPProperties().UnicastAddresses.Any(v=>v.Address.Equals(addr)&&v.PrefixLength==24));
        }catch{return false;}
    }
    public bool Accepts(IPAddress? remote)
    {
        return remote?.AddressFamily==AddressFamily.InterNetwork && remote.GetAddressBytes().AsSpan(0,3).SequenceEqual(Address.GetAddressBytes().AsSpan(0,3)) && !remote.Equals(Address);
    }
    public string Url(string key)=>(Port==443?"https://":"http://")+Host+"/join/"+key;
}

internal sealed class ServicesHealth(IHttpClientFactory clients,Jobs jobs,IHostApplicationLifetime life,Venue? lan,int deskPort=5095):BackgroundService
{
    public volatile bool Ready;
    public volatile bool Full;
    public volatile bool Studio;
    public volatile bool Api;
    public volatile bool Ddm;
    public volatile bool Model;
    public string? Time{get;private set;}
    static async Task<bool> Check(HttpClient client,string url,bool model=false)
    {
        try{
            using var reply=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead);
            if(model){
                var body=await reply.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
                return reply.IsSuccessStatusCode&&body.GetProperty("ok").GetBoolean()&&body.GetProperty("modelInstalled").GetBoolean();
            }
            return (int)reply.StatusCode is >=200 and <400 or 401;
        }catch{return false;}
    }
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        using var http=clients.CreateClient("health");
        while(!ct.IsCancellationRequested)
        {
            if(lan!=null&&!lan.Connected)
            {
                jobs.ClearVisitors();
                life.StopApplication();return;
            }
            var results=await Task.WhenAll(Check(http,"http://127.0.0.1:18010/health",true),
                Check(http,$"http://127.0.0.1:{deskPort}/login"),Check(http,"http://127.0.0.1:5080/signin"),
                Check(http,"http://127.0.0.1:15211/healthz"),Check(http,"http://127.0.0.1:15222/healthz"),Check(http,"http://127.0.0.1:11435/api/version"));
            Model=results[5]; Ready=results[0]&&Model;Full=results[1];Studio=results[2];Api=results[3];Ddm=results[4];Time=DateTimeOffset.Now.ToString("O");
            await Task.Delay(5000,ct);
        }
    }
}

