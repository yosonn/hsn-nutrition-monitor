using Microsoft.AspNetCore.Routing;

namespace API_HSN.Interfaces;

public interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}