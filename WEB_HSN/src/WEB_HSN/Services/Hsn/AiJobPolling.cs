using WEB_HSN.Dtos.Hsn;
using WEB_HSN.Interfaces.Hsn;

namespace WEB_HSN.Services.Hsn;

public static class AiJobPolling
{
    public static async Task<AiJobDto?> WaitAsync(IHsnService service, Guid jobId, CancellationToken cancellation)
    {
        var deadline = DateTime.UtcNow.AddMinutes(2);
        var attempt = 0;
        try
        {
            while (DateTime.UtcNow < deadline)
            {
                // Most local and Dify snapshot jobs finish within the first second.
                // Back off quickly for model work so a long job has at most two extra polls.
                var delayMs = attempt++ switch { 0 => 350, 1 => 550, 2 => 1100, _ => 2000 };
                await Task.Delay(delayMs, cancellation);
                var job = await service.GetAiJobAsync(jobId);
                if (cancellation.IsCancellationRequested) return null;
                if (job is not null && AiJobPresentationPolicy.IsTerminal(job.Status)) return job;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        return null;
    }
}
