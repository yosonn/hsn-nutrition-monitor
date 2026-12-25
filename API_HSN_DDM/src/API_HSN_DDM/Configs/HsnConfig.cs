namespace API_HSN_DDM.Configs
{
    public static class HsnConfig
    {
        public static string HsnServiceDomain { get; private set; } = string.Empty;

        public static void Initialize(IConfiguration configuration)
        {
            HsnServiceDomain = configuration["HSN_SERVICE_DOMAIN"]
                ?? configuration["HsnService:BaseUrl"]
                ?? Environment.GetEnvironmentVariable("HSN_SERVICE_DOMAIN")
                ?? string.Empty;
        }
    }
}
