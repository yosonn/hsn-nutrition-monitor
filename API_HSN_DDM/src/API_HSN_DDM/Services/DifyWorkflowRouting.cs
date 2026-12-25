namespace API_HSN_DDM.Services;

public static class DifyWorkflowRouting
{
    private static readonly IReadOnlyDictionary<string, string> KeyNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["meal_v810"] = "DIFY_MEAL_V810_API_KEY",
            ["daily_v811"] = "DIFY_DAILY_V811_API_KEY",
            ["leftover_v2"] = "DIFY_LEFTOVER_V2_API_KEY",
            ["healthy_recipes"] = "DIFY_HEALTHY_RECIPES_API_KEY"
        };

    public static bool IsAllowed(string route) => KeyNames.ContainsKey(route);

    public static string KeyEnvironmentName(string route) =>
        KeyNames.TryGetValue(route, out var key) ? key : "";
}
