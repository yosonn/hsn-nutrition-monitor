using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using API_HSN.Services;

namespace API_HSN.EndPoints;

public sealed class AiJobEndPoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var user = app.MapGroup("jobs").RequireAuthorization();
        user.MapGet("/context-version", async (IAiJobService jobs) =>
        {
            var version = await jobs.GetContextVersionAsync();
            return version.HasValue ? Results.Ok(version.Value) : Results.NotFound();
        });
        user.MapPost("/enqueue", async (IAiJobService jobs, AiJobEnqueueRequestDto request) =>
        {
            var validation = AiJobValidation.Enqueue(request);
            if (validation is not null) return Results.BadRequest(new { message = validation });
            var job = await jobs.EnqueueAsync(request);
            return job is null ? Results.BadRequest(new { message = "無法建立 AI job" }) : Results.Ok(job);
        });
        user.MapPost("/list", async (IAiJobService jobs, AiJobListRequestDto request) =>
            Results.Ok(await jobs.ListAsync(request)));
        user.MapPost("/get", async (IAiJobService jobs, AiJobIdRequestDto request) =>
        {
            var job = await jobs.GetAsync(request.JobId);
            return job is null ? Results.NotFound() : Results.Ok(job);
        });
        user.MapPost("/cancel", async (IAiJobService jobs, AiJobIdRequestDto request) =>
            await MutationAsync(() => jobs.CancelAsync(request.JobId)));
        user.MapPost("/manual-retry", async (IAiJobService jobs, AiJobIdRequestDto request) =>
        {
            var job = await jobs.ManualRetryAsync(request.JobId);
            return job is null ? Results.Conflict(new { message = "此 job 無法重新排隊" }) : Results.Ok(job);
        });
        user.MapPost("/healthy-recipes/enqueue", async (
            IAiJobService jobs, HealthyRecipeQueueRequestDto request) =>
        {
            var job = await jobs.EnqueueHealthyRecipeAsync(request);
            return job is null ? Results.Conflict(new { message = "已有食譜工作排隊中，或輸入無效" }) : Results.Ok(job);
        });

        var worker = app.MapGroup("jobs/worker");
        worker.MapPost("/claim", async (HttpRequest request, WorkerKeyValidator key,
            IAiJobService jobs, AiJobWorkerClaimRequestDto body) =>
        {
            var auth = WorkerResult(key.Check(request));
            if (auth is not null) return auth;
            var validation = AiJobValidation.WorkerClaim(body);
            if (validation is not null) return Results.BadRequest(new { message = validation });
            var job = await jobs.ClaimAsync(body);
            return job is null ? Results.NoContent() : Results.Ok(job);
        });
        worker.MapPost("/renew", async (HttpRequest request, WorkerKeyValidator key,
            IAiJobService jobs, AiJobLeaseRequestDto body) =>
        {
            var auth = WorkerResult(key.Check(request));
            if (auth is not null) return auth;
            var validation = AiJobValidation.Lease(body);
            if (validation is not null) return Results.BadRequest(new { message = validation });
            return await MutationAsync(() => jobs.RenewAsync(body));
        });
        worker.MapPost("/complete", async (HttpRequest request, WorkerKeyValidator key,
            IAiJobService jobs, AiJobCompleteRequestDto body) =>
        {
            var auth = WorkerResult(key.Check(request));
            if (auth is not null) return auth;
            var validation = AiJobValidation.Complete(body);
            if (validation is not null) return Results.BadRequest(new { message = validation });
            return await MutationAsync(() => jobs.CompleteAsync(body));
        });
        worker.MapPost("/fail", async (HttpRequest request, WorkerKeyValidator key,
            IAiJobService jobs, AiJobFailRequestDto body) =>
        {
            var auth = WorkerResult(key.Check(request));
            if (auth is not null) return auth;
            var validation = AiJobValidation.Fail(body);
            if (validation is not null) return Results.BadRequest(new { message = validation });
            return await MutationAsync(() => jobs.FailAsync(body));
        });
    }

    private static async Task<IResult> MutationAsync(Func<Task<bool>> action)
    {
        var success = await action();
        return success
            ? Results.Ok(new { status = 1, description = "Success" })
            : Results.Conflict(new { status = 0, description = "Conflict", error = "job 狀態或 owner 不符" });
    }

    private static IResult? WorkerResult(WorkerKeyCheck result) => result switch
    {
        WorkerKeyCheck.NotConfigured => Results.Problem("worker 尚未設定", statusCode: 503),
        WorkerKeyCheck.Invalid => Results.Json(new { status = 0, description = "Failed", error = "worker 驗證失敗" }, statusCode: 401),
        _ => null
    };
}
