using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;
using Microsoft.AspNetCore.Mvc;

namespace API_HSN_DDM.EndPoints
{
    /// <summary>
    /// 飲食禁忌與過敏原。路由與動詞刻意與 DiseaseEndPoints 對齊，
    /// 前端兩區塊的呼叫方式一致，維護時不需要記兩套規則。
    /// </summary>
    public class RestrictionEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("restriction").WithTags("飲食禁忌與過敏原 (Restriction)")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            group.MapPost("/GetRestrictionCategories", async (IHsnHttpServices svc) =>
                Results.Ok(await svc.GetDietRestrictionCategoriesAsync()));

            group.MapPost("/GetUserRestrictions", async (IHsnHttpServices svc, [AsParameters] EmployeeQueryDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return RestrictionResult.Fail("employeeId 不得為空");
                return Results.Ok(await svc.GetUserDietRestrictionsAsync(dto.EmployeeId));
            });

            group.MapPost("/AddUserRestriction", async (IHsnHttpServices svc, UserDietRestrictionCreateDto dto) =>
            {
                if (string.IsNullOrWhiteSpace(dto.EmployeeId))
                    return RestrictionResult.Fail("employeeId 不得為空");
                if (dto.RestrictionId <= 0)
                    return RestrictionResult.Fail("restrictionId 不得為空或無效");
                return Results.Ok(await svc.AddUserDietRestrictionAsync(dto));
            });

            group.MapDelete("/RemoveUserRestriction", async (IHsnHttpServices svc, [FromQuery] string userRestrictionId) =>
            {
                if (string.IsNullOrWhiteSpace(userRestrictionId))
                    return RestrictionResult.Fail("userRestrictionId 不得為空");
                return Results.Ok(await svc.RemoveUserDietRestrictionAsync(userRestrictionId));
            });
        }
    }

    file static class RestrictionResult
    {
        public static IResult Fail(string error, int statusCode = 400) =>
            Results.Json(new { status = 0, description = "Failed", results = (object?)null, error }, statusCode: statusCode);
    }
}
