namespace API_HSN_DDM.Security;

public sealed class CurrentUserEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var current = context.HttpContext.RequestServices.GetRequiredService<CurrentUserAccessor>();
        if (!current.IsAuthenticated)
            return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "未提供 Token 或 Token 無效" }, statusCode: 401);

        var requestedEmployeeId = context.HttpContext.Request.Query["employeeId"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(requestedEmployeeId)
            && !current.CanAccessUsername(requestedEmployeeId))
            return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "禁止存取其他使用者資料" }, statusCode: 403);

        foreach (var argument in context.Arguments)
        {
            if (argument is null) continue;
            var type = argument.GetType();
            if (type.GetProperty("EmployeeId")?.GetValue(argument) is string employeeId
                && !string.IsNullOrWhiteSpace(employeeId)
                && !current.CanAccessUsername(employeeId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "禁止存取其他使用者資料" }, statusCode: 403);

            var userValue = type.GetProperty("UserId")?.GetValue(argument);
            if (userValue is int intUserId && intUserId > 0 && !current.CanAccessUser(intUserId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "禁止存取其他使用者資料" }, statusCode: 403);
            if (userValue is string stringUserId && int.TryParse(stringUserId, out var parsedUserId)
                && parsedUserId > 0 && !current.CanAccessUser(parsedUserId))
                return Results.Json(new { status = 0, description = "Failed", results = (object?)null, error = "禁止存取其他使用者資料" }, statusCode: 403);
        }

        return await next(context);
    }
}
