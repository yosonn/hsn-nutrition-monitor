namespace API_HSN_DDM.Services;

// Wake only this DDM process. SQL is still the sole owner of claims, leases and
// deduplication. Multiple arrivals need only one pending signal: the worker
// already keeps claiming until no jobs are available.
public sealed class NutritionJobSignal : IDisposable
{
    private readonly SemaphoreSlim _pending = new(0, 1);
    private readonly object _gate = new();

    public void Notify()
    {
        lock (_gate)
        {
            if (_pending.CurrentCount == 0) _pending.Release();
        }
    }

    public Task<bool> WaitAsync(TimeSpan maxIdle, CancellationToken token) =>
        _pending.WaitAsync(maxIdle, token);

    public void Dispose() => _pending.Dispose();
}
