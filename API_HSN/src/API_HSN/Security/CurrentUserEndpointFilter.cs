using API_HSN.Helpers;

namespace API_HSN.Security;

/// <summary>
/// HSN 群組的最後一道 body/query identity guard；admin 可跨使用者操作，
/// 一般使用者只能使用自己的 UserId/EmployeeId。
/// </summary>
public sealed class CurrentUserEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var current = context.HttpContext.RequestServices.GetRequiredService<CurrentUserAccessor>();
        if (!current.IsAuthenticated)
            return ApiResult.Fail("未提供 Token 或 Token 無效", StatusCodes.Status401Unauthorized);

        var requestedEmployeeId = context.HttpContext.Request.Query["employeeId"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(requestedEmployeeId)
            && !current.CanAccessUsername(requestedEmployeeId))
            return ApiResult.Fail("禁止存取其他使用者資料", StatusCodes.Status403Forbidden);

        foreach (var argument in context.Arguments)
        {
            if (argument is null) continue;
            var type = argument.GetType();
            var employeeProperty = type.GetProperty("EmployeeId");
            if (employeeProperty?.GetValue(argument) is string employeeId
                && !string.IsNullOrWhiteSpace(employeeId)
                && !current.CanAccessUsername(employeeId))
                return ApiResult.Fail("禁止存取其他使用者資料", StatusCodes.Status403Forbidden);

            var userProperty = type.GetProperty("UserId");
            var userValue = userProperty?.GetValue(argument);
            if (userValue is int intUserId && intUserId > 0 && !current.CanAccessUser(intUserId))
                return ApiResult.Fail("禁止存取其他使用者資料", StatusCodes.Status403Forbidden);
            if (userValue is string stringUserId && int.TryParse(stringUserId, out var parsedUserId)
                && parsedUserId > 0 && !current.CanAccessUser(parsedUserId))
                return ApiResult.Fail("禁止存取其他使用者資料", StatusCodes.Status403Forbidden);
        }

        return await next(context);
    }
}
