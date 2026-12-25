using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

namespace API_HSN.Services;

public sealed class AiJobService(
    IConfiguration configuration,
    CurrentUserAccessor current,
    IHostEnvironment environment) : IAiJobService
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
    private readonly CurrentUserAccessor _current = current;
    private readonly IHostEnvironment _environment = environment;

    public async Task<long?> GetContextVersionAsync()
    {
        if (!_current.UserId.HasValue) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT AI_CONTEXT_VERSION FROM dbo.USERS WHERE USER_ID=@owner";
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        return await command.ExecuteScalarAsync() as long?;
    }

    public async Task<AiJobDto?> EnqueueAsync(AiJobEnqueueRequestDto request)
    {
        if (!_current.UserId.HasValue || AiJobValidation.Enqueue(request) is not null) return null;
        var maxAttempts = Math.Clamp(request.MaxAttempts, 1, 10);
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var transaction = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await OwnsEntityAsync(conn, transaction, request)) return null;
        var contextVersion = await ReadContextVersionAsync(conn, transaction, _current.UserId.Value);
        if (!contextVersion.HasValue
            || (request.ExpectedContextVersion.HasValue && request.ExpectedContextVersion != contextVersion))
        {
            await transaction.RollbackAsync();
            return null;
        }
        await using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        var jobType = request.JobType.Trim();
        var inputVersion = request.InputVersion ?? "1.0";
        var inputJson = request.InputJson ?? "{}";
        cmd.Parameters.AddWithValue("@owner", _current.UserId.Value);
        cmd.Parameters.Add("@jobType", SqlDbType.NVarChar, 80).Value = jobType;
        cmd.Parameters.Add("@entityId", SqlDbType.NVarChar, 100).Value = (object?)request.EntityId ?? DBNull.Value;
        cmd.Parameters.Add("@inputJson", SqlDbType.NVarChar, -1).Value = inputJson;
        cmd.Parameters.AddWithValue("@inputVersion", inputVersion);
        cmd.Parameters.AddWithValue("@fingerprint", AiContextVersionPolicy.Fingerprint(contextVersion.Value));
        cmd.Parameters.AddWithValue("@maxAttempts", maxAttempts);

        if (jobType is "meal_analysis" or "daily_analysis")
        {
            cmd.Parameters.AddWithValue("@reuseCurrent", request.ReuseCurrentAnalysis && jobType == "meal_analysis");
            cmd.CommandText = @"
SELECT TOP (1) * FROM dbo.AI_JOBS WITH (UPDLOCK, HOLDLOCK)
WHERE OWNER_USER_ID=@owner AND JOB_TYPE=@jobType AND ENTITY_ID=@entityId
  AND ((@reuseCurrent=1 AND STATUS IN (N'queued',N'running',N'succeeded') AND INPUT_VERSION=@inputVersion)
    OR (PERSONALIZATION_FINGERPRINT=@fingerprint AND STATUS IN (N'queued',N'running') AND INPUT_VERSION=@inputVersion
        AND INPUT_JSON COLLATE Latin1_General_100_BIN2 = @inputJson))
ORDER BY CREATED_AT DESC, JOB_ID DESC";
            AiJobDto? active;
            await using (var activeReader = await cmd.ExecuteReaderAsync())
                active = await activeReader.ReadAsync() ? ReadJob(activeReader) : null;
            if (active is not null)
            {
                await transaction.CommitAsync();
                return active;
            }
        }

        cmd.CommandText = @"
INSERT INTO dbo.AI_JOBS
    (OWNER_USER_ID, JOB_TYPE, ENTITY_ID, INPUT_JSON, INPUT_VERSION,
     PERSONALIZATION_FINGERPRINT, MAX_ATTEMPTS)
OUTPUT INSERTED.JOB_ID, INSERTED.OWNER_USER_ID, INSERTED.JOB_TYPE,
       INSERTED.ENTITY_ID, INSERTED.INPUT_JSON, INSERTED.INPUT_VERSION,
       INSERTED.PERSONALIZATION_FINGERPRINT, INSERTED.STATUS, INSERTED.ATTEMPT_COUNT,
       INSERTED.MAX_ATTEMPTS, INSERTED.AVAILABLE_AT, INSERTED.LEASED_BY,
       INSERTED.LEASE_EXPIRES_AT, INSERTED.RESULT_JSON, INSERTED.ERROR_CODE,
       INSERTED.ERROR_MESSAGE, INSERTED.CREATED_AT, INSERTED.UPDATED_AT,
       INSERTED.STARTED_AT, INSERTED.COMPLETED_AT
VALUES (@owner, @jobType, @entityId, @inputJson, @inputVersion, @fingerprint, @maxAttempts)";
        await using var reader = await cmd.ExecuteReaderAsync();
        var job = await reader.ReadAsync() ? ReadJob(reader) : null;
        await reader.DisposeAsync();
        if (job is null) await transaction.RollbackAsync(); else await transaction.CommitAsync();
        return job;
    }

    public async Task<AiJobDto?> EnqueueHealthyRecipeAsync(HealthyRecipeQueueRequestDto request)
    {
        if (!_current.UserId.HasValue || !HealthyRecipeQueuePolicy.ValidRoute(request.MealType, request.SourcePreference)) return null;
        if (request.Age is < 0 or > 130 || request.Height is <= 0 || request.Weight is <= 0) return null;
        if (!ValidNutrition(request.Targets, targets: true) || !ValidNutrition(request.Actuals, targets: false)) return null;

        var safeRequest = new HealthyRecipeQueueRequestDto
        {
            MealType = request.MealType,
            SourcePreference = request.SourcePreference,
            CarePlanFoods = HealthyRecipeQueuePolicy.SanitizeLabels(request.CarePlanFoods)
                .Where(value => value.Length <= 24 && value.All(c => char.IsLetterOrDigit(c) || c is ' ' or '（' or '）' or '(' or ')'))
                .Take(8).ToArray(),
            Gender = request.Gender,
            Age = request.Age,
            Height = request.Height,
            Weight = request.Weight,
            Diseases = HealthyRecipeQueuePolicy.SanitizeLabels(request.Diseases),
            Allergens = HealthyRecipeQueuePolicy.SanitizeLabels(request.Allergens),
            Medications = HealthyRecipeQueuePolicy.SanitizeLabels(request.Medications),
            Restrictions = HealthyRecipeQueuePolicy.SanitizeLabels(request.Restrictions),
            Targets = request.Targets,
            Actuals = request.Actuals
        };
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        var contextVersion = await ReadContextVersionAsync(connection, transaction, _current.UserId.Value);
        if (!contextVersion.HasValue || (request.ExpectedContextVersion.HasValue && request.ExpectedContextVersion != contextVersion))
        {
            await transaction.RollbackAsync();
            return null;
        }
        var rules = await FoodSafetyService.ReadRulesAsync(connection, _current.UserId.Value, CancellationToken.None, transaction);
        safeRequest.ExcludedFoodTerms = rules
            .Where(rule => rule.Action is "avoid" or "limit" or "substitute" or "timing")
            .Select(rule => rule.Terms)
            .DistinctBy(terms => string.Join('|', terms)).ToArray();
        safeRequest.RecipeNoticeRules = rules.Where(rule => rule.Action is "timing" or "maintain").ToArray();
        var inputJson = JsonSerializer.Serialize(safeRequest);
        await using var active = connection.CreateCommand();
        active.Transaction = transaction;
        active.CommandText = @"
SELECT COUNT(1) FROM dbo.AI_JOBS WITH (UPDLOCK, HOLDLOCK)
WHERE OWNER_USER_ID=@owner AND JOB_TYPE=N'healthy_recipe_recommendation'
 AND STATUS IN (N'queued',N'running')";
        active.Parameters.AddWithValue("@owner", _current.UserId.Value);
        if (Convert.ToInt32(await active.ExecuteScalarAsync()) > 0) { await transaction.RollbackAsync(); return null; }

        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = @"
INSERT dbo.AI_JOBS (OWNER_USER_ID,JOB_TYPE,ENTITY_ID,INPUT_JSON,INPUT_VERSION,PERSONALIZATION_FINGERPRINT,MAX_ATTEMPTS)
OUTPUT INSERTED.JOB_ID, INSERTED.OWNER_USER_ID, INSERTED.JOB_TYPE,
 INSERTED.ENTITY_ID, INSERTED.INPUT_JSON, INSERTED.INPUT_VERSION,
 INSERTED.PERSONALIZATION_FINGERPRINT, INSERTED.STATUS, INSERTED.ATTEMPT_COUNT,
 INSERTED.MAX_ATTEMPTS, INSERTED.AVAILABLE_AT, INSERTED.LEASED_BY,
 INSERTED.LEASE_EXPIRES_AT, INSERTED.RESULT_JSON, INSERTED.ERROR_CODE,
 INSERTED.ERROR_MESSAGE, INSERTED.CREATED_AT, INSERTED.UPDATED_AT,
 INSERTED.STARTED_AT, INSERTED.COMPLETED_AT
VALUES (@owner,N'healthy_recipe_recommendation',N'healthy_recipe',@input,N'1.0',@fingerprint,3)";
        insert.Parameters.AddWithValue("@owner", _current.UserId.Value);
        insert.Parameters.AddWithValue("@input", inputJson);
        insert.Parameters.AddWithValue("@fingerprint", AiContextVersionPolicy.Fingerprint(contextVersion.Value));
        await using var reader = await insert.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) { await transaction.RollbackAsync(); return null; }
        var job = ReadJob(reader);
        await reader.DisposeAsync();
        await transaction.CommitAsync();
        return job;
    }

    public async Task<IReadOnlyList<AiJobDto>> ListAsync(AiJobListRequestDto request)
    {
        var result = new List<AiJobDto>();
        if (!_current.UserId.HasValue && !_current.IsAdmin) return result;
        var jobType = request.JobType?.Trim();
        var entityId = request.EntityId?.Trim();
        if (jobType is { Length: > 80 } || entityId is { Length: > 100 }) return result;
        var limit = Math.Clamp(request.Limit, 1, 100);
        var allOwners = _current.IsAdmin && !request.MineOnly;
        var where = allOwners ? "1=1" : "OWNER_USER_ID = @owner";
        if (!string.IsNullOrWhiteSpace(request.Status)) where += " AND STATUS = @status";
        if (!string.IsNullOrEmpty(jobType)) where += " AND JOB_TYPE = @type";
        if (!string.IsNullOrEmpty(entityId)) where += " AND ENTITY_ID = @entity";
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT TOP (@limit) * FROM dbo.AI_JOBS WHERE {where} ORDER BY CREATED_AT DESC, JOB_ID DESC";
        cmd.Parameters.AddWithValue("@limit", limit);
        if (!allOwners) cmd.Parameters.AddWithValue("@owner", _current.UserId!.Value);
        if (!string.IsNullOrWhiteSpace(request.Status)) cmd.Parameters.AddWithValue("@status", request.Status.Trim());
        if (!string.IsNullOrEmpty(jobType)) cmd.Parameters.Add("@type", SqlDbType.NVarChar, 80).Value = jobType;
        if (!string.IsNullOrEmpty(entityId)) cmd.Parameters.Add("@entity", SqlDbType.NVarChar, 100).Value = entityId;
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync()) result.Add(ReadJob(reader));
        return result;
    }

    private async Task<bool> OwnsEntityAsync(
        SqlConnection connection, SqlTransaction transaction, AiJobEnqueueRequestDto request)
    {
        if (!_current.UserId.HasValue) return false;
        if (request.JobType.Equals("daily_analysis", StringComparison.OrdinalIgnoreCase))
            return DateOnly.TryParseExact(
                request.EntityId,
                "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out _);
        if (request.JobType.Equals("contract_fake", StringComparison.OrdinalIgnoreCase))
            return _environment.IsDevelopment() && _current.IsAdmin;
        if (!request.JobType.Equals("meal_analysis", StringComparison.OrdinalIgnoreCase)) return false;
        if (!int.TryParse(request.EntityId, out var logId)) return false;

        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(1) FROM dbo.DIET_LOGS WHERE LOG_ID = @logId AND USER_ID = @owner";
        command.Parameters.AddWithValue("@logId", logId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) == 1;
    }

    public async Task<AiJobDto?> GetAsync(Guid jobId)
    {
        if (!_current.UserId.HasValue && !_current.IsAdmin) return null;
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = _current.IsAdmin
            ? "SELECT * FROM dbo.AI_JOBS WHERE JOB_ID = @jobId"
            : "SELECT * FROM dbo.AI_JOBS WHERE JOB_ID = @jobId AND OWNER_USER_ID = @owner";
        cmd.Parameters.AddWithValue("@jobId", jobId);
        if (!_current.IsAdmin) cmd.Parameters.AddWithValue("@owner", _current.UserId!.Value);
        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadJob(reader) : null;
    }

    public Task<bool> CancelAsync(Guid jobId) => UpdateOwnedAsync(
        "UPDATE dbo.AI_JOBS SET STATUS = N'cancelled', COMPLETED_AT = SYSUTCDATETIME(), UPDATED_AT = SYSUTCDATETIME(), LEASED_BY = NULL, LEASE_EXPIRES_AT = NULL WHERE JOB_ID = @jobId AND STATUS IN (N'queued', N'running')",
        jobId);

    public async Task<AiJobDto?> ManualRetryAsync(Guid jobId)
    {
        if (!await UpdateOwnedAsync(@"
UPDATE j SET STATUS = N'queued', AVAILABLE_AT = SYSUTCDATETIME(),
    UPDATED_AT = SYSUTCDATETIME(), ERROR_CODE = NULL, ERROR_MESSAGE = NULL,
    LEASED_BY = NULL, LEASE_EXPIRES_AT = NULL, COMPLETED_AT = NULL
FROM dbo.AI_JOBS j JOIN dbo.USERS u ON u.USER_ID=j.OWNER_USER_ID
WHERE JOB_ID = @jobId AND STATUS IN (N'failed', N'cancelled') AND ATTEMPT_COUNT < MAX_ATTEMPTS
  AND (j.JOB_TYPE=N'nutrition_label_recognition' OR
       PERSONALIZATION_FINGERPRINT = CONCAT(N'ctx-v1:',CONVERT(nvarchar(20),u.AI_CONTEXT_VERSION)))", jobId)) return null;
        return await GetAsync(jobId);
    }

    public async Task<AiJobDto?> ClaimAsync(AiJobWorkerClaimRequestDto request)
    {
        if (AiJobValidation.WorkerClaim(request) is not null) return null;
        var leaseSeconds = Math.Clamp(request.LeaseSeconds, 30, 600);
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await using (var exhausted = new SqlCommand(@"
UPDATE dbo.AI_JOBS
SET STATUS = N'failed', ERROR_CODE = N'lease_exhausted', ERROR_MESSAGE = N'attempt limit reached',
    COMPLETED_AT = SYSUTCDATETIME(), UPDATED_AT = SYSUTCDATETIME(),
    LEASED_BY = NULL, LEASE_EXPIRES_AT = NULL
WHERE STATUS = N'running' AND LEASE_EXPIRES_AT <= SYSUTCDATETIME()
  AND ATTEMPT_COUNT >= MAX_ATTEMPTS", conn, tx))
        {
            await exhausted.ExecuteNonQueryAsync();
        }
        var supportedTypes = request.SupportedJobTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(20)
            .ToArray();
        var typeClause = supportedTypes.Length == 0 ? "" :
            " AND JOB_TYPE IN (" + string.Join(",", supportedTypes.Select((_, index) => "@jobType" + index)) + ")";
        await using var cmd = new SqlCommand($@"
DECLARE @readyAt datetime2(3) = SYSUTCDATETIME();
;WITH next_job AS
(
    SELECT TOP (1) * FROM dbo.AI_JOBS WITH (UPDLOCK, READPAST, ROWLOCK)
    WHERE ((STATUS = N'queued' AND AVAILABLE_AT <= @readyAt)
       OR (STATUS = N'running' AND LEASE_EXPIRES_AT <= SYSUTCDATETIME() AND ATTEMPT_COUNT < MAX_ATTEMPTS))
      {typeClause}
    ORDER BY AVAILABLE_AT, CREATED_AT
)
UPDATE next_job
SET STATUS = N'running', ATTEMPT_COUNT = ATTEMPT_COUNT + 1,
    LEASED_BY = @workerId, LEASE_EXPIRES_AT = DATEADD(SECOND, @leaseSeconds, SYSUTCDATETIME()),
    STARTED_AT = COALESCE(STARTED_AT, SYSUTCDATETIME()), UPDATED_AT = SYSUTCDATETIME()
OUTPUT INSERTED.JOB_ID, INSERTED.OWNER_USER_ID, INSERTED.JOB_TYPE,
       INSERTED.ENTITY_ID, INSERTED.INPUT_JSON, INSERTED.INPUT_VERSION,
       INSERTED.PERSONALIZATION_FINGERPRINT, INSERTED.STATUS, INSERTED.ATTEMPT_COUNT,
       INSERTED.MAX_ATTEMPTS, INSERTED.AVAILABLE_AT, INSERTED.LEASED_BY,
       INSERTED.LEASE_EXPIRES_AT, INSERTED.RESULT_JSON, INSERTED.ERROR_CODE,
       INSERTED.ERROR_MESSAGE, INSERTED.CREATED_AT, INSERTED.UPDATED_AT,
       INSERTED.STARTED_AT, INSERTED.COMPLETED_AT;", conn, tx);
        cmd.Parameters.AddWithValue("@workerId", request.WorkerId.Trim());
        cmd.Parameters.AddWithValue("@leaseSeconds", leaseSeconds);
        for (var index = 0; index < supportedTypes.Length; index++)
            cmd.Parameters.AddWithValue("@jobType" + index, supportedTypes[index]);
        await using var reader = await cmd.ExecuteReaderAsync();
        var result = await reader.ReadAsync() ? ReadJob(reader) : null;
        await reader.DisposeAsync();
        await tx.CommitAsync();
        return result;
    }

    public Task<bool> RenewAsync(AiJobLeaseRequestDto request) =>
        AiJobValidation.Lease(request) is not null ? Task.FromResult(false) : UpdateWorkerAsync(@"
UPDATE dbo.AI_JOBS SET LEASE_EXPIRES_AT = DATEADD(SECOND, @leaseSeconds, SYSUTCDATETIME()), UPDATED_AT = SYSUTCDATETIME()
WHERE JOB_ID = @jobId AND STATUS = N'running' AND LEASED_BY = @workerId
  AND ATTEMPT_COUNT = @attempt AND LEASE_EXPIRES_AT > SYSUTCDATETIME()", request);

    public async Task<bool> CompleteAsync(AiJobCompleteRequestDto request)
    {
        if (AiJobValidation.Complete(request) is not null) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await using var complete = new SqlCommand(@"
UPDATE j SET STATUS=N'succeeded',RESULT_JSON=@resultJson,ERROR_CODE=NULL,ERROR_MESSAGE=NULL,
 LEASED_BY=NULL,LEASE_EXPIRES_AT=NULL,COMPLETED_AT=SYSUTCDATETIME(),UPDATED_AT=SYSUTCDATETIME()
FROM dbo.AI_JOBS j JOIN dbo.USERS u ON u.USER_ID=j.OWNER_USER_ID
WHERE j.JOB_ID=@jobId AND j.STATUS=N'running' AND j.LEASED_BY=@workerId
 AND j.ATTEMPT_COUNT=@attempt AND j.LEASE_EXPIRES_AT>SYSUTCDATETIME()
 AND (j.JOB_TYPE IN (N'meal_analysis',N'daily_analysis')
      OR j.PERSONALIZATION_FINGERPRINT=CONCAT(N'ctx-v1:',CONVERT(nvarchar(20),u.AI_CONTEXT_VERSION)))", connection, transaction);
        AddWorkerParameters(complete, request.JobId, request.WorkerId, request.Attempt, 0, 0);
        complete.Parameters.AddWithValue("@resultJson", request.ResultJson ?? "{}");
        if (await complete.ExecuteNonQueryAsync() == 1)
        {
            await transaction.CommitAsync();
            return true;
        }

        await using var stale = new SqlCommand(@"
UPDATE j SET STATUS=N'failed',ERROR_CODE=N'stale_context',ERROR_MESSAGE=N'AI context changed',RESULT_JSON=NULL,
 LEASED_BY=NULL,LEASE_EXPIRES_AT=NULL,COMPLETED_AT=COALESCE(COMPLETED_AT,SYSUTCDATETIME()),UPDATED_AT=SYSUTCDATETIME()
FROM dbo.AI_JOBS j JOIN dbo.USERS u ON u.USER_ID=j.OWNER_USER_ID
WHERE j.JOB_ID=@jobId AND j.STATUS=N'running' AND j.LEASED_BY=@workerId
 AND j.ATTEMPT_COUNT=@attempt AND j.LEASE_EXPIRES_AT>SYSUTCDATETIME()
 AND (j.PERSONALIZATION_FINGERPRINT IS NULL
   OR j.PERSONALIZATION_FINGERPRINT<>CONCAT(N'ctx-v1:',CONVERT(nvarchar(20),u.AI_CONTEXT_VERSION)))", connection, transaction);
        AddWorkerParameters(stale, request.JobId, request.WorkerId, request.Attempt, 0, 0);
        if (await stale.ExecuteNonQueryAsync() == 1)
        {
            await transaction.CommitAsync();
            return true;
        }

        await using var alreadyStale = new SqlCommand(@"
SELECT COUNT(1) FROM dbo.AI_JOBS
WHERE JOB_ID=@jobId AND STATUS=N'failed' AND ERROR_CODE=N'stale_context' AND ATTEMPT_COUNT=@attempt", connection, transaction);
        alreadyStale.Parameters.AddWithValue("@jobId", request.JobId);
        alreadyStale.Parameters.AddWithValue("@attempt", request.Attempt);
        var handled = Convert.ToInt32(await alreadyStale.ExecuteScalarAsync()) == 1;
        await transaction.CommitAsync();
        return handled;
    }

    public Task<bool> FailAsync(AiJobFailRequestDto request)
    {
        if (AiJobValidation.Fail(request) is not null) return Task.FromResult(false);
        var retrySeconds = JobStatePolicy.BackoffSeconds(request.Attempt);
        var sql = request.Retryable
            ? @"UPDATE dbo.AI_JOBS SET STATUS = CASE WHEN ATTEMPT_COUNT < MAX_ATTEMPTS THEN N'queued' ELSE N'failed' END,
    AVAILABLE_AT = CASE WHEN ATTEMPT_COUNT < MAX_ATTEMPTS THEN DATEADD(SECOND, @retrySeconds, SYSUTCDATETIME()) ELSE AVAILABLE_AT END,
    ERROR_CODE = @errorCode, ERROR_MESSAGE = @errorMessage, LEASED_BY = NULL, LEASE_EXPIRES_AT = NULL,
    COMPLETED_AT = CASE WHEN ATTEMPT_COUNT < MAX_ATTEMPTS THEN NULL ELSE SYSUTCDATETIME() END, UPDATED_AT = SYSUTCDATETIME()
WHERE JOB_ID = @jobId AND STATUS = N'running' AND LEASED_BY = @workerId
  AND ATTEMPT_COUNT = @attempt AND LEASE_EXPIRES_AT > SYSUTCDATETIME()"
            : @"UPDATE dbo.AI_JOBS SET STATUS = N'failed', ERROR_CODE = @errorCode, ERROR_MESSAGE = @errorMessage,
    LEASED_BY = NULL, LEASE_EXPIRES_AT = NULL, COMPLETED_AT = SYSUTCDATETIME(), UPDATED_AT = SYSUTCDATETIME()
WHERE JOB_ID = @jobId AND STATUS = N'running' AND LEASED_BY = @workerId
  AND ATTEMPT_COUNT = @attempt AND LEASE_EXPIRES_AT > SYSUTCDATETIME()";
        return UpdateWorkerAsync(sql, request, retrySeconds);
    }

    private async Task<bool> UpdateOwnedAsync(string sql, Guid jobId)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        var ownerClause = _current.IsAdmin ? "" : " AND OWNER_USER_ID = @owner";
        cmd.CommandText = sql.Replace("WHERE JOB_ID = @jobId", "WHERE JOB_ID = @jobId" + ownerClause, StringComparison.Ordinal);
        cmd.Parameters.AddWithValue("@jobId", jobId);
        if (!_current.IsAdmin) cmd.Parameters.AddWithValue("@owner", _current.UserId ?? 0);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private async Task<bool> UpdateWorkerAsync(string sql, AiJobLeaseRequestDto request, int retrySeconds = 0)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        AddWorkerParameters(cmd, request.JobId, request.WorkerId, request.Attempt, request.LeaseSeconds, retrySeconds);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private async Task<bool> UpdateWorkerAsync(string sql, AiJobCompleteRequestDto request)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        AddWorkerParameters(cmd, request.JobId, request.WorkerId, request.Attempt, 0, 0);
        cmd.Parameters.AddWithValue("@resultJson", request.ResultJson ?? "{}");
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private async Task<bool> UpdateWorkerAsync(string sql, AiJobFailRequestDto request, int retrySeconds)
    {
        await using var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        AddWorkerParameters(cmd, request.JobId, request.WorkerId, request.Attempt, 0, retrySeconds);
        cmd.Parameters.AddWithValue("@errorCode", (request.ErrorCode ?? "worker_error")[..Math.Min(80, (request.ErrorCode ?? "worker_error").Length)]);
        cmd.Parameters.AddWithValue("@errorMessage", (request.ErrorMessage ?? "AI job failed")[..Math.Min(500, (request.ErrorMessage ?? "AI job failed").Length)]);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static bool ValidNutrition(HealthyRecipeNutritionDto value, bool targets)
    {
        var values = new[] { value.Calories, value.Protein, value.Carbs, value.Fat, value.Sodium, value.Fiber };
        return targets
            ? values.All(item => !item.HasValue || item.Value > 0)
            : values.All(item => !item.HasValue || item.Value >= 0);
    }

    private static async Task<long?> ReadContextVersionAsync(
        SqlConnection connection, SqlTransaction transaction, int ownerUserId)
    {
        await using var command = new SqlCommand(@"
SELECT AI_CONTEXT_VERSION FROM dbo.USERS WITH (UPDLOCK,HOLDLOCK) WHERE USER_ID=@owner", connection, transaction);
        command.Parameters.AddWithValue("@owner", ownerUserId);
        var value = await command.ExecuteScalarAsync();
        return value is null or DBNull ? null : Convert.ToInt64(value);
    }

    private static void AddWorkerParameters(SqlCommand cmd, Guid jobId, string workerId, int attempt, int leaseSeconds, int retrySeconds)
    {
        cmd.Parameters.AddWithValue("@jobId", jobId);
        cmd.Parameters.AddWithValue("@workerId", workerId.Trim());
        cmd.Parameters.AddWithValue("@attempt", attempt);
        cmd.Parameters.AddWithValue("@leaseSeconds", leaseSeconds);
        cmd.Parameters.AddWithValue("@retrySeconds", retrySeconds);
    }

    private static AiJobDto ReadJob(SqlDataReader reader) => new()
    {
        JobId = reader.GetGuid(0), OwnerUserId = reader.GetInt32(1), JobType = reader.GetString(2),
        EntityId = reader.IsDBNull(3) ? null : reader.GetString(3), InputJson = reader.GetString(4),
        InputVersion = reader.GetString(5), PersonalizationFingerprint = reader.IsDBNull(6) ? null : reader.GetString(6),
        Status = reader.GetString(7), AttemptCount = reader.GetInt32(8), MaxAttempts = reader.GetInt32(9),
        AvailableAt = reader.GetDateTime(10), LeasedBy = reader.IsDBNull(11) ? null : reader.GetString(11),
        LeaseExpiresAt = reader.IsDBNull(12) ? null : reader.GetDateTime(12), ResultJson = reader.IsDBNull(13) ? null : reader.GetString(13),
        ErrorCode = reader.IsDBNull(14) ? null : reader.GetString(14), ErrorMessage = reader.IsDBNull(15) ? null : reader.GetString(15),
        CreatedAt = reader.GetDateTime(16), UpdatedAt = reader.GetDateTime(17),
        StartedAt = reader.IsDBNull(18) ? null : reader.GetDateTime(18), CompletedAt = reader.IsDBNull(19) ? null : reader.GetDateTime(19)
    };
}
