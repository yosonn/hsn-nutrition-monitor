namespace API_HSN.Configs;

public static class DbConfig
{
    public static string DbConnectString { get; set; } =
        Environment.GetEnvironmentVariable("DB_CONNECT_STRING") ?? string.Empty;
}
