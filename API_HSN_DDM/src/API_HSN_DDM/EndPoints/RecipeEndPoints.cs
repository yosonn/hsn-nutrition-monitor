using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;

namespace API_HSN_DDM.EndPoints
{
    public class RecipeEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("recipe").WithTags("食譜管理 (Recipe)").RequireAuthorization();

            group.MapPost("/GetRecipeList", async (IHsnHttpServices svc, RecipeQueryDto dto) =>
                Results.Ok(await svc.GetRecipeListAsync(dto)));

            group.MapPost("/GetRecipeById", async (IHsnHttpServices svc, RecipeIdDto dto) =>
                Results.Ok(await svc.GetRecipeByIdAsync(dto.RecipeId)));
        }
    }
}
