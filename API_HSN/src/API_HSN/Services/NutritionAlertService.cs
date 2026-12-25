using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using Microsoft.Data.SqlClient;
using System.Data;

namespace API_HSN.Services;

public sealed class NutritionAlertService(IConfiguration configuration, CurrentUserAccessor current)
    : INutritionAlertService
{
    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection") ?? "";
    private readonly CurrentUserAccessor _current = current;

    public async Task<NutritionTargetDto?> GetTargetsAsync()
    {
        if (!_current.UserId.HasValue) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER, UPDATED_AT
FROM dbo.NUTRITION_TARGETS WHERE USER_ID=@owner";
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadTargets(reader) : new NutritionTargetDto();
    }

    public async Task<NutritionTargetDto?> SaveTargetsAsync(NutritionTargetDto request)
    {
        if (!_current.UserId.HasValue || !ValidTargets(request)) return null;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
MERGE dbo.NUTRITION_TARGETS WITH (HOLDLOCK) AS target
USING (SELECT @owner AS USER_ID) AS source ON target.USER_ID=source.USER_ID
WHEN MATCHED THEN UPDATE SET CALORIES=@calories, PROTEIN=@protein, CARBS=@carbs,
 FAT=@fat, SODIUM=@sodium, FIBER=@fiber, UPDATED_AT=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (USER_ID,CALORIES,PROTEIN,CARBS,FAT,SODIUM,FIBER)
 VALUES (@owner,@calories,@protein,@carbs,@fat,@sodium,@fiber);";
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        AddValues(command, request);
        await command.ExecuteNonQueryAsync();
        await transaction.CommitAsync();
        return await GetTargetsAsync();
    }

    public async Task<IReadOnlyList<NutritionAlertDto>> RefreshAsync(NutritionAlertRefreshDto request)
    {
        if (!_current.UserId.HasValue) return [];
        var date = request.TargetDate.Date;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Serializable);
        var targets = await ReadTargetsAsync(connection, transaction, _current.UserId.Value);
        var actuals = await ReadActualsAsync(connection, transaction, _current.UserId.Value, date);
        var active = NutritionAlertPolicy.Evaluate(ToValues(targets), actuals, request.DayComplete)
            .ToDictionary(item => item.NutrientCode, StringComparer.Ordinal);

        var values = new (string Code, string Direction, decimal? Target, decimal? Actual)[]
        {
            ("calories", "max", targets.Calories, actuals.Calories),
            ("protein", "min", targets.Protein, actuals.Protein),
            ("carbs", "max", targets.Carbs, actuals.Carbs),
            ("fat", "max", targets.Fat, actuals.Fat),
            ("sodium", "max", targets.Sodium, actuals.Sodium),
            ("fiber", "min", targets.Fiber, actuals.Fiber)
        };
        foreach (var value in values)
        {
            var isActive = active.ContainsKey(value.Code);
            await UpsertAlertAsync(connection, transaction, _current.UserId.Value, date,
                value.Code, value.Direction, value.Target, value.Actual, isActive);
        }
        await transaction.CommitAsync();
        return await ListAsync(new NutritionAlertListDto { TargetDate = date, ActiveOnly = false });
    }

    public async Task<IReadOnlyList<NutritionAlertDto>> ListAsync(NutritionAlertListDto request)
    {
        var alerts = new List<NutritionAlertDto>();
        if (!_current.UserId.HasValue) return alerts;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT ALERT_ID, ALERT_DATE, NUTRIENT_CODE, DIRECTION, TARGET_VALUE, ACTUAL_VALUE,
 IS_ACTIVE, IS_READ, READ_AT, REASON_CODE, CREATED_AT, UPDATED_AT
FROM dbo.NUTRITION_ALERTS
WHERE USER_ID=@owner AND (@date IS NULL OR ALERT_DATE=CAST(@date AS date))
 AND (@activeOnly=0 OR IS_ACTIVE=1)
ORDER BY ALERT_DATE DESC, NUTRIENT_CODE";
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        command.Parameters.AddWithValue("@date", request.TargetDate.HasValue ? request.TargetDate.Value.Date : DBNull.Value);
        command.Parameters.AddWithValue("@activeOnly", request.ActiveOnly);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync()) alerts.Add(ReadAlert(reader));
        return alerts;
    }

    public async Task<bool> MarkReadAsync(Guid alertId)
    {
        if (!_current.UserId.HasValue) return false;
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = @"
UPDATE dbo.NUTRITION_ALERTS SET IS_READ=1, READ_AT=COALESCE(READ_AT,SYSUTCDATETIME()),
 UPDATED_AT=SYSUTCDATETIME() WHERE ALERT_ID=@alertId AND USER_ID=@owner";
        command.Parameters.AddWithValue("@alertId", alertId);
        command.Parameters.AddWithValue("@owner", _current.UserId.Value);
        return await command.ExecuteNonQueryAsync() == 1;
    }

    private static async Task<NutritionTargetDto> ReadTargetsAsync(
        SqlConnection connection, SqlTransaction transaction, int owner)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
SELECT CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER, UPDATED_AT
FROM dbo.NUTRITION_TARGETS WITH (UPDLOCK, HOLDLOCK) WHERE USER_ID=@owner";
        command.Parameters.AddWithValue("@owner", owner);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadTargets(reader) : new NutritionTargetDto();
    }

    private static async Task<NutritionValues> ReadActualsAsync(
        SqlConnection connection, SqlTransaction transaction, int owner, DateTime date)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
WITH per_log AS (
 SELECT d.LOG_ID,d.IS_LEFTOVER,
  COALESCE(v.CALORIES,u.CALORIES) CALORIES,COALESCE(v.PROTEIN,u.PROTEIN) PROTEIN,
  COALESCE(v.CARBS,u.CARBS) CARBS,COALESCE(v.FAT,u.FAT) FAT,
  COALESCE(v.SODIUM,u.SODIUM) SODIUM,COALESCE(v.FIBER,u.FIBER) FIBER,
  d.LEFTOVER_CALORIES D_CALORIES,d.LEFTOVER_PROTEIN D_PROTEIN,
  d.LEFTOVER_CARBS D_CARBS,d.LEFTOVER_FAT D_FAT,
  d.LEFTOVER_SODIUM D_SODIUM,d.LEFTOVER_FIBER D_FIBER
 FROM dbo.DIET_LOGS d
 OUTER APPLY (SELECT TOP(1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p WHERE p.LOG_ID=d.LOG_ID
  AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER') ORDER BY p.PHOTO_ID DESC) p
 OUTER APPLY (SELECT TOP(1) a.CALORIES,a.PROTEIN,a.CARBS,a.FAT,a.SODIUM,a.FIBER
  FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) v
 OUTER APPLY (SELECT
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CALORIES) THEN NULL ELSE SUM(x.CALORIES) END CALORIES,
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.PROTEIN) THEN NULL ELSE SUM(x.PROTEIN) END PROTEIN,
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CARBS) THEN NULL ELSE SUM(x.CARBS) END CARBS,
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FAT) THEN NULL ELSE SUM(x.FAT) END FAT,
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.SODIUM) THEN NULL ELSE SUM(x.SODIUM) END SODIUM,
  CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FIBER) THEN NULL ELSE SUM(x.FIBER) END FIBER
  FROM dbo.NUTRITION_PRODUCT_USES x WHERE x.LOG_ID=d.LOG_ID AND x.OWNER_USER_ID=d.USER_ID) u
 WHERE d.USER_ID=@owner AND CAST(d.RECORD_TIME AS date)=CAST(@date AS date)
), net AS (
 SELECT
  CASE WHEN CALORIES IS NULL OR (IS_LEFTOVER=1 AND D_CALORIES IS NULL) THEN NULL WHEN CALORIES-COALESCE(D_CALORIES,0)<0 THEN 0 ELSE CALORIES-COALESCE(D_CALORIES,0) END CALORIES,
  CASE WHEN PROTEIN IS NULL OR (IS_LEFTOVER=1 AND D_PROTEIN IS NULL) THEN NULL WHEN PROTEIN-COALESCE(D_PROTEIN,0)<0 THEN 0 ELSE PROTEIN-COALESCE(D_PROTEIN,0) END PROTEIN,
  CASE WHEN CARBS IS NULL OR (IS_LEFTOVER=1 AND D_CARBS IS NULL) THEN NULL WHEN CARBS-COALESCE(D_CARBS,0)<0 THEN 0 ELSE CARBS-COALESCE(D_CARBS,0) END CARBS,
  CASE WHEN FAT IS NULL OR (IS_LEFTOVER=1 AND D_FAT IS NULL) THEN NULL WHEN FAT-COALESCE(D_FAT,0)<0 THEN 0 ELSE FAT-COALESCE(D_FAT,0) END FAT,
  CASE WHEN SODIUM IS NULL OR (IS_LEFTOVER=1 AND D_SODIUM IS NULL) THEN NULL WHEN SODIUM-COALESCE(D_SODIUM,0)<0 THEN 0 ELSE SODIUM-COALESCE(D_SODIUM,0) END SODIUM,
  CASE WHEN FIBER IS NULL OR (IS_LEFTOVER=1 AND D_FIBER IS NULL) THEN NULL WHEN FIBER-COALESCE(D_FIBER,0)<0 THEN 0 ELSE FIBER-COALESCE(D_FIBER,0) END FIBER
 FROM per_log
)
-- A known subtotal can already exceed a maximum. A minimum needs all recorded values.
SELECT
 SUM(CALORIES),
 CASE WHEN COUNT(*)=0 OR COUNT(PROTEIN)<>COUNT(*) THEN NULL ELSE SUM(PROTEIN) END,
 SUM(CARBS), SUM(FAT), SUM(SODIUM),
 CASE WHEN COUNT(*)=0 OR COUNT(FIBER)<>COUNT(*) THEN NULL ELSE SUM(FIBER) END
FROM net";
        command.Parameters.AddWithValue("@owner", owner);
        command.Parameters.AddWithValue("@date", date);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return new(null, null, null, null, null, null);
        return new(NullableDecimal(reader, 0), NullableDecimal(reader, 1), NullableDecimal(reader, 2),
            NullableDecimal(reader, 3), NullableDecimal(reader, 4), NullableDecimal(reader, 5));
    }

    private static async Task UpsertAlertAsync(
        SqlConnection connection, SqlTransaction transaction, int owner, DateTime date,
        string code, string direction, decimal? target, decimal? actual, bool active)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
MERGE dbo.NUTRITION_ALERTS AS t
USING (SELECT @owner USER_ID, CAST(@date AS date) ALERT_DATE, @code NUTRIENT_CODE) AS s
ON t.USER_ID=s.USER_ID AND t.ALERT_DATE=s.ALERT_DATE AND t.NUTRIENT_CODE=s.NUTRIENT_CODE
WHEN MATCHED THEN UPDATE SET DIRECTION=@direction, TARGET_VALUE=@target, ACTUAL_VALUE=@actual,
 IS_ACTIVE=@active,
 IS_READ=CASE WHEN @active=1 AND t.IS_ACTIVE=0 THEN 0 ELSE t.IS_READ END,
 READ_AT=CASE WHEN @active=1 AND t.IS_ACTIVE=0 THEN NULL ELSE t.READ_AT END,
 REASON_CODE=@reason, UPDATED_AT=SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT
 (USER_ID,ALERT_DATE,NUTRIENT_CODE,DIRECTION,TARGET_VALUE,ACTUAL_VALUE,IS_ACTIVE,IS_READ,REASON_CODE)
 VALUES (@owner,@date,@code,@direction,@target,@actual,@active,0,@reason);";
        command.Parameters.AddWithValue("@owner", owner);
        command.Parameters.AddWithValue("@date", date);
        command.Parameters.AddWithValue("@code", code);
        command.Parameters.AddWithValue("@direction", direction);
        command.Parameters.AddWithValue("@target", target.HasValue ? (object)target.Value : DBNull.Value);
        command.Parameters.AddWithValue("@actual", actual.HasValue ? (object)actual.Value : DBNull.Value);
        command.Parameters.AddWithValue("@active", active);
        command.Parameters.AddWithValue("@reason", direction == "max" ? "target_max_exceeded" : "target_min_not_met");
        await command.ExecuteNonQueryAsync();
    }

    private static bool ValidTargets(NutritionTargetDto value) =>
        Positive(value.Calories) && Positive(value.Protein) && Positive(value.Carbs) &&
        Positive(value.Fat) && Positive(value.Sodium) && Positive(value.Fiber);

    private static bool Positive(decimal? value) => !value.HasValue || value.Value > 0;

    private static NutritionValues ToValues(NutritionTargetDto value) =>
        new(value.Calories, value.Protein, value.Carbs, value.Fat, value.Sodium, value.Fiber);

    private static void AddValues(SqlCommand command, NutritionTargetDto value)
    {
        command.Parameters.AddWithValue("@calories", Db(value.Calories));
        command.Parameters.AddWithValue("@protein", Db(value.Protein));
        command.Parameters.AddWithValue("@carbs", Db(value.Carbs));
        command.Parameters.AddWithValue("@fat", Db(value.Fat));
        command.Parameters.AddWithValue("@sodium", Db(value.Sodium));
        command.Parameters.AddWithValue("@fiber", Db(value.Fiber));
    }

    private static NutritionTargetDto ReadTargets(SqlDataReader reader) => new()
    {
        Calories = NullableDecimal(reader, 0), Protein = NullableDecimal(reader, 1),
        Carbs = NullableDecimal(reader, 2), Fat = NullableDecimal(reader, 3),
        Sodium = NullableDecimal(reader, 4), Fiber = NullableDecimal(reader, 5),
        UpdatedAt = reader.GetDateTime(6)
    };

    private static NutritionAlertDto ReadAlert(SqlDataReader reader) => new()
    {
        AlertId = reader.GetGuid(0), AlertDate = reader.GetDateTime(1), NutrientCode = reader.GetString(2),
        Direction = reader.GetString(3), TargetValue = NullableDecimal(reader, 4), ActualValue = NullableDecimal(reader, 5),
        IsActive = reader.GetBoolean(6), IsRead = reader.GetBoolean(7),
        ReadAt = reader.IsDBNull(8) ? null : reader.GetDateTime(8), ReasonCode = reader.GetString(9),
        CreatedAt = reader.GetDateTime(10), UpdatedAt = reader.GetDateTime(11)
    };

    private static decimal? NullableDecimal(SqlDataReader reader, int index) =>
        reader.IsDBNull(index) ? null : reader.GetDecimal(index);

    private static object Db(object? value) => value ?? DBNull.Value;
}
