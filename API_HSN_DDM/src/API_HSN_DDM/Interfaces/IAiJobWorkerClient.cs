using API_HSN_DDM.Dtos.Hsn;

namespace API_HSN_DDM.Interfaces;

public sealed record LabelWorkImage(byte[] Bytes, string ContentType);

public interface IAiJobWorkerClient
{
    Task<AiJobDto?> ClaimAsync(
        string workerId,
        IReadOnlyList<string> supportedJobTypes,
        CancellationToken cancellationToken);
    Task<bool> CompleteAsync(Guid jobId, string workerId, int attempt, string resultJson, CancellationToken cancellationToken);
    Task<LabelWorkImage?> GetLabelImageAsync(Guid jobId, string workerId, int attempt, CancellationToken cancellationToken);
    Task<bool> SaveLabelDraftAsync(object draft, CancellationToken cancellationToken);
    Task<bool> RenewAsync(Guid jobId, string workerId, int attempt, CancellationToken cancellationToken);
    Task<bool> FailAsync(
        Guid jobId,
        string workerId,
        int attempt,
        bool retryable,
        string errorCode,
        string errorMessage,
        CancellationToken cancellationToken);
}
