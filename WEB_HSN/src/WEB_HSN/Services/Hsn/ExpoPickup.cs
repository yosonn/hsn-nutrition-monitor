using System.Net.Http.Headers;
using System.Text.Json;
using HSN.Exhibition;
using HSN.Photos;
using WEB_HSN.Dtos.Hsn;

namespace WEB_HSN.Services.Hsn;

// Only an authenticated local Blazor circuit in the exhibition build can redeem
// a ticket. Never accept nutrient values, claims or profile data from the browser.
internal sealed class ExpoPickup(ExpoBridge bridge,IHttpClientFactory clients)
{
    internal bool Enabled => bridge.Enabled;
    internal sealed record Receipt(byte[] Photo,GpuFoodDataDto Data);

    internal async Task<Receipt?> CollectAsync(string code,string token)
    {
        if (!Enabled || !ExpoBridge.ValidPin(code) || string.IsNullOrWhiteSpace(token)) return null;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
        var ct = timeout.Token;
        using var http = clients.CreateClient("AuthSession");
        using (var check = new HttpRequestMessage(HttpMethod.Get, "/auth/session"))
        {
            check.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var session = await http.SendAsync(check, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!session.IsSuccessStatusCode) throw new InvalidOperationException("登入狀態無法確認。");
        }
        using var transport = new SocketsHttpHandler { AllowAutoRedirect=false, UseCookies=false, UseProxy=false };
        using var local = new HttpClient(transport) { MaxResponseContentBufferSize=7*1024*1024 };
        const string desk="http://127.0.0.1:5089";
        using var request=new HttpRequestMessage(HttpMethod.Post,desk+"/desk/claim");
        var nonce=ExpoBridge.NewNonce();
        request.Headers.Add("Origin",desk);
        request.Headers.Add("X-HSN","1");
        request.Headers.Add("X-HSN-Nonce",nonce);
        request.Headers.Add("X-HSN-Proof",bridge.Request(nonce,code));
        request.Content=JsonContent.Create(new{pin=code});
        using var response=await local.SendAsync(request,ct);
        if(response.StatusCode==System.Net.HttpStatusCode.NotFound) return null;
        if(response.StatusCode==System.Net.HttpStatusCode.TooManyRequests) throw new PickupBusyException();
        response.EnsureSuccessStatusCode();
        var payload=await response.Content.ReadAsByteArrayAsync(ct);
        if(!response.Headers.TryGetValues("X-HSN-Proof",out var signatures) ||
           !ExpoBridge.Matches(signatures.Single(),bridge.Reply(nonce,payload)))
            throw new InvalidDataException();
        var receipt=JsonSerializer.Deserialize<Receipt>(payload,JsonSerializerOptions.Web);
        if(receipt?.Data?.Analysis is not { Ingredients.Count: >0, Nutrition: not null } analysis ||
           string.IsNullOrWhiteSpace(analysis.FoodName) || receipt.Photo is not { Length: >0 and <=4194304 } ||
           MealPhotoFormat.Detect(receipt.Photo)!="image/jpeg") throw new InvalidDataException();
        receipt.Data.FoodConflicts=null;
        receipt.Data.AgentReport=null;
        return receipt;
    }
}

internal sealed class PickupBusyException : Exception;
