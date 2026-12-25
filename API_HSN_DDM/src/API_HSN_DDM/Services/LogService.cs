using API_HSN_DDM.Models;

namespace API_HSN_DDM.Services
{
    public class LogService : ILogService
    {
        private readonly ILogger<LogService> _logger;

        public LogService(ILogger<LogService> logger)
        {
            _logger = logger;
        }

        public void Error(string message, object? data, OperateType operateType)
        {
            _logger.LogError("{OperateType} | {Message}", operateType, message);
        }

        public void Information(string v1, string v2, OperateType query)
        {
            _logger.LogInformation("{V1} | {V2} | {Query}", v1, v2, query);
        }
    }
}
