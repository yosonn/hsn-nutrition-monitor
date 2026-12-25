namespace API_HSN.Helpers
{
    public static class ApiResult
    {
        public static IResult Ok(object? data, string description = "Success") =>
            Results.Ok(Build(1, description, Listify(data), null));

        public static IResult Fail(string error, int statusCode = 400) =>
            Results.Json(Build(0, "Failed", null, error), statusCode: statusCode);

        public static object Build(int status, string description, object? results, string? error) =>
            new { status, description, results, error };

        private static object? Listify(object? data) =>
            data == null ? null :
            (data is System.Collections.IEnumerable && data is not string) ? data : new[] { data };
    }
}
