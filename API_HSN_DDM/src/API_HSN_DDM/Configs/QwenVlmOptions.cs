namespace API_HSN_DDM.Configs;

public sealed class QwenVlmOptions
{
    public string BaseUrl { get; set; } = "";
    public string Mode { get; set; } = "legacy_predict";
    public string Model { get; set; } = "";
    public string ApiKeyHeader { get; set; } = "Bearer";
    public int TimeoutSeconds { get; set; } = 300;
    public string PredictPath { get; set; } = "";
}
