using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;
using Microsoft.AspNetCore.Mvc;

namespace API_HSN_DDM.EndPoints
{
    public class DiseaseEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("disease").WithTags("疾病管理 (Disease)")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            group.MapPost("/GetDiseaseCategories", async (IHsnHttpServices svc) =>
                Results.Ok(await svc.GetDiseaseCategoriesAsync()));

            // [AsParameters]：前端是 POST + query string、body 為空
            group.MapPost("/GetUserDiseases", async (IHsnHttpServices svc, [AsParameters] EmployeeQueryDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "employeeId 不得為空" }, statusCode: 400);
                return Results.Ok(await svc.GetUserDiseasesAsync(dto.EmployeeId));
            });

            group.MapPost("/AddUserDisease", async (IHsnHttpServices svc, UserDiseaseCreateDto dto) =>
                Results.Ok(await svc.AddUserDiseaseAsync(dto)));

            group.MapDelete("/RemoveUserDisease", async (IHsnHttpServices svc, [FromQuery] string userDiseaseId) =>
                Results.Ok(await svc.RemoveUserDiseaseAsync(userDiseaseId)));
        }
    }
}
