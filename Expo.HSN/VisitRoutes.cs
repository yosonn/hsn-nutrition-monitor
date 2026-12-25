using Expo.HSN;
using Expo.HSN.Engine;

public partial class Program
{
    // Requests are intentionally tiny: no account id, meal text, patient data or
    // claimed nutritional values from the browser. All ids are bounded random tokens.
    private static void MapVisits(WebApplication app, Jobs jobs)
    {
        static bool Ticket(string id) => id.Length == 48 && id.All(char.IsAsciiHexDigit);
        app.MapDelete("/api/visit",(HttpContext c)=>
        {
            if(Session(c) is not { } owner || !ValidVisit(Visit(c)))return Results.NotFound();
            jobs.End(owner,Visit(c));
            return Results.NoContent();
        });
        app.MapDelete("/api/visit/entries/{id}",(HttpContext c,string id)=>
            Session(c) is { } owner && ValidVisit(Visit(c)) && Ticket(id) && jobs.DeleteEntry(owner,Visit(c),id)
                ? (IResult)Results.NoContent() : Results.NotFound());
        app.MapPost("/api/visit/{action}",async Task<IResult>(HttpContext c,string action)=>
        {
            var visit=Visit(c);
            var req=c.Request;
            if(Session(c) is not { } owner || !ValidVisit(visit)) return Error(403,"請重新整理體驗頁。");
            if(req.ContentLength is > 0 || req.Headers.TransferEncoding.Count>0)return Error(400,"體驗設定格式錯誤。");
            var profile=req.Headers["X-HSN-Profile"].ToString();
            if(!ExpoSafety.Valid(profile))return Error(400,"請選擇體驗情境。");
            var meal=req.Query["meal"].ToString();
            if(action=="recipes")
            {
                var source=req.Query["source"].ToString();
                if(!ExpoReport.MealType(meal) || source is not ("eat_out" or "self_cook" or "convenience_store"))
                    return Error(400,"請選擇餐別與取得方式。");
                return Results.Json(ExpoReport.Recipes(profile,meal,source,jobs.Diary(owner,visit)));
            }
            if(action=="day")
            {
                var rows=jobs.Diary(owner,visit);
                if(rows.Length==0)return Error(404,"目前沒有體驗紀錄。");
                return Results.Json(await ExpoReport.AnalyzeAsync(rows,profile,true,c.RequestAborted));
            }
            if(action is not ("compare" or "save" or "preview" or "revise"))return Results.NotFound();
            var id=req.Query["id"].ToString();
            if(!Ticket(id)||jobs.Original(owner,visit,id) is not { } result)
                return Error(404,"這份餐點已過期，請重新選擇。");
            if(action=="revise")
            {
                var initial=jobs.Initial(owner,visit,id);
                if(initial==null)return Error(404,"這份餐點已過期。");
                if(!ExpoCorrections.TryRevise(initial,req.Headers["X-HSN-Items"].ToString(),
                    req.Headers["X-HSN-Grams"].ToString(),out var correction))
                    return Error(400,"請選 1 至 16 項不重複的食材，重量為 1 至 3,000 公克。");
                var viewed=await ExpoReport.CompareAsync(correction??initial,profile,c.RequestAborted);
                c.RequestAborted.ThrowIfCancellationRequested();
                var code=jobs.Revise(owner,visit,id,result,correction==null?null:viewed,req.Cookies["expo-invite"]);
                if(code!=200)return Error(code,code==409?"這餐已記入日誌或比對中，無法修改原始食材。":"這次體驗已結束。");
                return Results.Json(viewed);
            }
            if(action=="compare")
                return Results.Json(await ExpoReport.CompareAsync(result,profile,c.RequestAborted));
            var raw=req.Query["left"].ToString();
            if(!ExpoReport.MealType(meal)||raw.Length>64)return Error(400,"請確認餐別及剩餘比例。");
            var values=raw.Split(',');
            var fractions=new int[values.Length];
            if(values.Length!=result.Portions.Length)return Error(400,"請逐項填寫剩餘比例。");
            for(var i=0;i<values.Length;i++)
                if(values[i].Length is <1 or >3||!values[i].All(char.IsAsciiDigit)||
                    !int.TryParse(values[i],out fractions[i])||fractions[i]>100)
                    return Error(400,"剩餘比例須介於 0% 到 100%。");
            var entry = new ExpoReport.Entry(id,result,meal,fractions);
            var single=await ExpoReport.AnalyzeAsync([entry],profile,false,c.RequestAborted);
            if(action=="save")
            {
                c.RequestAborted.ThrowIfCancellationRequested();
                var code=jobs.Store(owner,visit,entry,!Local(c),req.Cookies["expo-invite"]);
                if(code!=200)return Error(code,code switch
                {
                    409=>"本次最多存 8 餐，請先移除一餐。",
                    429=>"體驗人數較多，請稍後再試。",
                    _=>"這次體驗已結束，請重新進入。"
                });
            }
            return Results.Json(single);
        });
    }
}
