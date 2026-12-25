using API_HSN.Interfaces;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace API_HSN.Extensions;

public static class EndpointExtensions
{
    /// <summary>
    /// 自動註冊所有實作了 IEndpoint 介面的端點 (參考 PCC 架構)
    /// </summary>
    public static void MapEndpoints(this IEndpointRouteBuilder app)
    {
        // 從服務提供者中取得所有註冊為 IEndpoint 的服務
        var endpoints = app.ServiceProvider.GetServices<IEndpoint>();

        foreach (var endpoint in endpoints)
        {
            // 執行每個端點類別內定義的路由映射
            endpoint.MapEndpoint(app);
        }
    }
}