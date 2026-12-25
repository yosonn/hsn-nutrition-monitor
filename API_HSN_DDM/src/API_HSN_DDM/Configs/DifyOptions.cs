namespace API_HSN_DDM.Configs;

public sealed class DifyOptions
{
    public string BaseUrl { get; set; } = "";
    public string WorkflowPath { get; set; } = "/v1/workflows/run";
    public string FileUploadPath { get; set; } = "/v1/files/upload";
    public int TimeoutSeconds { get; set; } = 300;
    public string User { get; set; } = "school-hsn";
}
