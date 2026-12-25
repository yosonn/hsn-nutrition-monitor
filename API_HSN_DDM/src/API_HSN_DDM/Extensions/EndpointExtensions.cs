using API_HSN_DDM.Interfaces;

namespace API_HSN_DDM.Extensions
{
    public static class EndpointExtensions
    {
        public static void MapEndpoints(this IEndpointRouteBuilder app)
        {
            var endpoints = app.ServiceProvider.GetServices<IEndPoint>();
            foreach (var endpoint in endpoints)
            {
                endpoint.MapEndpoint(app);
            }
        }
    }
}
