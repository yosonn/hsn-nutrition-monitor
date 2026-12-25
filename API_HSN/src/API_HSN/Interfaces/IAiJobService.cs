using API_HSN.Dtos;

namespace API_HSN.Interfaces;

public interface IAiJobService
{
    Task<AiJobDto?> EnqueueAsync(AiJobEnqueueRequestDto request);
    Task<long?> GetContextVersionAsync();
    Task<IReadOnlyList<AiJobDto>> ListAsync(AiJobListRequestDto request);
    Task<AiJobDto?> GetAsync(Guid jobId);
    Task<bool> CancelAsync(Guid jobId);
    Task<AiJobDto?> ManualRetryAsync(Guid jobId);
    Task<AiJobDto?> ClaimAsync(AiJobWorkerClaimRequestDto request);
    Task<bool> RenewAsync(AiJobLeaseRequestDto request);
    Task<bool> CompleteAsync(AiJobCompleteRequestDto request);
    Task<bool> FailAsync(AiJobFailRequestDto request);
    Task<AiJobDto?> EnqueueHealthyRecipeAsync(HealthyRecipeQueueRequestDto request);
}
