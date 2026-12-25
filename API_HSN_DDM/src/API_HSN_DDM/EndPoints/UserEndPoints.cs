using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;

namespace API_HSN_DDM.EndPoints
{
    public class UserEndPoints : IEndPoint
    {
        public void MapEndpoint(IEndpointRouteBuilder app)
        {
            var group = app.MapGroup("user").WithTags("使用者管理 (User)")
                .RequireAuthorization()
                .AddEndpointFilter<CurrentUserEndpointFilter>();

            group.MapPost("/GetUserList", async (IHsnHttpServices svc) =>
                Results.Ok(await svc.GetUserListAsync())).RequireAuthorization("AdminOnly");

            group.MapPost("/GetUserById", async (IHsnHttpServices svc, UserIdDto dto) =>
                Results.Ok(await svc.GetUserByIdAsync(dto.UserId.ToString())));

            group.MapPost("/CreateUser", async (IHsnHttpServices svc, UserCreateDto dto) =>
                Results.Ok(await svc.CreateUserAsync(dto))).RequireAuthorization("AdminOnly");

            group.MapPost("/UpdateUser", async (IHsnHttpServices svc, UserUpdateDto dto) =>
                Results.Ok(await svc.UpdateUserAsync(dto))).RequireAuthorization("AdminOnly");
        }
    }
}
