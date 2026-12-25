namespace API_HSN_DDM.Services;

public enum DifyWorkflowFailure
{
    Unavailable,
    Timeout,
    Authentication,
    InvalidRequest,
    RateLimited,
    UpstreamError,
    InvalidResponse
}

public sealed class DifyWorkflowException(DifyWorkflowFailure failure, string message, Exception? inner = null)
    : Exception(message, inner)
{
    public DifyWorkflowFailure Failure { get; } = failure;
}
