using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json;

namespace API_HSN.Services;

public sealed class NutritionProductService(IConfiguration configuration, CurrentUserAccessor current)
    : INutritionProductService
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
    private readonly CurrentUserAccessor _current = current;

    public async Task<IReadOnlyList<NutritionProductDto>> ListAsync(NutritionProductListRequestDto request)
    {
        var items = new List<NutritionProductDto>();
        if (!_current.UserId.HasValue) return items;
        var allOwners = _current.IsAdmin && !request.MineOnly;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $@"
SELECT PRODUCT_ID, OWNER_USER_ID, NAME, BRAND, UNIT_MODE, BASE_QUANTITY,
       CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER,
       CASE WHEN IMAGE_DATA IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END HAS_IMAGE,
       NOTES, IS_ACTIVE, CREATED_AT, UPDATED_AT
FROM dbo.NUTRITION_PRODUCTS
WHERE {(allOwners ? "1=1" : "OWNER_USER_ID = @owner")}
  AND (@includeInactive = 1 OR IS_ACTIVE = 1)
ORDER BY NAME, CREATED_AT DESC";
        if (!allOwners) command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        command.Parameters.AddWithValue("@includeInactive", request.IncludeInactive);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) items.Add(ReadProduct(reader));
        return items;
    }

    public async Task<NutritionProductDto?> GetAsync(Guid productId)
    {
        if (!_current.UserId.HasValue) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT PRODUCT_ID, OWNER_USER_ID, NAME, BRAND, UNIT_MODE, BASE_QUANTITY,
       CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER,
       CASE WHEN IMAGE_DATA IS NULL THEN CAST(0 AS bit) ELSE CAST(1 AS bit) END HAS_IMAGE,
       NOTES, IS_ACTIVE, CREATED_AT, UPDATED_AT
FROM dbo.NUTRITION_PRODUCTS WHERE PRODUCT_ID = @productId";
        command.Parameters.AddWithValue("@productId", productId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        var product = ReadProduct(reader);
        return NutritionProductPolicy.CanRead(product.OwnerUserId, _current.UserId.Value, _current.IsAdmin) ? product : null;
    }

    public async Task<NutritionProductDto?> SaveAsync(NutritionProductSaveDto request)
    {
        if (!_current.UserId.HasValue || !Valid(request)) return null;
        var productId = request.ProductId ?? Guid.NewGuid();
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = request.ProductId.HasValue ? @"
UPDATE dbo.NUTRITION_PRODUCTS SET NAME=@name, BRAND=@brand, UNIT_MODE=@unit,
 BASE_QUANTITY=@base, CALORIES=@calories, PROTEIN=@protein, CARBS=@carbs,
 FAT=@fat, SODIUM=@sodium, FIBER=@fiber, NOTES=@notes, UPDATED_AT=SYSUTCDATETIME()
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner" : @"
INSERT dbo.NUTRITION_PRODUCTS
 (PRODUCT_ID, OWNER_USER_ID, NAME, BRAND, UNIT_MODE, BASE_QUANTITY,
  CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER, NOTES)
VALUES
 (@productId, @owner, @name, @brand, @unit, @base,
  @calories, @protein, @carbs, @fat, @sodium, @fiber, @notes)";
        AddProductParameters(command, productId, _current.UserId.Value, request);
        var affected = await command.ExecuteNonQueryAsync();
        if (affected != 1)
        {
            await transaction.RollbackAsync();
            return null;
        }
        await transaction.CommitAsync();
        return await GetAsync(productId);
    }

    public async Task<bool> DeactivateAsync(Guid productId)
    {
        if (!_current.UserId.HasValue) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
UPDATE dbo.NUTRITION_PRODUCTS SET IS_ACTIVE=0, UPDATED_AT=SYSUTCDATETIME()
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        command.Parameters.AddWithValue("@productId", productId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        return await command.ExecuteNonQueryAsync() == 1;
    }

    public async Task<NutritionProductImageDto?> GetImageAsync(Guid productId)
    {
        if (!_current.UserId.HasValue) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT OWNER_USER_ID, IMAGE_DATA, IMAGE_CONTENT_TYPE
FROM dbo.NUTRITION_PRODUCTS WHERE PRODUCT_ID=@productId";
        command.Parameters.AddWithValue("@productId", productId);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        var owner = reader.GetInt32(0);
        if (!NutritionProductPolicy.CanRead(owner, _current.UserId.Value, _current.IsAdmin) || reader.IsDBNull(1)) return null;
        return new NutritionProductImageDto { Bytes = (byte[])reader[1], ContentType = reader.GetString(2) };
    }

    public async Task<bool> SaveImageAsync(Guid productId, byte[] bytes, string contentType)
    {
        if (!_current.UserId.HasValue || bytes.Length == 0 || bytes.Length > NutritionProductPolicy.MaxImageBytes) return false;
        var detected = NutritionProductPolicy.DetectImageContentType(bytes);
        if (detected is null || !detected.Equals(contentType, StringComparison.OrdinalIgnoreCase)) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
UPDATE dbo.NUTRITION_PRODUCTS SET IMAGE_DATA=@image, IMAGE_CONTENT_TYPE=@contentType,
 UPDATED_AT=SYSUTCDATETIME() WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner";
        command.Parameters.Add("@image", SqlDbType.VarBinary, -1).Value = bytes;
        command.Parameters.AddWithValue("@contentType", detected);
        command.Parameters.AddWithValue("@productId", productId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        var success = await command.ExecuteNonQueryAsync() == 1;
        if (success) await transaction.CommitAsync(); else await transaction.RollbackAsync();
        return success;
    }

    public async Task<AiJobDto?> QueueLabelWithImageAsync(Guid productId, byte[] bytes, string contentType)
    {
        if (!_current.UserId.HasValue || bytes.Length == 0 || bytes.Length > NutritionProductPolicy.MaxImageBytes) return null;
        var detected = NutritionProductPolicy.DetectImageContentType(bytes);
        if (detected is null || !detected.Equals(contentType, StringComparison.OrdinalIgnoreCase)) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);

        await using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = @"
SELECT COUNT(1) FROM dbo.NUTRITION_PRODUCTS WITH (UPDLOCK, HOLDLOCK)
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        check.Parameters.AddWithValue("@productId", productId);
        check.Parameters.AddWithValue("@owner", _current.UserId.Value);
        if (Convert.ToInt32(await check.ExecuteScalarAsync()) != 1) { await transaction.RollbackAsync(); return null; }

        await using var active = connection.CreateCommand();
        active.Transaction = transaction;
        active.CommandText = @"
SELECT COUNT(1) FROM dbo.AI_JOBS WITH (UPDLOCK, HOLDLOCK)
WHERE OWNER_USER_ID=@owner AND JOB_TYPE=N'nutrition_label_recognition'
 AND ENTITY_ID=@entityId AND STATUS IN (N'queued', N'running')";
        active.Parameters.AddWithValue("@owner", _current.UserId.Value);
        active.Parameters.AddWithValue("@entityId", productId.ToString());
        if (Convert.ToInt32(await active.ExecuteScalarAsync()) > 0) { await transaction.RollbackAsync(); return null; }

        await using var image = connection.CreateCommand();
        image.Transaction = transaction;
        image.CommandText = @"
UPDATE dbo.NUTRITION_PRODUCTS SET IMAGE_DATA=@image, IMAGE_CONTENT_TYPE=@contentType,
 UPDATED_AT=SYSUTCDATETIME() WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        image.Parameters.Add("@image", SqlDbType.VarBinary, -1).Value = bytes;
        image.Parameters.AddWithValue("@contentType", detected);
        image.Parameters.AddWithValue("@productId", productId);
        image.Parameters.AddWithValue("@owner", _current.UserId.Value);
        if (await image.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return null; }

        await using var sourceVersionCommand = connection.CreateCommand();
        sourceVersionCommand.Transaction = transaction;
        sourceVersionCommand.CommandText = @"
SELECT ROW_VERSION FROM dbo.NUTRITION_PRODUCTS
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        sourceVersionCommand.Parameters.AddWithValue("@productId", productId);
        sourceVersionCommand.Parameters.AddWithValue("@owner", _current.UserId.Value);
        var sourceProductVersion = (byte[]?)await sourceVersionCommand.ExecuteScalarAsync();
        if (sourceProductVersion is null || sourceProductVersion.Length != 8)
        {
            await transaction.RollbackAsync();
            return null;
        }

        await using var supersede = connection.CreateCommand();
        supersede.Transaction = transaction;
        supersede.CommandText = @"
UPDATE dbo.NUTRITION_LABEL_DRAFTS SET STATUS=N'superseded'
WHERE OWNER_USER_ID=@owner AND PRODUCT_ID=@productId AND STATUS=N'pending'";
        supersede.Parameters.AddWithValue("@owner", _current.UserId.Value);
        supersede.Parameters.AddWithValue("@productId", productId);
        await supersede.ExecuteNonQueryAsync();

        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = @"
INSERT dbo.AI_JOBS (OWNER_USER_ID, JOB_TYPE, ENTITY_ID, INPUT_JSON, INPUT_VERSION, MAX_ATTEMPTS)
OUTPUT INSERTED.JOB_ID, INSERTED.OWNER_USER_ID, INSERTED.JOB_TYPE,
 INSERTED.ENTITY_ID, INSERTED.INPUT_JSON, INSERTED.INPUT_VERSION,
 INSERTED.PERSONALIZATION_FINGERPRINT, INSERTED.STATUS, INSERTED.ATTEMPT_COUNT,
 INSERTED.MAX_ATTEMPTS, INSERTED.AVAILABLE_AT, INSERTED.LEASED_BY,
 INSERTED.LEASE_EXPIRES_AT, INSERTED.RESULT_JSON, INSERTED.ERROR_CODE,
 INSERTED.ERROR_MESSAGE, INSERTED.CREATED_AT, INSERTED.UPDATED_AT,
 INSERTED.STARTED_AT, INSERTED.COMPLETED_AT
VALUES (@owner, N'nutrition_label_recognition', @entityId, @inputJson, N'1.0', 3)";
        insert.Parameters.AddWithValue("@owner", _current.UserId.Value);
        insert.Parameters.AddWithValue("@entityId", productId.ToString());
        insert.Parameters.AddWithValue("@inputJson", JsonSerializer.Serialize(new
        {
            product_id = productId.ToString("D"),
            source_product_row_version = Convert.ToBase64String(sourceProductVersion)
        }));
        await using var reader = await insert.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) { await transaction.RollbackAsync(); return null; }
        var job = ReadJob(reader);
        await reader.DisposeAsync();
        await transaction.CommitAsync();
        return job;
    }

    public async Task<NutritionProductUseResultDto?> RecordUseAsync(NutritionProductUseRequestDto request)
    {
        if (!_current.UserId.HasValue || request.Quantity <= 0 || !NutritionProductPolicy.IsUnit(request.UnitMode)) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        await using var productCommand = connection.CreateCommand();
        productCommand.Transaction = transaction;
        productCommand.CommandText = @"
SELECT NAME, UNIT_MODE, BASE_QUANTITY, CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER
FROM dbo.NUTRITION_PRODUCTS WITH (UPDLOCK, HOLDLOCK)
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        productCommand.Parameters.AddWithValue("@productId", request.ProductId);
        productCommand.Parameters.AddWithValue("@owner", _current.UserId.Value);
        await using var reader = await productCommand.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) { await transaction.RollbackAsync(); return null; }
        var name = reader.GetString(0);
        var unit = reader.GetString(1);
        var factor = NutritionProductPolicy.Factor(request.Quantity, reader.GetDecimal(2), unit, request.UnitMode);
        var nutrients = new decimal?[]
        {
            NullableDecimal(reader, 3), NullableDecimal(reader, 4), NullableDecimal(reader, 5),
            NullableDecimal(reader, 6), NullableDecimal(reader, 7), NullableDecimal(reader, 8)
        };
        await reader.DisposeAsync();
        var scaled = nutrients.Select(value => NutritionProductPolicy.Scale(value, factor)).ToArray();
        var usedAt = request.UsedAt ?? DateTime.UtcNow;

        await using var logCommand = connection.CreateCommand();
        logCommand.Transaction = transaction;
        logCommand.CommandText = @"
INSERT dbo.DIET_LOGS (MEAL_TYPE, RECORD_TIME, USER_ID, MEAL_NAME, PORTION, NOTES, FOOD_WEIGHT)
VALUES (@mealType, @usedAt, @owner, @name, @portion, @notes, @foodWeight);
SELECT CAST(SCOPE_IDENTITY() AS int)";
        logCommand.Parameters.AddWithValue("@mealType", Limit(request.MealType, 50) ?? "點心");
        logCommand.Parameters.AddWithValue("@usedAt", usedAt);
        logCommand.Parameters.AddWithValue("@owner", _current.UserId.Value);
        logCommand.Parameters.AddWithValue("@name", name);
        logCommand.Parameters.AddWithValue("@portion", $"{request.Quantity:0.##} {unit}");
        logCommand.Parameters.AddWithValue("@notes", Db(Limit(request.Notes, 500)));
        logCommand.Parameters.AddWithValue("@foodWeight", unit == "g" ? (object)request.Quantity : DBNull.Value);
        var logId = Convert.ToInt32(await logCommand.ExecuteScalarAsync());

        var useId = Guid.NewGuid();
        await using var useCommand = connection.CreateCommand();
        useCommand.Transaction = transaction;
        useCommand.CommandText = @"
INSERT dbo.NUTRITION_PRODUCT_USES
 (USE_ID, OWNER_USER_ID, PRODUCT_ID, LOG_ID, QUANTITY, UNIT_MODE,
  CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER, USED_AT)
VALUES
 (@useId, @owner, @productId, @logId, @quantity, @unit,
  @calories, @protein, @carbs, @fat, @sodium, @fiber, @usedAt)";
        useCommand.Parameters.AddWithValue("@useId", useId);
        useCommand.Parameters.AddWithValue("@owner", _current.UserId.Value);
        useCommand.Parameters.AddWithValue("@productId", request.ProductId);
        useCommand.Parameters.AddWithValue("@logId", logId);
        useCommand.Parameters.AddWithValue("@quantity", request.Quantity);
        useCommand.Parameters.AddWithValue("@unit", unit);
        AddNutrients(useCommand, scaled);
        useCommand.Parameters.AddWithValue("@usedAt", usedAt);
        if (await useCommand.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return null; }
        await transaction.CommitAsync();
        return new NutritionProductUseResultDto
        {
            LogId = logId, UseId = useId, Calories = scaled[0], Protein = scaled[1],
            Carbs = scaled[2], Fat = scaled[3], Sodium = scaled[4], Fiber = scaled[5]
        };
    }

    public async Task<NutritionProductImageDto?> GetLabelImageForWorkerAsync(AiJobLeaseRequestDto request)
    {
        if (request.JobId == Guid.Empty || request.Attempt <= 0 || request.WorkerId is not { Length: > 0 and <= 100 })
            return null;

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT p.IMAGE_DATA, p.IMAGE_CONTENT_TYPE, p.ROW_VERSION, j.INPUT_JSON
FROM dbo.AI_JOBS j
JOIN dbo.NUTRITION_PRODUCTS p
  ON p.PRODUCT_ID=TRY_CONVERT(uniqueidentifier,j.ENTITY_ID) AND p.OWNER_USER_ID=j.OWNER_USER_ID
WHERE j.JOB_ID=@jobId AND j.JOB_TYPE=N'nutrition_label_recognition' AND j.STATUS=N'running'
  AND j.LEASED_BY=@worker AND j.ATTEMPT_COUNT=@attempt AND j.LEASE_EXPIRES_AT>SYSUTCDATETIME()
  AND p.IS_ACTIVE=1 AND p.IMAGE_DATA IS NOT NULL";
        command.Parameters.AddWithValue("@jobId", request.JobId);
        command.Parameters.AddWithValue("@worker", request.WorkerId);
        command.Parameters.AddWithValue("@attempt", request.Attempt);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || ReadSourceProductVersion(reader.GetString(3)) is not { } sourceVersion
            || !sourceVersion.SequenceEqual(reader.GetFieldValue<byte[]>(2))) return null;
        return new NutritionProductImageDto
        {
            Bytes = reader.GetFieldValue<byte[]>(0),
            ContentType = reader.IsDBNull(1) ? "application/octet-stream" : reader.GetString(1)
        };
    }

    public async Task<bool> SaveLabelDraftFromJobAsync(NutritionLabelJobResultDto request)
    {
        if (!ValidLabelDraft(request)) return false;
        var warnings = request.Warnings.Select(value => value.Trim()).ToList();
        var expectedUnit = NutritionLabelDraftPolicy.ExpectedUnitMode(request.RawUnit);
        if (expectedUnit is null)
            AddWarning(warnings, "原始標示單位未能辨識，請人工確認 g/ml 單位。");
        else if (expectedUnit != request.UnitMode)
            AddWarning(warnings, "原始標示單位與正規化單位不同，請先修正單位再確認。");
        var missing = NutritionLabelDraftPolicy.AddMissingNutrients(
            request.MissingFields, request.Calories, request.Protein, request.Carbs,
            request.Fat, request.Sodium, request.Fiber);

        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);

        await using var job = connection.CreateCommand();
        job.Transaction = transaction;
        job.CommandText = @"
SELECT j.OWNER_USER_ID, j.ENTITY_ID, j.INPUT_JSON, j.STATUS, j.ATTEMPT_COUNT,
       j.LEASED_BY, p.ROW_VERSION, j.LEASE_EXPIRES_AT
FROM dbo.AI_JOBS j WITH (UPDLOCK, HOLDLOCK)
JOIN dbo.NUTRITION_PRODUCTS p WITH (UPDLOCK, HOLDLOCK)
  ON p.PRODUCT_ID=TRY_CONVERT(uniqueidentifier, j.ENTITY_ID)
 AND p.OWNER_USER_ID=j.OWNER_USER_ID
WHERE j.JOB_ID=@jobId AND j.JOB_TYPE=N'nutrition_label_recognition'
  AND j.ENTITY_ID=@entityId AND p.PRODUCT_ID=@productId";
        job.Parameters.AddWithValue("@jobId", request.JobId);
        job.Parameters.AddWithValue("@entityId", request.ProductId!.Value.ToString("D"));
        job.Parameters.AddWithValue("@productId", request.ProductId.Value);
        await using var jobReader = await job.ExecuteReaderAsync();
        if (!await jobReader.ReadAsync())
        {
            await jobReader.DisposeAsync();
            await transaction.RollbackAsync();
            return false;
        }
        var ownerId = jobReader.GetInt32(0);
        var entityId = jobReader.GetString(1);
        var inputJson = jobReader.GetString(2);
        var jobStatus = jobReader.GetString(3);
        var attemptCount = jobReader.GetInt32(4);
        var leasedBy = jobReader.IsDBNull(5) ? null : jobReader.GetString(5);
        var currentProductVersion = (byte[])jobReader[6];
        var leaseExpiresAt = jobReader.IsDBNull(7) ? (DateTime?)null : jobReader.GetDateTime(7);
        await jobReader.DisposeAsync();

        if (jobStatus == "succeeded" && attemptCount == request.Attempt)
        {
            await using var replay = connection.CreateCommand();
            replay.Transaction = transaction;
            replay.CommandText = @"SELECT COUNT(1) FROM dbo.NUTRITION_LABEL_DRAFTS
WHERE JOB_ID=@jobId AND OWNER_USER_ID=@owner AND PRODUCT_ID=@productId AND ATTEMPT_COUNT=@attempt";
            replay.Parameters.AddWithValue("@jobId", request.JobId);
            replay.Parameters.AddWithValue("@owner", ownerId);
            replay.Parameters.AddWithValue("@productId", request.ProductId.Value);
            replay.Parameters.AddWithValue("@attempt", request.Attempt);
            var alreadySaved = Convert.ToInt32(await replay.ExecuteScalarAsync()) == 1;
            if (alreadySaved) await transaction.CommitAsync(); else await transaction.RollbackAsync();
            return alreadySaved;
        }

        var sourceVersion = ReadSourceProductVersion(inputJson);
        if (jobStatus != "running" || !NutritionLabelDraftPolicy.IsCurrentAttempt(attemptCount, attemptCount, request.Attempt) ||
            !string.Equals(leasedBy, request.WorkerId.Trim(), StringComparison.Ordinal) ||
            !leaseExpiresAt.HasValue || leaseExpiresAt.Value <= DateTime.UtcNow ||
            sourceVersion is null || !sourceVersion.AsSpan().SequenceEqual(currentProductVersion))
        {
            await using var stale = connection.CreateCommand();
            stale.Transaction = transaction;
            stale.CommandText = @"
UPDATE dbo.AI_JOBS SET STATUS=N'failed', ERROR_CODE=N'stale_product',
 ERROR_MESSAGE=N'product changed while label recognition was running',
 LEASED_BY=NULL, LEASE_EXPIRES_AT=NULL, COMPLETED_AT=SYSUTCDATETIME(), UPDATED_AT=SYSUTCDATETIME()
WHERE JOB_ID=@jobId AND STATUS=N'running' AND ATTEMPT_COUNT=@attempt
 AND LEASED_BY=@workerId AND LEASE_EXPIRES_AT > SYSUTCDATETIME()";
            stale.Parameters.AddWithValue("@jobId", request.JobId);
            stale.Parameters.AddWithValue("@attempt", request.Attempt);
            stale.Parameters.AddWithValue("@workerId", request.WorkerId.Trim());
            await stale.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return false;
        }

        var missingJson = JsonSerializer.Serialize(missing);
        var warningsJson = JsonSerializer.Serialize(warnings);
        await using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = @"
INSERT dbo.NUTRITION_LABEL_DRAFTS
 (JOB_ID, OWNER_USER_ID, PRODUCT_ID, ATTEMPT_COUNT, SOURCE_PRODUCT_ROW_VERSION,
  RAW_FIELDS_JSON, RAW_UNIT, RAW_BASE_QUANTITY, NORMALIZED_NAME, NORMALIZED_BRAND,
  NORMALIZED_UNIT_MODE, NORMALIZED_BASE_QUANTITY, NORMALIZED_CALORIES, NORMALIZED_PROTEIN,
  NORMALIZED_CARBS, NORMALIZED_FAT, NORMALIZED_SODIUM, NORMALIZED_FIBER,
  WARNINGS_JSON, MISSING_FIELDS_JSON, EXPIRES_AT)
VALUES
 (@jobId, @owner, @productId, @attempt, @sourceVersion,
  @rawFields, @rawUnit, @rawBase, @name, @brand, @unit, @base, @calories,
  @protein, @carbs, @fat, @sodium, @fiber, @warnings, @missing,
  DATEADD(MINUTE, @expiryMinutes, SYSUTCDATETIME()))";
        insert.Parameters.AddWithValue("@jobId", request.JobId);
        insert.Parameters.AddWithValue("@owner", ownerId);
        insert.Parameters.AddWithValue("@attempt", request.Attempt);
        insert.Parameters.Add("@sourceVersion", SqlDbType.Binary, 8).Value = sourceVersion;
        insert.Parameters.AddWithValue("@rawFields", request.RawFields.GetRawText());
        insert.Parameters.AddWithValue("@rawUnit", Db(Limit(request.RawUnit, 40)));
        insert.Parameters.AddWithValue("@rawBase", Db(Limit(request.RawBaseQuantity, 60)));
        AddProductParameters(insert, request.ProductId.Value, ownerId, request, includeOwner: false);
        insert.Parameters.AddWithValue("@warnings", warningsJson);
        insert.Parameters.AddWithValue("@missing", missingJson);
        insert.Parameters.AddWithValue("@expiryMinutes", NutritionLabelDraftPolicy.ExpiryMinutes);
        if (await insert.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return false; }

        await using var complete = connection.CreateCommand();
        complete.Transaction = transaction;
        complete.CommandText = @"
UPDATE dbo.AI_JOBS SET STATUS=N'succeeded', RESULT_JSON=@result,
 ERROR_CODE=NULL, ERROR_MESSAGE=NULL, UPDATED_AT=SYSUTCDATETIME(),
 COMPLETED_AT=SYSUTCDATETIME(), LEASED_BY=NULL, LEASE_EXPIRES_AT=NULL
WHERE JOB_ID=@jobId AND JOB_TYPE=N'nutrition_label_recognition'
 AND ENTITY_ID=@entityId AND STATUS=N'running' AND LEASED_BY=@workerId
 AND ATTEMPT_COUNT=@attempt AND LEASE_EXPIRES_AT > SYSUTCDATETIME()";
        complete.Parameters.AddWithValue("@result", JsonSerializer.Serialize(new
        {
            product_id = request.ProductId.Value.ToString("D"),
            awaiting_user_review = true
        }));
        complete.Parameters.AddWithValue("@jobId", request.JobId);
        complete.Parameters.AddWithValue("@entityId", entityId);
        complete.Parameters.AddWithValue("@workerId", request.WorkerId.Trim());
        complete.Parameters.AddWithValue("@attempt", request.Attempt);
        if (await complete.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return false; }
        await transaction.CommitAsync();
        return true;
    }

    public async Task<NutritionLabelDraftDto?> GetLabelDraftAsync(Guid jobId)
    {
        if (!_current.UserId.HasValue) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
SELECT d.JOB_ID, d.PRODUCT_ID, d.ATTEMPT_COUNT, d.STATUS, d.RAW_UNIT, d.RAW_BASE_QUANTITY,
       d.RAW_FIELDS_JSON, d.NORMALIZED_NAME, d.NORMALIZED_BRAND, d.NORMALIZED_UNIT_MODE,
       d.NORMALIZED_BASE_QUANTITY, d.NORMALIZED_CALORIES, d.NORMALIZED_PROTEIN,
       d.NORMALIZED_CARBS, d.NORMALIZED_FAT, d.NORMALIZED_SODIUM, d.NORMALIZED_FIBER,
       d.WARNINGS_JSON, d.MISSING_FIELDS_JSON, d.CREATED_AT, d.EXPIRES_AT,
       d.SOURCE_PRODUCT_ROW_VERSION, p.ROW_VERSION, j.STATUS, j.ATTEMPT_COUNT
FROM dbo.NUTRITION_LABEL_DRAFTS d WITH (UPDLOCK, HOLDLOCK)
JOIN dbo.NUTRITION_PRODUCTS p WITH (UPDLOCK, HOLDLOCK)
  ON p.PRODUCT_ID=d.PRODUCT_ID AND p.OWNER_USER_ID=d.OWNER_USER_ID
JOIN dbo.AI_JOBS j ON j.JOB_ID=d.JOB_ID AND j.OWNER_USER_ID=d.OWNER_USER_ID
 AND j.JOB_TYPE=N'nutrition_label_recognition'
 AND TRY_CONVERT(uniqueidentifier, j.ENTITY_ID)=d.PRODUCT_ID
WHERE d.JOB_ID=@jobId AND d.OWNER_USER_ID=@owner AND p.OWNER_USER_ID=@owner";
        command.Parameters.AddWithValue("@jobId", jobId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            await reader.DisposeAsync();
            await transaction.RollbackAsync();
            return null;
        }
        var draft = ReadLabelDraft(reader);
        var sourceVersion = (byte[])reader[21];
        var currentProductVersion = (byte[])reader[22];
        var jobStatus = reader.GetString(23);
        var currentAttempt = reader.GetInt32(24);
        await reader.DisposeAsync();
        if (draft.Status == "pending" && NutritionLabelDraftPolicy.IsExpired(draft.ExpiresAt, DateTime.UtcNow))
            draft.Status = "expired";
        else if (draft.Status == "pending" &&
                 (!sourceVersion.AsSpan().SequenceEqual(currentProductVersion) || jobStatus != "succeeded" || currentAttempt != draft.Attempt))
            draft.Status = "superseded";
        if (draft.Status is "expired" or "superseded")
        {
            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = @"UPDATE dbo.NUTRITION_LABEL_DRAFTS SET STATUS=@status
WHERE JOB_ID=@jobId AND OWNER_USER_ID=@owner AND STATUS=N'pending'";
            update.Parameters.AddWithValue("@status", draft.Status);
            update.Parameters.AddWithValue("@jobId", jobId);
            update.Parameters.AddWithValue("@owner", _current.UserId.Value);
            await update.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        return draft;
    }

    public async Task<bool> ConfirmLabelDraftAsync(Guid jobId, NutritionLabelDraftConfirmRequestDto request)
    {
        if (!_current.UserId.HasValue || !Valid(request) || request.Attempt < 1) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
SELECT d.STATUS, d.ATTEMPT_COUNT, d.EXPIRES_AT, d.SOURCE_PRODUCT_ROW_VERSION,
       d.CONFIRMED_PRODUCT_ROW_VERSION, d.RAW_UNIT, j.STATUS, j.ATTEMPT_COUNT,
       p.PRODUCT_ID, p.ROW_VERSION, p.NAME, p.BRAND, p.UNIT_MODE, p.BASE_QUANTITY,
       p.CALORIES, p.PROTEIN, p.CARBS, p.FAT, p.SODIUM, p.FIBER, p.IS_ACTIVE
FROM dbo.NUTRITION_LABEL_DRAFTS d WITH (UPDLOCK, HOLDLOCK)
JOIN dbo.AI_JOBS j WITH (UPDLOCK, HOLDLOCK)
  ON j.JOB_ID=d.JOB_ID AND j.OWNER_USER_ID=d.OWNER_USER_ID
 AND j.JOB_TYPE=N'nutrition_label_recognition'
 AND TRY_CONVERT(uniqueidentifier, j.ENTITY_ID)=d.PRODUCT_ID
JOIN dbo.NUTRITION_PRODUCTS p WITH (UPDLOCK, HOLDLOCK)
  ON p.PRODUCT_ID=d.PRODUCT_ID AND p.OWNER_USER_ID=d.OWNER_USER_ID
WHERE d.JOB_ID=@jobId AND d.OWNER_USER_ID=@owner
  AND j.OWNER_USER_ID=@owner AND p.OWNER_USER_ID=@owner";
        command.Parameters.AddWithValue("@jobId", jobId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) { await reader.DisposeAsync(); await transaction.RollbackAsync(); return false; }
        var status = reader.GetString(0);
        var draftAttempt = reader.GetInt32(1);
        var expiresAt = reader.GetDateTime(2);
        var sourceVersion = (byte[])reader[3];
        var confirmedProductVersion = reader.IsDBNull(4) ? null : (byte[])reader[4];
        var rawUnit = reader.IsDBNull(5) ? null : reader.GetString(5);
        var jobStatus = reader.GetString(6);
        var jobAttempt = reader.GetInt32(7);
        var productId = reader.GetGuid(8);
        var productVersion = (byte[])reader[9];
        var productName = reader.GetString(10);
        var productBrand = reader.IsDBNull(11) ? null : reader.GetString(11);
        var productUnit = reader.GetString(12);
        var productBase = reader.GetDecimal(13);
        var productNutrients = new decimal?[]
        {
            NullableDecimal(reader, 14), NullableDecimal(reader, 15), NullableDecimal(reader, 16),
            NullableDecimal(reader, 17), NullableDecimal(reader, 18), NullableDecimal(reader, 19)
        };
        var productIsActive = reader.GetBoolean(20);
        await reader.DisposeAsync();

        if (status == "confirmed")
        {
            var sameConfirmedResult = NutritionLabelDraftPolicy.IsCurrentAttempt(jobAttempt, draftAttempt, request.Attempt) &&
                jobStatus == "succeeded" && productIsActive && confirmedProductVersion is not null &&
                confirmedProductVersion.AsSpan().SequenceEqual(productVersion) &&
                string.Equals(productName, request.Name.Trim(), StringComparison.Ordinal) &&
                string.Equals(productBrand, Limit(request.Brand, 100), StringComparison.Ordinal) &&
                productUnit == request.UnitMode && productBase == request.BaseQuantity &&
                productNutrients[0] == request.Calories && productNutrients[1] == request.Protein &&
                productNutrients[2] == request.Carbs && productNutrients[3] == request.Fat &&
                productNutrients[4] == request.Sodium && productNutrients[5] == request.Fiber;
            if (!sameConfirmedResult) { await transaction.RollbackAsync(); return false; }
            await transaction.CommitAsync();
            return true;
        }
        if (status != "pending") { await transaction.RollbackAsync(); return false; }
        if (NutritionLabelDraftPolicy.IsExpired(expiresAt, DateTime.UtcNow))
        {
            await using var expire = connection.CreateCommand();
            expire.Transaction = transaction;
            expire.CommandText = @"UPDATE dbo.NUTRITION_LABEL_DRAFTS SET STATUS=N'expired'
WHERE JOB_ID=@jobId AND OWNER_USER_ID=@owner AND STATUS=N'pending'";
            expire.Parameters.AddWithValue("@jobId", jobId);
            expire.Parameters.AddWithValue("@owner", _current.UserId.Value);
            await expire.ExecuteNonQueryAsync();
            await transaction.CommitAsync();
            return false;
        }
        if (!NutritionLabelDraftPolicy.IsCurrentAttempt(jobAttempt, draftAttempt, request.Attempt) || jobStatus != "succeeded" ||
            !sourceVersion.AsSpan().SequenceEqual(productVersion))
        {
            if (!sourceVersion.AsSpan().SequenceEqual(productVersion))
            {
                await using var supersede = connection.CreateCommand();
                supersede.Transaction = transaction;
                supersede.CommandText = @"UPDATE dbo.NUTRITION_LABEL_DRAFTS SET STATUS=N'superseded'
WHERE JOB_ID=@jobId AND OWNER_USER_ID=@owner AND STATUS=N'pending'";
                supersede.Parameters.AddWithValue("@jobId", jobId);
                supersede.Parameters.AddWithValue("@owner", _current.UserId.Value);
                await supersede.ExecuteNonQueryAsync();
            }
            await transaction.CommitAsync();
            return false;
        }
        if (!NutritionLabelDraftPolicy.CanConfirmUnit(rawUnit, request.UnitMode, request.ConfirmUnknownUnit))
        {
            await transaction.RollbackAsync();
            return false;
        }

        await using var updateProduct = connection.CreateCommand();
        updateProduct.Transaction = transaction;
        updateProduct.CommandText = @"
UPDATE dbo.NUTRITION_PRODUCTS SET NAME=@name, BRAND=@brand, UNIT_MODE=@unit,
 BASE_QUANTITY=@base, CALORIES=@calories, PROTEIN=@protein, CARBS=@carbs,
 FAT=@fat, SODIUM=@sodium, FIBER=@fiber, UPDATED_AT=SYSUTCDATETIME()
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1 AND ROW_VERSION=@sourceVersion";
        AddProductParameters(updateProduct, productId, _current.UserId.Value, request);
        updateProduct.Parameters.Add("@sourceVersion", SqlDbType.Binary, 8).Value = sourceVersion;
        if (await updateProduct.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return false; }

        await using var confirmedVersionCommand = connection.CreateCommand();
        confirmedVersionCommand.Transaction = transaction;
        confirmedVersionCommand.CommandText = @"SELECT ROW_VERSION FROM dbo.NUTRITION_PRODUCTS
WHERE PRODUCT_ID=@productId AND OWNER_USER_ID=@owner AND IS_ACTIVE=1";
        confirmedVersionCommand.Parameters.AddWithValue("@productId", productId);
        confirmedVersionCommand.Parameters.AddWithValue("@owner", _current.UserId.Value);
        var newProductVersion = (byte[]?)await confirmedVersionCommand.ExecuteScalarAsync();
        if (newProductVersion is null || newProductVersion.Length != 8)
        {
            await transaction.RollbackAsync();
            return false;
        }

        await using var confirm = connection.CreateCommand();
        confirm.Transaction = transaction;
        confirm.CommandText = @"
UPDATE dbo.NUTRITION_LABEL_DRAFTS SET STATUS=N'confirmed', CONFIRMED_AT=SYSUTCDATETIME(),
 CONFIRMED_PRODUCT_ROW_VERSION=@confirmedVersion
WHERE JOB_ID=@jobId AND OWNER_USER_ID=@owner AND STATUS=N'pending' AND ATTEMPT_COUNT=@attempt";
        confirm.Parameters.AddWithValue("@jobId", jobId);
        confirm.Parameters.AddWithValue("@owner", _current.UserId.Value);
        confirm.Parameters.AddWithValue("@attempt", request.Attempt);
        confirm.Parameters.Add("@confirmedVersion", SqlDbType.Binary, 8).Value = newProductVersion;
        if (await confirm.ExecuteNonQueryAsync() != 1) { await transaction.RollbackAsync(); return false; }
        await transaction.CommitAsync();
        return true;
    }

    private static bool Valid(NutritionProductValuesDto request) =>
        !string.IsNullOrWhiteSpace(request.Name) && request.Name.Trim().Length <= 200 &&
        NutritionProductPolicy.IsUnit(request.UnitMode) && NutritionProductPolicy.IsValidBase(request.BaseQuantity) &&
        NutritionProductPolicy.IsNonNegative(request.Calories) && NutritionProductPolicy.IsNonNegative(request.Protein) &&
        NutritionProductPolicy.IsNonNegative(request.Carbs) && NutritionProductPolicy.IsNonNegative(request.Fat) &&
        NutritionProductPolicy.IsNonNegative(request.Sodium) && NutritionProductPolicy.IsNonNegative(request.Fiber) &&
        (request.Brand is null || request.Brand.Length <= 100) &&
        (request.Notes is null || request.Notes.Length <= 500);

    private static bool ValidLabelDraft(NutritionLabelJobResultDto request) =>
        request.JobId != Guid.Empty && request.ProductId.HasValue &&
        !string.IsNullOrWhiteSpace(request.WorkerId) && request.WorkerId.Trim().Length <= 100 && request.Attempt > 0 &&
        NutritionLabelDraftPolicy.IsValidModelName(request.Name) &&
        NutritionProductPolicy.IsUnit(request.UnitMode) && NutritionProductPolicy.IsValidBase(request.BaseQuantity) &&
        NutritionProductPolicy.IsNonNegative(request.Calories) && NutritionProductPolicy.IsNonNegative(request.Protein) &&
        NutritionProductPolicy.IsNonNegative(request.Carbs) && NutritionProductPolicy.IsNonNegative(request.Fat) &&
        NutritionProductPolicy.IsNonNegative(request.Sodium) && NutritionProductPolicy.IsNonNegative(request.Fiber) &&
        (request.Brand is null || request.Brand.Length <= 100) && (request.Notes is null || request.Notes.Length <= 500) &&
        (request.RawUnit is null || request.RawUnit.Length <= 40) &&
        (request.RawBaseQuantity is null || request.RawBaseQuantity.Length <= 60) &&
        NutritionLabelDraftPolicy.IsRawFieldsObject(request.RawFields) &&
        NutritionLabelDraftPolicy.IsValidLabels(request.Warnings) &&
        NutritionLabelDraftPolicy.IsValidLabels(request.MissingFields);

    private static byte[]? ReadSourceProductVersion(string inputJson)
    {
        try
        {
            using var document = JsonDocument.Parse(inputJson);
            if (!document.RootElement.TryGetProperty("source_product_row_version", out var value) ||
                value.ValueKind != JsonValueKind.String || value.GetString() is not { } encoded)
                return null;
            var bytes = Convert.FromBase64String(encoded);
            return bytes.Length == 8 ? bytes : null;
        }
        catch (JsonException) { return null; }
        catch (FormatException) { return null; }
    }

    private static void AddWarning(List<string> warnings, string warning)
    {
        if (!warnings.Contains(warning, StringComparer.Ordinal)) warnings.Add(warning);
    }

    private static NutritionLabelDraftDto ReadLabelDraft(SqlDataReader reader)
    {
        static List<string> ReadLabels(string json)
        {
            try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
            catch (JsonException) { return []; }
        }

        return new NutritionLabelDraftDto
        {
            JobId = reader.GetGuid(0), ProductId = reader.GetGuid(1), Attempt = reader.GetInt32(2),
            Status = reader.GetString(3), RawUnit = reader.IsDBNull(4) ? null : reader.GetString(4),
            RawBaseQuantity = reader.IsDBNull(5) ? null : reader.GetString(5), RawFieldsJson = reader.GetString(6),
            Name = reader.GetString(7), Brand = reader.IsDBNull(8) ? null : reader.GetString(8),
            UnitMode = reader.GetString(9), BaseQuantity = reader.GetDecimal(10),
            Calories = NullableDecimal(reader, 11), Protein = NullableDecimal(reader, 12),
            Carbs = NullableDecimal(reader, 13), Fat = NullableDecimal(reader, 14),
            Sodium = NullableDecimal(reader, 15), Fiber = NullableDecimal(reader, 16),
            Warnings = ReadLabels(reader.GetString(17)), MissingFields = ReadLabels(reader.GetString(18)),
            CreatedAt = reader.GetDateTime(19), ExpiresAt = reader.GetDateTime(20)
        };
    }

    private static void AddProductParameters(SqlCommand command, Guid productId, int owner, NutritionProductValuesDto request, bool includeOwner = true)
    {
        command.Parameters.AddWithValue("@productId", productId);
        if (includeOwner) command.Parameters.AddWithValue("@owner", owner);
        command.Parameters.AddWithValue("@name", request.Name?.Trim() ?? "");
        command.Parameters.AddWithValue("@brand", Db(Limit(request.Brand, 100)));
        command.Parameters.AddWithValue("@unit", request.UnitMode);
        command.Parameters.AddWithValue("@base", request.BaseQuantity);
        command.Parameters.AddWithValue("@calories", Db(request.Calories));
        command.Parameters.AddWithValue("@protein", Db(request.Protein));
        command.Parameters.AddWithValue("@carbs", Db(request.Carbs));
        command.Parameters.AddWithValue("@fat", Db(request.Fat));
        command.Parameters.AddWithValue("@sodium", Db(request.Sodium));
        command.Parameters.AddWithValue("@fiber", Db(request.Fiber));
        command.Parameters.AddWithValue("@notes", Db(Limit(request.Notes, 500)));
    }

    private static void AddNutrients(SqlCommand command, decimal?[] values)
    {
        command.Parameters.AddWithValue("@calories", Db(values[0]));
        command.Parameters.AddWithValue("@protein", Db(values[1]));
        command.Parameters.AddWithValue("@carbs", Db(values[2]));
        command.Parameters.AddWithValue("@fat", Db(values[3]));
        command.Parameters.AddWithValue("@sodium", Db(values[4]));
        command.Parameters.AddWithValue("@fiber", Db(values[5]));
    }

    private static NutritionProductDto ReadProduct(SqlDataReader reader) => new()
    {
        ProductId = reader.GetGuid(0), OwnerUserId = reader.GetInt32(1), Name = reader.GetString(2),
        Brand = reader.IsDBNull(3) ? null : reader.GetString(3), UnitMode = reader.GetString(4),
        BaseQuantity = reader.GetDecimal(5), Calories = NullableDecimal(reader, 6),
        Protein = NullableDecimal(reader, 7), Carbs = NullableDecimal(reader, 8),
        Fat = NullableDecimal(reader, 9), Sodium = NullableDecimal(reader, 10),
        Fiber = NullableDecimal(reader, 11), HasImage = reader.GetBoolean(12),
        Notes = reader.IsDBNull(13) ? null : reader.GetString(13), IsActive = reader.GetBoolean(14),
        CreatedAt = reader.GetDateTime(15), UpdatedAt = reader.GetDateTime(16)
    };

    private static AiJobDto ReadJob(SqlDataReader reader) => new()
    {
        JobId = reader.GetGuid(0), OwnerUserId = reader.GetInt32(1), JobType = reader.GetString(2),
        EntityId = reader.IsDBNull(3) ? null : reader.GetString(3), InputJson = reader.GetString(4),
        InputVersion = reader.GetString(5), PersonalizationFingerprint = reader.IsDBNull(6) ? null : reader.GetString(6),
        Status = reader.GetString(7), AttemptCount = reader.GetInt32(8), MaxAttempts = reader.GetInt32(9),
        AvailableAt = reader.GetDateTime(10), LeasedBy = reader.IsDBNull(11) ? null : reader.GetString(11),
        LeaseExpiresAt = reader.IsDBNull(12) ? null : reader.GetDateTime(12),
        ResultJson = reader.IsDBNull(13) ? null : reader.GetString(13),
        ErrorCode = reader.IsDBNull(14) ? null : reader.GetString(14),
        ErrorMessage = reader.IsDBNull(15) ? null : reader.GetString(15), CreatedAt = reader.GetDateTime(16),
        UpdatedAt = reader.GetDateTime(17), StartedAt = reader.IsDBNull(18) ? null : reader.GetDateTime(18),
        CompletedAt = reader.IsDBNull(19) ? null : reader.GetDateTime(19)
    };

    private static decimal? NullableDecimal(SqlDataReader reader, int index) =>
        reader.IsDBNull(index) ? null : reader.GetDecimal(index);

    private static object Db(object? value) => value ?? DBNull.Value;

    private static string? Limit(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];
}
