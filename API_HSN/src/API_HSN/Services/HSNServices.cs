using Microsoft.Data.SqlClient;
using API_HSN.Dtos;
using API_HSN.Models;
using ResponseModel;
using System.Data;
using API_HSN.Interfaces;
using API_HSN.Security;
using HSN.Leftovers;
using HSN.Nutrition;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;

namespace API_HSN.Services
{
    public class HSNServices : IHSNServices
    {
        private readonly string _conn;
        private readonly CurrentUserAccessor _current;
        private readonly ILogger<HSNServices>? _logger;

        public HSNServices(IConfiguration config, CurrentUserAccessor current, ILogger<HSNServices>? logger = null)
        {
            _conn = config.GetConnectionString("DefaultConnection") ?? "";
            _current = current;
            _logger = logger;
        }

        private static ResponseModel<object> Forbidden() =>
            new() { Status = ResponseStatus.Failed, Description = "Forbidden", Results = null };

        private bool CanAccessUser(int userId) => _current.CanAccessUser(userId);

        private async Task<bool> OwnsResourceAsync(string table, string keyColumn, int key)
        {
            if (_current.IsAdmin) return true;
            if (!_current.UserId.HasValue) return false;

            await using var conn = new SqlConnection(_conn);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            // table/keyColumn are internal constants supplied only by this class.
            cmd.CommandText = $"SELECT COUNT(1) FROM dbo.{table} WHERE {keyColumn} = @key AND USER_ID = @userId";
            cmd.Parameters.AddWithValue("@key", key);
            cmd.Parameters.AddWithValue("@userId", _current.UserId.Value);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private async Task<bool> OwnsPhotoAsync(int photoId)
        {
            if (_current.IsAdmin) return true;
            if (!_current.UserId.HasValue) return false;

            await using var conn = new SqlConnection(_conn);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT COUNT(1)
FROM dbo.MEAL_PHOTOS p
JOIN dbo.DIET_LOGS d ON d.LOG_ID = p.LOG_ID
WHERE p.PHOTO_ID = @photoId AND d.USER_ID = @userId";
            cmd.Parameters.AddWithValue("@photoId", photoId);
            cmd.Parameters.AddWithValue("@userId", _current.UserId.Value);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync()) > 0;
        }

        private async Task<ResponseModel<object>> ExecSafe(string sql, params SqlParameter[] p)
        {
            try
            {
                using var conn = new SqlConnection(_conn);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddRange(p);
                var rows = await cmd.ExecuteNonQueryAsync();

                return new ResponseModel<object>
                {
                    Status = ResponseStatus.Success,
                    Description = "Success",
                    Results = new List<object> { new { affectedRows = rows } }
                };
            }
            catch (Exception ex)
            {
                return DatabaseFailure(ex);
            }
        }

        private async Task<ResponseModel<object>> ExecScalarSafe(string sql, params SqlParameter[] p)
        {
            try
            {
                using var conn = new SqlConnection(_conn);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddRange(p);
                var scalar = await cmd.ExecuteScalarAsync();
                return new ResponseModel<object>
                {
                    Status = ResponseStatus.Success,
                    Description = "Success",
                    Results = new List<object> { new { newId = scalar } }
                };
            }
            catch (Exception ex)
            {
                return DatabaseFailure(ex);
            }
        }

        private async Task<ResponseModel<object>> QuerySafe(string sql, params SqlParameter[] p)
        {
            try
            {
                using var conn = new SqlConnection(_conn);
                await conn.OpenAsync();
                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddRange(p);

                using var reader = await cmd.ExecuteReaderAsync();
                var list = new List<object>();

                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object>();
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null! : reader.GetValue(i);
                    }
                    list.Add(row);
                }

                return new ResponseModel<object> { Status = ResponseStatus.Success, Description = "Success", Results = list };
            }
            catch (Exception ex)
            {
                return DatabaseFailure(ex);
            }
        }

        private static ResponseModel<object> NotSupported(string msg) =>
            new() { Status = ResponseStatus.Failed, Description = msg, Results = null };

        private ResponseModel<object> DatabaseFailure(Exception error, [CallerMemberName] string operation = "")
        {
            var sql = error as SqlException;
            var userMessage = sql?.Number switch
            {
                2601 or 2627 when sql.Message.Contains("UX_USER_DISEASES_USER_CAT", StringComparison.OrdinalIgnoreCase)
                    => "此慢性病已在清單中，不需重複新增",
                2601 or 2627 when sql.Message.Contains("UX_USER_DIET_RESTRICTIONS_USER_RES", StringComparison.OrdinalIgnoreCase)
                    => "此項目已在清單中，不需重複新增",
                547 when sql.Message.Contains("FK_USERDISEASES_CAT", StringComparison.OrdinalIgnoreCase)
                    => "找不到指定的慢性病項目",
                547 when sql.Message.Contains("FK_USERDIETRES_RESTRICTION", StringComparison.OrdinalIgnoreCase)
                    => "找不到指定的飲食禁忌項目",
                51015 => "餐點已有剩食或沒有原餐分析",
                51020 => "本餐正在儲存，請稍後再試。",
                _ => null
            };
            if (userMessage is not null) return NotSupported(userMessage);
            _logger?.LogWarning("HSN database operation {Operation} failed with {ExceptionType}, SQL error {ErrorNumber}",
                operation, error.GetType().Name, sql?.Number);
            return NotSupported("目前無法存取資料，請稍後再試。");
        }

        private async Task<ResponseModel<object>> TransactionSafe(
            Func<SqlConnection, SqlTransaction, Task<ResponseModel<object>>> work)
        {
            try
            {
                using var conn = new SqlConnection(_conn);
                await conn.OpenAsync();
                using var trn = conn.BeginTransaction();
                var result = await work(conn, trn);
                await trn.CommitAsync();
                return result;
            }
            catch (Exception ex)
            {
                return DatabaseFailure(ex);
            }
        }

        // ===== USER =====
        // dbo.USERS(USER_ID int IDENTITY PK, USERNAME nvarchar, CREATED_AT datetime)
        public Task<ResponseModel<object>> SaveUserNameAsync(UserNameDto d) =>
            QuerySafe(@"
INSERT INTO dbo.USERS (USERNAME, CREATED_AT)
OUTPUT INSERTED.USER_ID AS UserId, INSERTED.USERNAME AS UserName, INSERTED.CREATED_AT AS CreatedAt
VALUES (@name, GETDATE())",
                new SqlParameter("@name", d.UserName));

        // dbo.USER_DISEASES(USER_DISEASE_ID int IDENTITY PK, USER_ID int FK→USERS, CATEGORY_ID int FK→DISEASE_CATEGORIES.CAT_ID, CREATED_AT datetime)
        /// <summary>
        /// 新增使用者慢性病。重複時由 UX_USER_DISEASES_USER_CAT 唯一索引擋下，
        /// 這裡把資料庫的原始錯誤換成使用者看得懂的訊息。
        /// 判斷索引名稱而非錯誤字串，因為 SQL Server 的錯誤訊息會隨語系不同。
        /// </summary>
        public async Task<ResponseModel<object>> SaveDiseaseAsync(DiseaseDto d)
        {
            if (!CanAccessUser(d.UserId)) return Forbidden();

            return await QuerySafe(@"
DECLARE @out TABLE(UserDiseaseId int, UserId int, CategoryId int, CreatedAt datetime);
INSERT INTO dbo.USER_DISEASES (USER_ID, CATEGORY_ID)
OUTPUT INSERTED.USER_DISEASE_ID, INSERTED.USER_ID,
       INSERTED.CATEGORY_ID, INSERTED.CREATED_AT INTO @out
VALUES (@userId, @categoryId);
SELECT UserDiseaseId,UserId,CategoryId,CreatedAt FROM @out",
                new SqlParameter("@userId", d.UserId),
                new SqlParameter("@categoryId", d.CategoryId));

        }

        public async Task<ResponseModel<object>> DeleteDiseaseAsync(DeleteDiseaseDto d)
        {
            if (!await OwnsResourceAsync("USER_DISEASES", "USER_DISEASE_ID", d.UserDiseaseId))
                return Forbidden();
            return await ExecSafe(@"DELETE FROM dbo.USER_DISEASES WHERE USER_DISEASE_ID = @id",
                new SqlParameter("@id", d.UserDiseaseId));
        }

        // ===== 飲食禁忌與過敏原 =====
        // 結構與慢性病相同：主檔 + 關聯表 + (USER_ID, RESTRICTION_ID) 唯一索引

        public Task<ResponseModel<object>> GetDietRestrictionCategoriesAsync() =>
            QuerySafe(@"
SELECT RESTRICTION_ID AS RestrictionId, RESTRICTION_NAME AS RestrictionName, RESTRICTION_TYPE AS RestrictionType
FROM dbo.DIET_RESTRICTION_CATEGORIES
ORDER BY RESTRICTION_TYPE DESC, RESTRICTION_NAME");

        // JOIN 主檔把名稱與類型帶出來，否則畫面上只拿得到 ID
        public Task<ResponseModel<object>> GetUserDietRestrictionsAsync(UserIdDto d) =>
            QuerySafe(@"
SELECT ur.USER_RESTRICTION_ID AS UserRestrictionId, ur.USER_ID AS UserId,
       ur.RESTRICTION_ID AS RestrictionId, rc.RESTRICTION_NAME AS RestrictionName,
       rc.RESTRICTION_TYPE AS RestrictionType, ur.CREATED_AT AS CreatedAt
FROM dbo.USER_DIET_RESTRICTIONS ur
LEFT JOIN dbo.DIET_RESTRICTION_CATEGORIES rc ON rc.RESTRICTION_ID = ur.RESTRICTION_ID
WHERE ur.USER_ID = @uid
ORDER BY ur.USER_RESTRICTION_ID DESC",
                new SqlParameter("@uid", d.UserId));

        /// <summary>
        /// 新增使用者飲食禁忌。重複時由唯一索引擋下，這裡換成使用者看得懂的訊息。
        /// 與 SaveDiseaseAsync 一樣判斷索引名稱而非錯誤字串，避免受伺服器語系影響。
        /// </summary>
        public async Task<ResponseModel<object>> SaveDietRestrictionAsync(DietRestrictionDto d)
        {
            if (!CanAccessUser(d.UserId)) return Forbidden();

            return await QuerySafe(@"
DECLARE @out TABLE(UserRestrictionId int, UserId int, RestrictionId int, CreatedAt datetime);
INSERT INTO dbo.USER_DIET_RESTRICTIONS (USER_ID, RESTRICTION_ID)
OUTPUT INSERTED.USER_RESTRICTION_ID, INSERTED.USER_ID,
       INSERTED.RESTRICTION_ID, INSERTED.CREATED_AT INTO @out
VALUES (@userId, @restrictionId);
SELECT UserRestrictionId,UserId,RestrictionId,CreatedAt FROM @out",
                new SqlParameter("@userId", d.UserId),
                new SqlParameter("@restrictionId", d.RestrictionId));

        }

        public async Task<ResponseModel<object>> DeleteDietRestrictionAsync(DeleteDietRestrictionDto d)
        {
            if (!await OwnsResourceAsync("USER_DIET_RESTRICTIONS", "USER_RESTRICTION_ID", d.UserRestrictionId))
                return Forbidden();
            return await ExecSafe(@"DELETE FROM dbo.USER_DIET_RESTRICTIONS WHERE USER_RESTRICTION_ID = @id",
                new SqlParameter("@id", d.UserRestrictionId));
        }

        // dbo.HEALTH_METRICS(METRIC_ID int IDENTITY PK, USER_ID int FK, RECORD_DATE datetime, WEIGHT decimal, BLOOD_GLUCOSE decimal, BLOOD_PRESSURE nvarchar)
        public Task<ResponseModel<object>> SaveHealthMetricsAsync(HealthMetricsDto d) =>
            QuerySafe(@"
DECLARE @out TABLE(MetricId int, UserId int, Height decimal(5,1), Weight decimal(5,2),
 BloodGlucose decimal(5,2), BloodPressure nvarchar(20), RecordDate datetime,
 ActivityFactor decimal(4,2), StressFactor decimal(4,2));
INSERT INTO dbo.HEALTH_METRICS (USER_ID, RECORD_DATE, HEIGHT, WEIGHT, BLOOD_GLUCOSE, BLOOD_PRESSURE, ACTIVITY_FACTOR, STRESS_FACTOR)
OUTPUT INSERTED.METRIC_ID, INSERTED.USER_ID, INSERTED.HEIGHT, INSERTED.WEIGHT,
       INSERTED.BLOOD_GLUCOSE, INSERTED.BLOOD_PRESSURE, INSERTED.RECORD_DATE,
       INSERTED.ACTIVITY_FACTOR, INSERTED.STRESS_FACTOR INTO @out
VALUES (@u_id, GETDATE(), @h, @w, @g, @p, @af, @sf);
SELECT MetricId,UserId,Height,Weight,BloodGlucose,BloodPressure,RecordDate,ActivityFactor,StressFactor FROM @out",
                new SqlParameter("@u_id", d.UserId),
                new SqlParameter("@h", (object?)d.Height ?? DBNull.Value),
                new SqlParameter("@w", (object?)d.Weight ?? DBNull.Value),
                new SqlParameter("@g", (object?)d.BloodGlucose ?? DBNull.Value),
                new SqlParameter("@p", (object?)d.BloodPressure ?? DBNull.Value),
                new SqlParameter("@af", (object?)d.ActivityFactor ?? DBNull.Value),
                new SqlParameter("@sf", (object?)d.StressFactor ?? DBNull.Value));

        public Task<ResponseModel<object>> GetUserListAsync() =>
            QuerySafe(@"SELECT USER_ID AS UserId, USERNAME AS UserName, CREATED_AT AS CreatedAt FROM dbo.USERS ORDER BY USER_ID");

        // 與 GetUserListAsync 同一組欄位，只是限定單筆。
        // GetUserProfileAsync 回的是健康資料，沒有 UserId/CreatedAt，不能拿來當「依 ID 取使用者」用。
        public Task<ResponseModel<object>> GetUserByIdAsync(UserIdDto d) =>
            QuerySafe(@"SELECT USER_ID AS UserId, USERNAME AS UserName, CREATED_AT AS CreatedAt FROM dbo.USERS WHERE USER_ID = @uid",
                new SqlParameter("@uid", d.UserId));

        public Task<ResponseModel<object>> UpdateUserAsync(UserUpdateDto d) =>
            QuerySafe(@"
UPDATE dbo.USERS SET USERNAME = COALESCE(@name, USERNAME) WHERE USER_ID = @uid;
SELECT USER_ID AS UserId, USERNAME AS UserName, CREATED_AT AS CreatedAt FROM dbo.USERS WHERE USER_ID = @uid",
                new SqlParameter("@uid", d.UserId),
                new SqlParameter("@name", (object?)d.UserName ?? DBNull.Value));

        public Task<ResponseModel<object>> GetLatestHealthMetricAsync(UserIdDto d) =>
            QuerySafe(@"
SELECT TOP 1 METRIC_ID AS MetricId, USER_ID AS UserId, HEIGHT AS Height, WEIGHT AS Weight, BLOOD_GLUCOSE AS BloodGlucose,
       BLOOD_PRESSURE AS BloodPressure, ACTIVITY_FACTOR AS ActivityFactor, STRESS_FACTOR AS StressFactor,
       RECORD_DATE AS RecordDate
FROM dbo.HEALTH_METRICS WHERE USER_ID = @uid ORDER BY RECORD_DATE DESC",
                new SqlParameter("@uid", d.UserId));

        public Task<ResponseModel<object>> GetHealthMetricHistoryAsync(HealthHistoryQueryDto d) =>
            QuerySafe(@"
SELECT METRIC_ID AS MetricId, USER_ID AS UserId, HEIGHT AS Height, WEIGHT AS Weight, BLOOD_GLUCOSE AS BloodGlucose,
       BLOOD_PRESSURE AS BloodPressure, ACTIVITY_FACTOR AS ActivityFactor, STRESS_FACTOR AS StressFactor,
       RECORD_DATE AS RecordDate
FROM dbo.HEALTH_METRICS
WHERE USER_ID = @uid
  AND (@start IS NULL OR RECORD_DATE >= @start)
  AND (@end IS NULL OR RECORD_DATE <= @end)
ORDER BY RECORD_DATE DESC",
                new SqlParameter("@uid", d.UserId),
                new SqlParameter("@start", (object?)d.StartDate ?? DBNull.Value),
                new SqlParameter("@end", (object?)d.EndDate ?? DBNull.Value));

        public async Task<ResponseModel<object>> GetDashboardSummaryAsync(DashboardSummaryQueryDto d)
        {
            if (!CanAccessUser(d.UserId)) return Forbidden();
            return await QuerySafe(@"
;WITH M AS (
 SELECT dl.LOG_ID,
  CASE WHEN COALESCE(v.CALORIES,u.CALORIES) IS NULL OR (dl.IS_LEFTOVER=1 AND dl.LEFTOVER_CALORIES IS NULL)
   THEN NULL ELSE CASE WHEN COALESCE(v.CALORIES,u.CALORIES)-COALESCE(dl.LEFTOVER_CALORIES,0)<0 THEN 0
   ELSE COALESCE(v.CALORIES,u.CALORIES)-COALESCE(dl.LEFTOVER_CALORIES,0) END END Calories
 FROM dbo.DIET_LOGS dl
 OUTER APPLY (SELECT TOP(1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p WHERE p.LOG_ID=dl.LOG_ID
  AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER') ORDER BY p.PHOTO_ID DESC) p
 OUTER APPLY (SELECT TOP(1) a.CALORIES FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) v
 OUTER APPLY (SELECT CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CALORIES) THEN NULL ELSE SUM(x.CALORIES) END CALORIES
  FROM dbo.NUTRITION_PRODUCT_USES x WHERE x.LOG_ID=dl.LOG_ID AND x.OWNER_USER_ID=dl.USER_ID) u
 WHERE dl.USER_ID=@uid AND CAST(dl.RECORD_TIME AS date)=CAST(@date AS date)
)
SELECT COUNT(*) MealCount,CASE WHEN COUNT(Calories)=0 THEN NULL ELSE SUM(Calories) END TotalCalories,
 COUNT(Calories) CaloriesKnownCount,
 CAST(CASE WHEN COUNT(*)>0 AND COUNT(Calories)=COUNT(*) THEN 1 ELSE 0 END AS bit) CaloriesComplete
FROM M",
                new SqlParameter("@uid", d.UserId), new SqlParameter("@date", d.TargetDate));
        }

        public Task<ResponseModel<object>> GetDiseaseCategoriesAsync() =>
            QuerySafe("SELECT CAT_ID AS CategoryId, CAT_NAME AS CatName FROM dbo.DISEASE_CATEGORIES ORDER BY CAT_ID");

        // JOIN 分類表把病名一起帶出來：前端要顯示名稱，原本只回 CATEGORY_ID 會讓標籤變空白。
        public Task<ResponseModel<object>> GetUserDiseasesAsync(UserIdDto d) =>
            QuerySafe(@"
SELECT ud.USER_DISEASE_ID AS UserDiseaseId, ud.USER_ID AS UserId,
       ud.CATEGORY_ID AS CategoryId, dc.CAT_NAME AS CatName, ud.CREATED_AT AS CreatedAt
FROM dbo.USER_DISEASES ud
LEFT JOIN dbo.DISEASE_CATEGORIES dc ON dc.CAT_ID = ud.CATEGORY_ID
WHERE ud.USER_ID = @uid
ORDER BY ud.USER_DISEASE_ID DESC",
                new SqlParameter("@uid", d.UserId));

        public Task<ResponseModel<object>> GetRecipeListAsync(RecipeQueryDto d) =>
            QuerySafe(@"
SELECT r.RECIPE_ID AS RecipeId, r.TITLE AS Title, r.INGREDIENTS AS Ingredients,
       (SELECT TOP 1 CALORIES FROM dbo.RECIPE_TAGS WHERE RECIPE_ID = r.RECIPE_ID) AS Calories,
       (SELECT TOP 1 PROTEIN FROM dbo.RECIPE_TAGS WHERE RECIPE_ID = r.RECIPE_ID) AS Protein
FROM dbo.RECIPES r
WHERE (@keyword IS NULL OR r.TITLE LIKE '%' + @keyword + '%')
ORDER BY r.RECIPE_ID",
                new SqlParameter("@keyword", (object?)d.Keyword ?? DBNull.Value));

        public Task<ResponseModel<object>> GetRecipeByIdAsync(RecipeIdDto d) =>
            QuerySafe(@"
SELECT r.RECIPE_ID AS RecipeId, r.TITLE AS Title, r.INGREDIENTS AS Ingredients,
       (SELECT TOP 1 CALORIES FROM dbo.RECIPE_TAGS WHERE RECIPE_ID = r.RECIPE_ID) AS Calories,
       (SELECT TOP 1 PROTEIN FROM dbo.RECIPE_TAGS WHERE RECIPE_ID = r.RECIPE_ID) AS Protein
FROM dbo.RECIPES r
WHERE r.RECIPE_ID = @id",
                new SqlParameter("@id", d.RecipeId));

        // 欄位一律用 PascalCase 別名輸出：原本回 BLOOD_GLUCOSE / BLOOD_PRESSURE 這種底線名稱，
        // 前端 DTO 是 BloodGlucose / BloodPressure，JSON 的大小寫不敏感比對不會忽略底線，
        // 導致血糖血壓永遠繫結不上而顯示 "--"。
        // BMI 不落資料庫，由身高體重即時算，避免存了之後與量測值不同步。
        public Task<ResponseModel<object>> GetUserProfileAsync(UserIdDto d) =>
            QuerySafe(@"
SELECT TOP 1 COALESCE(u.USER_NAME, u.USERNAME) AS UserName,
       u.GENDER   AS Gender,
       u.BIRTHDAY AS Birthday,
       u.EXPERIENCE_MODE AS ExperienceMode,
       u.MEDICATIONS AS Medications,
       h.HEIGHT          AS Height,
       h.WEIGHT          AS Weight,
       h.BLOOD_GLUCOSE   AS BloodGlucose,
       h.BLOOD_PRESSURE  AS BloodPressure,
       h.ACTIVITY_FACTOR AS ActivityFactor,
       h.STRESS_FACTOR   AS StressFactor,
       h.RECORD_DATE     AS RecordDate,
       CASE WHEN h.HEIGHT > 0 AND h.WEIGHT > 0
            THEN CAST(h.WEIGHT / ((h.HEIGHT / 100.0) * (h.HEIGHT / 100.0)) AS decimal(5,2))
       END AS BMI
FROM dbo.USERS u
LEFT JOIN dbo.HEALTH_METRICS h ON u.USER_ID = h.USER_ID
WHERE u.USER_ID = @uid
ORDER BY h.RECORD_DATE DESC",
                new SqlParameter("@uid", d.UserId));

        // ===== MEAL =====
        // dbo.DIET_LOGS(LOG_ID int IDENTITY PK, MEAL_TYPE nvarchar, RECORD_TIME datetime, USER_ID int FK→USERS)
        // dbo.MEAL_PHOTOS(PHOTO_ID int IDENTITY PK, LOG_ID int FK→DIET_LOGS, PHOTO_BLOB varbinary, METADATA nvarchar, TIMING_TAG nvarchar)
        // dbo.VLM_ANALYSIS(ANALYSIS_ID int IDENTITY PK, PHOTO_ID int FK→MEAL_PHOTOS, CALORIES decimal, PROTEIN decimal, REMARK nvarchar)
        public async Task<ResponseModel<object>> SaveCompleteMealPhotoAsync(CompleteMealPhotoDto d)
        {
            if (d.Photo is null || d.Photo.Length is <= 0 or > MealSaveInputPolicy.MaxImageBytes)
                return NotSupported("圖片無效或超過 12 MB");
            if (d.SubmissionId == Guid.Empty)
                return NotSupported("儲存識別碼無效");
            if (!MealSaveInputPolicy.NutritionIsValid(d.Calories, d.Protein, d.Carbs, d.Fat, d.Sodium, d.Fiber))
                return NotSupported("營養值必須是非負有限數值");
            if (!MealSaveInputPolicy.IsValidGpuResultJson(d.GpuResultJson))
                return NotSupported("GPU 辨識結果必須是 1 MB 內的 JSON object");
            if (!MealSaveInputPolicy.IsValidReviewMetadata(d.Confidence, d.WarningsJson))
                return NotSupported("辨識審查資訊格式無效");
            if (d.EstimatedNutrients is < 0 or > 63)
                return NotSupported("估算欄位無效");
            if (d.FoodWeight.HasValue && d.FoodWeight.Value < 0)
                return NotSupported("食物重量不得為負數");

            using var ms = new MemoryStream();
            await d.Photo.CopyToAsync(ms);
            byte[] imageBytes = ms.ToArray();
            if (!MealSaveInputPolicy.IsSupportedImage(imageBytes))
                return NotSupported("圖片內容不是支援的 JPEG、PNG 或 WebP");
            DateTime now = d.RecordDate ?? DateTime.Now;

            if (!int.TryParse(d.UserId, out var uid))
                return NotSupported($"UserId 必須是 int（dbo.USERS.USER_ID 為 int IDENTITY），收到：{d.UserId}");
            if (!CanAccessUser(uid))
                return Forbidden();

            return await TransactionSafe(async (conn, trn) =>
            {
                if (d.SubmissionId is { } submissionId)
                {
                    // Hold this owner's draft until the photo, nutrients and meal are committed together.
                    using var replay = new SqlCommand(@"
DECLARE @lockResult int;
EXEC @lockResult = sys.sp_getapplock @Resource=@draft, @LockMode='Exclusive',
    @LockOwner='Transaction', @LockTimeout=8000;
IF @lockResult < 0 THROW 51020, 'Meal submission is busy.', 1;

SELECT d.LOG_ID, p.PHOTO_ID, d.RECORD_TIME
FROM dbo.DIET_LOGS d
CROSS APPLY (SELECT TOP (1) PHOTO_ID FROM dbo.MEAL_PHOTOS
             WHERE LOG_ID=d.LOG_ID ORDER BY PHOTO_ID) p
WHERE d.USER_ID=@uid AND d.SUBMISSION_ID=@submissionId;", conn, trn);
                    replay.Parameters.Add("@draft", SqlDbType.NVarChar, 255).Value = $"meal-photo:{uid}:{submissionId:N}";
                    replay.Parameters.Add("@uid", SqlDbType.Int).Value = uid;
                    replay.Parameters.Add("@submissionId", SqlDbType.UniqueIdentifier).Value = submissionId;
                    await using var existing = await replay.ExecuteReaderAsync();
                    if (await existing.ReadAsync())
                        return MealPhotoSaved(existing.GetInt32(0), existing.GetInt32(1), existing.GetDateTime(2), alreadySaved: true);
                }

                using var cmdLog = new SqlCommand(@"
INSERT INTO dbo.DIET_LOGS (USER_ID, MEAL_TYPE, RECORD_TIME, MEAL_NAME, INGREDIENTS, PORTION, NOTES, FOOD_WEIGHT, SUBMISSION_ID)
VALUES (@uid, @type, @rtime, @mealName, @ingredients, @portion, @notes, @foodWeight, @submissionId);
SELECT CAST(SCOPE_IDENTITY() AS int);", conn, trn);
                cmdLog.Parameters.Add(new SqlParameter("@uid", uid));
                cmdLog.Parameters.Add("@submissionId", SqlDbType.UniqueIdentifier).Value = (object?)d.SubmissionId ?? DBNull.Value;
                cmdLog.Parameters.Add(new SqlParameter("@type", d.MealType ?? "未知餐點"));
                cmdLog.Parameters.Add(new SqlParameter("@rtime", now));
                cmdLog.Parameters.Add(new SqlParameter("@mealName", (object?)d.MealName ?? DBNull.Value));
                cmdLog.Parameters.Add(new SqlParameter("@ingredients", (object?)d.Ingredients ?? DBNull.Value));
                cmdLog.Parameters.Add(new SqlParameter("@portion", (object?)d.Portion ?? DBNull.Value));
                cmdLog.Parameters.Add(new SqlParameter("@notes", (object?)d.Notes ?? DBNull.Value));
                cmdLog.Parameters.Add(new SqlParameter("@foodWeight", (object?)d.FoodWeight ?? DBNull.Value));
                int logId = (int)(await cmdLog.ExecuteScalarAsync())!;

                using var cmdPhoto = new SqlCommand(@"
INSERT INTO dbo.MEAL_PHOTOS (LOG_ID, PHOTO_BLOB, METADATA, TIMING_TAG) VALUES (@log_id, @blob, @meta, @ttag);
SELECT CAST(SCOPE_IDENTITY() AS int);", conn, trn);
                cmdPhoto.Parameters.Add(new SqlParameter("@log_id", logId));
                cmdPhoto.Parameters.Add(new SqlParameter("@blob", SqlDbType.VarBinary) { Value = imageBytes });
                cmdPhoto.Parameters.Add(new SqlParameter("@meta", DBNull.Value));
                cmdPhoto.Parameters.Add(new SqlParameter("@ttag", d.MealType ?? (object)DBNull.Value));
                int photoId = (int)(await cmdPhoto.ExecuteScalarAsync())!;

                using var cmdVlm = new SqlCommand(@"
INSERT INTO dbo.VLM_ANALYSIS
 (PHOTO_ID, CALORIES, PROTEIN, CARBS, FAT, SODIUM, FIBER, CONFIDENCE, WARNINGS_JSON, NEEDS_MANUAL_REVIEW, REMARK, ESTIMATED_NUTRIENTS)
VALUES (@photoId, @calories, @protein, @carbs, @fat, @sodium, @fiber, @confidence, @warnings, @needsReview, @remark, @estimated)", conn, trn);
                cmdVlm.Parameters.Add(new SqlParameter("@photoId", photoId));
                cmdVlm.Parameters.Add(new SqlParameter("@calories", (object?)d.Calories ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@protein", (object?)d.Protein ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@carbs", (object?)d.Carbs ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@fat", (object?)d.Fat ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@sodium", (object?)d.Sodium ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@fiber", (object?)d.Fiber ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@confidence", (object?)d.Confidence ?? DBNull.Value));
                cmdVlm.Parameters.Add(new SqlParameter("@warnings", string.IsNullOrWhiteSpace(d.WarningsJson) ? "[]" : d.WarningsJson));
                cmdVlm.Parameters.Add(new SqlParameter("@needsReview", MealSaveInputPolicy.PersistedNeedsManualReview));
                cmdVlm.Parameters.Add(new SqlParameter("@estimated", (byte)d.EstimatedNutrients));
                cmdVlm.Parameters.Add(new SqlParameter("@remark", string.IsNullOrEmpty(d.GpuResultJson) ? "N/A" : d.GpuResultJson));
                await cmdVlm.ExecuteNonQueryAsync();

                return MealPhotoSaved(logId, photoId, now, alreadySaved: false);
            });
        }

        private static ResponseModel<object> MealPhotoSaved(int logId, int photoId, DateTime recordDate, bool alreadySaved) => new()
        {
            Status = ResponseStatus.Success,
            Description = "整合紀錄成功",
            Results = [new { LogId = logId, PhotoId = photoId, RecordDate = recordDate, AlreadySaved = alreadySaved }]
        };

        // 三個問題一次修掉：
        // 1. 原本綁 UserIdDto，上游傳來的 TargetDate 被丟掉 → 查「當日餐點」卻回傳全部歷史。
        // 2. 欄位名直接用資料表的底線命名，前端 DietLogDetailDto 是 PascalCase；
        //    System.Text.Json 的 PropertyNameCaseInsensitive 不會忽略底線，LOG_ID 對不到 LogId，
        //    結果每個欄位都是 null，畫面上熱量永遠是 0。
        // 3. 只回 REMARK，沒有餐名與營養值，前端根本拿不到要顯示的內容。
        public Task<ResponseModel<object>> GetDietLogsAsync(DietLogQueryDto d)
        {
            var date = d.TargetDate.Date;
            if (date < System.Data.SqlTypes.SqlDateTime.MinValue.Value)
                return Task.FromResult(new ResponseModel<object> { Status = ResponseStatus.Success, Description = "Success", Results = [] });

            return QuerySafe(@"
SELECT d.LOG_ID AS LogId, d.MEAL_TYPE AS MealType, d.RECORD_TIME AS RecordDate,
       d.MEAL_NAME AS MealName, d.INGREDIENTS AS Ingredients, d.PORTION AS Portion,
       d.NOTES AS Notes, d.FOOD_WEIGHT AS FoodWeight, d.LEFTOVER_WEIGHT AS LeftoverWeight,
       COALESCE(v.CALORIES, u.CALORIES) AS TotalCalories,
       COALESCE(v.PROTEIN, u.PROTEIN) AS Protein,
       COALESCE(v.CARBS, u.CARBS) AS Carbs,
       COALESCE(v.FAT, u.FAT) AS Fat,
       COALESCE(v.SODIUM, u.SODIUM) AS Sodium, COALESCE(v.FIBER, u.FIBER) AS Fiber,
       v.CONFIDENCE AS Confidence, v.WARNINGS_JSON AS WarningsJson,
       v.NEEDS_MANUAL_REVIEW AS NeedsManualReview,
       COALESCE(v.ESTIMATED_NUTRIENTS, 0) AS EstimatedNutrients,
       CAST(CASE WHEN v.ALLOW_NUTRITION_ESTIMATE=1 AND
             (v.CALORIES IS NULL OR v.PROTEIN IS NULL OR v.CARBS IS NULL OR v.FAT IS NULL OR v.FIBER IS NULL
              OR (v.SODIUM IS NULL AND NOT EXISTS (
                  SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(v.WARNINGS_JSON)=1 THEN v.WARNINGS_JSON ELSE N'[]' END)
                  WHERE [type]=1 AND [value]=@uncertainSodium)))
            THEN 1 ELSE 0 END AS bit) AS CanEstimateNutrition,
       d.LEFTOVER_CALORIES AS DeductedCalories, d.LEFTOVER_PROTEIN AS DeductedProtein,
       d.LEFTOVER_CARBS AS DeductedCarbs, d.LEFTOVER_FAT AS DeductedFat,
       d.LEFTOVER_SODIUM AS DeductedSodium, d.LEFTOVER_FIBER AS DeductedFiber,
       d.IS_LEFTOVER AS IsLeftover,
       CASE WHEN @logId IS NOT NULL THEN d.LEFTOVER_BREAKDOWN_JSON END AS LeftoverBreakdownJson,
       CASE WHEN @logId IS NOT NULL THEN CONVERT(varchar(64),HASHBYTES('SHA2_256',d.LEFTOVER_BREAKDOWN_JSON),2) END AS LeftoverBreakdownVersion,
       CASE WHEN @includePhotos = 1 THEN p.PHOTO_BLOB END AS PhotoBase64,
       lp.PHOTO_BLOB AS LeftoverPhotoBase64
FROM dbo.DIET_LOGS d
OUTER APPLY (SELECT TOP (1) p.PHOTO_ID,p.PHOTO_BLOB FROM dbo.MEAL_PHOTOS p
             WHERE p.LOG_ID=d.LOG_ID AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER')
             ORDER BY p.PHOTO_ID DESC) p
OUTER APPLY (SELECT TOP (1) lp.PHOTO_BLOB FROM dbo.MEAL_PHOTOS lp
             WHERE @includePhotos=1 AND lp.LOG_ID=d.LOG_ID AND lp.TIMING_TAG=N'LEFTOVER'
             ORDER BY lp.PHOTO_ID DESC) lp
OUTER APPLY (SELECT TOP (1) a.CALORIES,a.PROTEIN,a.CARBS,a.FAT,a.SODIUM,a.FIBER,
                    a.CONFIDENCE,a.WARNINGS_JSON,a.NEEDS_MANUAL_REVIEW,a.ESTIMATED_NUTRIENTS,a.ALLOW_NUTRITION_ESTIMATE
             FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) v
OUTER APPLY (SELECT
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CALORIES) THEN NULL ELSE SUM(x.CALORIES) END AS CALORIES,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.PROTEIN) THEN NULL ELSE SUM(x.PROTEIN) END AS PROTEIN,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CARBS) THEN NULL ELSE SUM(x.CARBS) END AS CARBS,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FAT) THEN NULL ELSE SUM(x.FAT) END AS FAT,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.SODIUM) THEN NULL ELSE SUM(x.SODIUM) END AS SODIUM,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FIBER) THEN NULL ELSE SUM(x.FIBER) END AS FIBER
             FROM dbo.NUTRITION_PRODUCT_USES x
             WHERE x.LOG_ID=d.LOG_ID AND x.OWNER_USER_ID=d.USER_ID) u
WHERE d.USER_ID=@uid AND d.RECORD_TIME>=@date AND (@nextDate IS NULL OR d.RECORD_TIME<@nextDate)
      AND (@logId IS NULL OR d.LOG_ID=@logId)
ORDER BY d.RECORD_TIME DESC, d.LOG_ID DESC",
                new SqlParameter("@uid", d.UserId),
                new SqlParameter("@date", SqlDbType.Date) { Value = date },
                new SqlParameter("@nextDate", SqlDbType.Date) { Value = date == DateTime.MaxValue.Date ? DBNull.Value : date.AddDays(1) },
                new SqlParameter("@logId", SqlDbType.Int) { Value = (object?)d.LogId ?? DBNull.Value },
                new SqlParameter("@includePhotos", SqlDbType.Bit) { Value = d.IncludePhotos },
                new SqlParameter("@uncertainSodium", MealEstimateNotes.UncertainAnchovySodium));
        }

        public async Task<ResponseModel<object>> SavePhotoAsync(MealPhotoDto d)
        {
            if (!int.TryParse(d.LogId, out var logId)
                || !await OwnsResourceAsync("DIET_LOGS", "LOG_ID", logId))
                return Forbidden();

            using var ms = new MemoryStream();
            await d.Photo.CopyToAsync(ms);
            return await ExecScalarSafe(@"
INSERT INTO dbo.MEAL_PHOTOS (LOG_ID, PHOTO_BLOB) VALUES (@log_id, @p_blob);
SELECT CAST(SCOPE_IDENTITY() AS int);",
                new SqlParameter("@log_id", logId),
                new SqlParameter("@p_blob", SqlDbType.VarBinary) { Value = ms.ToArray() });
        }

        // DIET_LOGS.LOG_ID 為 IDENTITY，UPSERT 邏輯不再合理；改為純 UPDATE 既有日誌。
        public async Task<ResponseModel<object>> SaveMealTypeAsync(MealTypeDto d)
        {
            if (!int.TryParse(d.LogId, out var logId)
                || !await OwnsResourceAsync("DIET_LOGS", "LOG_ID", logId))
                return Forbidden();
            return await ExecSafe(@"UPDATE dbo.DIET_LOGS SET MEAL_TYPE = @t WHERE LOG_ID = @id",
                new SqlParameter("@id", logId), new SqlParameter("@t", d.MealType));
        }

        public async Task<ResponseModel<object>> SaveMealTimeAsync(MealTimeDto d)
        {
            if (!int.TryParse(d.LogId, out var logId)
                || !await OwnsResourceAsync("DIET_LOGS", "LOG_ID", logId))
                return Forbidden();
            return await ExecSafe(@"UPDATE dbo.DIET_LOGS SET RECORD_TIME = @t WHERE LOG_ID = @id",
                new SqlParameter("@id", logId), new SqlParameter("@t", d.RecordTime));
        }

        public async Task<ResponseModel<object>> GetPhotosByLogAsync(PhotoLogQueryDto d)
        {
            if (!await OwnsResourceAsync("DIET_LOGS", "LOG_ID", d.LogId))
                return Forbidden();
            return await QuerySafe(@"
SELECT PHOTO_ID AS PhotoId, LOG_ID AS LogId, TIMING_TAG AS TimingTag,
       PHOTO_BLOB AS PhotoBase64
FROM dbo.MEAL_PHOTOS WHERE LOG_ID = @logId ORDER BY PHOTO_ID",
                new SqlParameter("@logId", d.LogId));
        }

        public async Task<ResponseModel<object>> GetPhotoByIdAsync(PhotoIdQueryDto d)
        {
            if (!await OwnsPhotoAsync(d.PhotoId))
                return Forbidden();
            return await QuerySafe(@"
SELECT p.PHOTO_ID AS PhotoId, p.LOG_ID AS LogId, p.TIMING_TAG AS TimingTag,
       p.PHOTO_BLOB AS PhotoBase64
FROM dbo.MEAL_PHOTOS p WHERE p.PHOTO_ID = @photoId",
                new SqlParameter("@photoId", d.PhotoId));
        }

        // ===== AI =====
        // dbo.RECIPES(RECIPE_ID int IDENTITY PK, TITLE nvarchar NOT NULL, INGREDIENTS nvarchar, INSTRUCTIONS nvarchar, VECTOR_EMBEDDING nvarchar)
        // 原 SQL 寫 FOOD_RECIPES、RECIPES_TITLE — 都不存在；此處改寫 RECIPES.TITLE，並回傳新產生的 RECIPE_ID。
        public Task<ResponseModel<object>> SaveRecipeAsync(RecipeDto d) =>
            ExecScalarSafe(@"INSERT INTO dbo.RECIPES (TITLE) VALUES (@t); SELECT CAST(SCOPE_IDENTITY() AS int);",
                new SqlParameter("@t", d.Title));

        public Task<ResponseModel<object>> SaveIngredientsAsync(IngredientsDto d) =>
            ExecSafe(@"UPDATE dbo.RECIPES SET INGREDIENTS = @i WHERE RECIPE_ID = @id",
                new SqlParameter("@i", d.Ingredients), new SqlParameter("@id", d.RecipeId));

        // dbo.RECIPE_TAGS 新增 PROTEIN/CALORIES/CARBS/FAT 欄位後，直接 UPDATE
        public Task<ResponseModel<object>> SaveNutritionAsync(NutritionDto d) =>
            ExecSafe(@"
UPDATE dbo.RECIPE_TAGS
SET PROTEIN=@protein, CALORIES=@calories, CARBS=@carbs, FAT=@fat
WHERE RECIPE_ID=@recipeId",
                new SqlParameter("@recipeId", d.RecipeId),
                new SqlParameter("@protein", d.Protein),
                new SqlParameter("@calories", d.Calories),
                new SqlParameter("@carbs", d.Carbs),
                new SqlParameter("@fat", d.Fat));

        // dbo.RECIPE_DISHES(DISH_ID int IDENTITY PK, RECIPE_ID int FK→RECIPES, DISH_NAME nvarchar, AMOUNT nvarchar, CREATED_AT datetime)
        public Task<ResponseModel<object>> SaveDishAsync(RecipeDishDto d) =>
            QuerySafe(@"
INSERT INTO dbo.RECIPE_DISHES (RECIPE_ID, DISH_NAME, AMOUNT)
OUTPUT INSERTED.DISH_ID, INSERTED.RECIPE_ID, INSERTED.DISH_NAME, INSERTED.AMOUNT, INSERTED.CREATED_AT
VALUES (@recipeId, @dishName, @amount)",
                new SqlParameter("@recipeId", d.RecipeId),
                new SqlParameter("@dishName", d.DishName),
                new SqlParameter("@amount", (object?)d.Amount ?? DBNull.Value));

        // dbo.RECIPE_DISEASES 不存在；改寫到 RECIPE_TAGS(RECIPE_ID, CAT_ID) 作為 recipe ↔ disease category 關聯。
        // IsRecommended=1 → INSERT；IsRecommended=0 → DELETE。
        public Task<ResponseModel<object>> SaveRecommendAsync(RecommendDto d)
        {
            if (!int.TryParse(d.RecipeId, out var rid) || !int.TryParse(d.DiseaseId, out var did))
                return Task.FromResult(NotSupported($"RecipeId / DiseaseId 必須是 int，收到：{d.RecipeId} / {d.DiseaseId}"));

            return d.IsRecommended == 1
                ? ExecSafe(@"
IF NOT EXISTS (SELECT 1 FROM dbo.RECIPE_TAGS WHERE RECIPE_ID=@rid AND CAT_ID=@did)
INSERT INTO dbo.RECIPE_TAGS (RECIPE_ID, CAT_ID) VALUES (@rid, @did)",
                    new SqlParameter("@rid", rid),
                    new SqlParameter("@did", did))
                : ExecSafe(@"DELETE FROM dbo.RECIPE_TAGS WHERE RECIPE_ID=@rid AND CAT_ID=@did",
                    new SqlParameter("@rid", rid),
                    new SqlParameter("@did", did));
        }

        public async Task<ResponseModel<object>> SaveAdviceAsync(AdviceDto d)
        {
            if (!int.TryParse(d.PhotoId, out var photoId) || !await OwnsPhotoAsync(photoId))
                return Forbidden();
            return await ExecSafe(@"INSERT INTO dbo.VLM_ANALYSIS (PHOTO_ID, REMARK) VALUES (@pid, @a)",
                new SqlParameter("@pid", photoId),
                new SqlParameter("@a", (object?)d.Remark ?? DBNull.Value));
        }

        public async Task<ResponseModel<object>> SaveVlmAnalysisResultAsync(VlmAnalysisResultDto d)
        {
            // VLM_ANALYSIS 部分可寫；RECIPE_DISEASES 不存在，跳過。
            return await ExecSafe(@"INSERT INTO dbo.VLM_ANALYSIS (REMARK) VALUES (@a)",
                new SqlParameter("@a", (object?)d.Remark ?? DBNull.Value));
        }

        // ===== 新增 API =====

        public async Task<PaginatedResponse> GetDietLogHistoryAsync(DietLogHistoryQueryDto d)
        {
            if (!CanAccessUser(d.UserId))
                return new PaginatedResponse { Status = 0, Description = "Forbidden", Error = "Forbidden" };
            var pageNumber = d.PageNumber < 1 ? 1 : d.PageNumber;
            var pageSize = d.PageSize < 1 ? 10 : (d.PageSize > 100 ? 100 : d.PageSize);

            try
            {
                using var conn = new SqlConnection(_conn);
                await conn.OpenAsync();

                // 前端的「飲食歷史日誌」是一天一張卡（日期／總熱量／餐數／營養素），
                // 原本這裡回的是一餐一列、而且用資料表的底線欄位名，
                // 前端 DietLogHistoryDto 既拿不到 Date 也拿不到 TotalCalories，
                // 依日期分組時整批被濾掉，畫面就一片空白。改成在 SQL 直接依日彙總。
                // 分頁單位也跟著從「餐」改成「天」，否則同一天會被切到不同頁。

                // 1. 取得總天數
                using var countCmd = new SqlCommand(@"
SELECT COUNT(DISTINCT CAST(RECORD_TIME AS DATE))
FROM dbo.DIET_LOGS
WHERE USER_ID = @userId
  AND RECORD_TIME >= DATEADD(DAY, -@daysBack, GETDATE())", conn);
                countCmd.Parameters.AddWithValue("@userId", d.UserId);
                countCmd.Parameters.AddWithValue("@daysBack", d.DaysBack);
                var totalCount = (int)(await countCmd.ExecuteScalarAsync())!;

                // 2. 依日彙總後分頁；每餐先去重、取原值減剩食，缺值僅列入已知小計。
                using var cmd = new SqlCommand(@"
;WITH MealValues AS (
    SELECT CONVERT(varchar(10),d.RECORD_TIME,23) AS [Date],d.LOG_ID,p.PHOTO_ID,
      n.Calories,n.Protein,n.Carbs,n.Fat,n.Sodium,n.Fiber
    FROM dbo.DIET_LOGS d
    OUTER APPLY (SELECT TOP(1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p
      WHERE p.LOG_ID=d.LOG_ID AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER') ORDER BY p.PHOTO_ID DESC) p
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
    CROSS APPLY (VALUES(
      CASE WHEN COALESCE(v.CALORIES,u.CALORIES) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_CALORIES IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.CALORIES,u.CALORIES)-COALESCE(d.LEFTOVER_CALORIES,0)<0 THEN 0 ELSE COALESCE(v.CALORIES,u.CALORIES)-COALESCE(d.LEFTOVER_CALORIES,0) END END,
      CASE WHEN COALESCE(v.PROTEIN,u.PROTEIN) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_PROTEIN IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.PROTEIN,u.PROTEIN)-COALESCE(d.LEFTOVER_PROTEIN,0)<0 THEN 0 ELSE COALESCE(v.PROTEIN,u.PROTEIN)-COALESCE(d.LEFTOVER_PROTEIN,0) END END,
      CASE WHEN COALESCE(v.CARBS,u.CARBS) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_CARBS IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.CARBS,u.CARBS)-COALESCE(d.LEFTOVER_CARBS,0)<0 THEN 0 ELSE COALESCE(v.CARBS,u.CARBS)-COALESCE(d.LEFTOVER_CARBS,0) END END,
      CASE WHEN COALESCE(v.FAT,u.FAT) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_FAT IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.FAT,u.FAT)-COALESCE(d.LEFTOVER_FAT,0)<0 THEN 0 ELSE COALESCE(v.FAT,u.FAT)-COALESCE(d.LEFTOVER_FAT,0) END END,
      CASE WHEN COALESCE(v.SODIUM,u.SODIUM) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_SODIUM IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.SODIUM,u.SODIUM)-COALESCE(d.LEFTOVER_SODIUM,0)<0 THEN 0 ELSE COALESCE(v.SODIUM,u.SODIUM)-COALESCE(d.LEFTOVER_SODIUM,0) END END,
      CASE WHEN COALESCE(v.FIBER,u.FIBER) IS NULL OR (d.IS_LEFTOVER=1 AND d.LEFTOVER_FIBER IS NULL) THEN NULL ELSE CASE WHEN COALESCE(v.FIBER,u.FIBER)-COALESCE(d.LEFTOVER_FIBER,0)<0 THEN 0 ELSE COALESCE(v.FIBER,u.FIBER)-COALESCE(d.LEFTOVER_FIBER,0) END END
    )) n(Calories,Protein,Carbs,Fat,Sodium,Fiber)
    WHERE d.USER_ID=@userId AND d.RECORD_TIME>=DATEADD(DAY,-@daysBack,GETDATE())
), DayValues AS (
    SELECT [Date],COUNT(*) MealCount,COUNT(PHOTO_ID) PhotoCount,
      CASE WHEN COUNT(Calories)=0 THEN NULL ELSE SUM(Calories) END TotalCalories,
      CASE WHEN COUNT(Protein)=0 THEN NULL ELSE SUM(Protein) END TotalProtein,
      CASE WHEN COUNT(Carbs)=0 THEN NULL ELSE SUM(Carbs) END TotalCarbs,
      CASE WHEN COUNT(Fat)=0 THEN NULL ELSE SUM(Fat) END TotalFat,
      CASE WHEN COUNT(Sodium)=0 THEN NULL ELSE SUM(Sodium) END TotalSodium,
      CASE WHEN COUNT(Fiber)=0 THEN NULL ELSE SUM(Fiber) END TotalFiber,
      COUNT(Calories) CaloriesKnownCount,COUNT(Protein) ProteinKnownCount,COUNT(Carbs) CarbsKnownCount,
      COUNT(Fat) FatKnownCount,COUNT(Sodium) SodiumKnownCount,COUNT(Fiber) FiberKnownCount
    FROM MealValues GROUP BY [Date]
), Numbered AS (
    SELECT *,ROW_NUMBER() OVER(ORDER BY [Date] DESC) RowNum FROM DayValues
)
SELECT [Date],MealCount,PhotoCount,TotalCalories,TotalProtein,TotalCarbs,TotalFat,TotalSodium,TotalFiber,
 CaloriesKnownCount,ProteinKnownCount,CarbsKnownCount,FatKnownCount,SodiumKnownCount,FiberKnownCount,
 CAST(CASE WHEN MealCount>0 AND CaloriesKnownCount=MealCount AND ProteinKnownCount=MealCount
  AND CarbsKnownCount=MealCount AND FatKnownCount=MealCount AND SodiumKnownCount=MealCount
  AND FiberKnownCount=MealCount THEN 1 ELSE 0 END AS bit) NutritionComplete
FROM Numbered WHERE RowNum BETWEEN (@pageNumber-1)*@pageSize+1 AND @pageNumber*@pageSize
ORDER BY [Date] DESC", conn);
                cmd.Parameters.AddWithValue("@userId", d.UserId);
                cmd.Parameters.AddWithValue("@daysBack", d.DaysBack);
                cmd.Parameters.AddWithValue("@pageNumber", pageNumber);
                cmd.Parameters.AddWithValue("@pageSize", pageSize);

                var list = new List<object>();
                using var reader = await cmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    var row = new Dictionary<string, object?>();
                    for (int i = 0; i < reader.FieldCount; i++)
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    list.Add(row);
                }

                return new PaginatedResponse
                {
                    Status = 1,
                    Description = "Success",
                    Results = list,
                    Pagination = new PaginationInfo
                    {
                        PageNumber = pageNumber,
                        PageSize = pageSize,
                        TotalCount = totalCount,
                        TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
                    }
                };
            }
            catch (Exception ex)
            {
                _ = ex;
                return new PaginatedResponse
                {
                    Status = 0, Description = "飲食歷史摘要暫時無法取得", Error = "history_unavailable"
                };
            }
        }

        private async Task<(DailyNutritionSummary Summary, IReadOnlyList<string> MealTypes)> BuildDailySummaryAsync(
            int userId, DateTime targetDate)
        {
            await using var connection = new SqlConnection(_conn);
            await connection.OpenAsync();
            var meals = new List<DailyNutritionMeal>();
            var mealTypes = new List<string>();
            await using (var command = new SqlCommand(@"
SELECT d.MEAL_TYPE,d.IS_LEFTOVER,
       COALESCE(v.CALORIES,u.CALORIES),COALESCE(v.PROTEIN,u.PROTEIN),
       COALESCE(v.CARBS,u.CARBS),COALESCE(v.FAT,u.FAT),
       COALESCE(v.SODIUM,u.SODIUM),COALESCE(v.FIBER,u.FIBER),
       d.LEFTOVER_CALORIES,d.LEFTOVER_PROTEIN,d.LEFTOVER_CARBS,d.LEFTOVER_FAT,
       d.LEFTOVER_SODIUM,d.LEFTOVER_FIBER
FROM dbo.DIET_LOGS d
OUTER APPLY (SELECT TOP(1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p
             WHERE p.LOG_ID=d.LOG_ID AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER')
             ORDER BY p.PHOTO_ID DESC) p
OUTER APPLY (SELECT TOP(1) a.CALORIES,a.PROTEIN,a.CARBS,a.FAT,a.SODIUM,a.FIBER
             FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) v
OUTER APPLY (SELECT
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CALORIES) THEN NULL ELSE SUM(x.CALORIES) END CALORIES,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.PROTEIN) THEN NULL ELSE SUM(x.PROTEIN) END PROTEIN,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CARBS) THEN NULL ELSE SUM(x.CARBS) END CARBS,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FAT) THEN NULL ELSE SUM(x.FAT) END FAT,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.SODIUM) THEN NULL ELSE SUM(x.SODIUM) END SODIUM,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FIBER) THEN NULL ELSE SUM(x.FIBER) END FIBER
             FROM dbo.NUTRITION_PRODUCT_USES x
             WHERE x.LOG_ID=d.LOG_ID AND x.OWNER_USER_ID=d.USER_ID) u
WHERE d.USER_ID=@userId AND CAST(d.RECORD_TIME AS date)=CAST(@targetDate AS date)
ORDER BY d.RECORD_TIME,d.LOG_ID", connection))
            {
                command.Parameters.AddWithValue("@userId", userId);
                command.Parameters.AddWithValue("@targetDate", targetDate);
                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    decimal? Value(int index) => reader.IsDBNull(index) ? null : reader.GetDecimal(index);
                    var mealType = reader.IsDBNull(0) ? null : reader.GetString(0);
                    meals.Add(new DailyNutritionMeal(
                        new(Value(2),Value(3),Value(4),Value(5),Value(6),Value(7)),
                        new(Value(8),Value(9),Value(10),Value(11),Value(12),Value(13)),
                        reader.GetBoolean(1), mealType));
                    if (!string.IsNullOrWhiteSpace(mealType)) mealTypes.Add(mealType);
                }
            }

            DailyNutritionValues? targets = null;
            await using (var target = new SqlCommand(@"
SELECT CALORIES,PROTEIN,CARBS,FAT,SODIUM,FIBER FROM dbo.NUTRITION_TARGETS WHERE USER_ID=@userId", connection))
            {
                target.Parameters.AddWithValue("@userId", userId);
                await using var reader = await target.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    decimal? Value(int index) => reader.IsDBNull(index) ? null : reader.GetDecimal(index);
                    targets = new(Value(0),Value(1),Value(2),Value(3),Value(4),Value(5));
                }
            }
            return (DailyNutritionSummaryPolicy.Summarize(targetDate, meals, targets), mealTypes);
        }

        public async Task<ResponseModel<object>> GetDailyFeedbackAsync(DailyFeedbackQueryDto d)
        {
            if (!CanAccessUser(d.UserId)) return Forbidden();
            try
            {
                var built = await BuildDailySummaryAsync(d.UserId, d.TargetDate);
                var mealAdvices = built.MealTypes.Distinct(StringComparer.Ordinal)
                    .ToDictionary(value => value,
                        _ => "已納入當日淨攝取摘要；缺少的營養資料不會補成 0。",
                        StringComparer.Ordinal);

                return new ResponseModel<object>
                {
                    Status = ResponseStatus.Success,
                    Description = "Success",
                    Results = new List<object> { new { DailyAdvice = built.Summary.ShortAdvice, MealAdvices = mealAdvices } }
                };
            }
            catch (Exception ex)
            {
                _ = ex;
                return new ResponseModel<object> { Status = ResponseStatus.Failed, Description = "當日營養摘要暫時無法取得" };
            }
        }

        public Task<ResponseModel<object>> EnsureUserExistsAsync(EnsureUserDto d) =>
            QuerySafe(@"
IF NOT EXISTS (SELECT 1 FROM dbo.USERS WHERE USERNAME = @employeeId)
    INSERT INTO dbo.USERS (USERNAME, CREATED_AT) VALUES (@employeeId, GETDATE());
SELECT USER_ID AS UserId, USERNAME AS UserName, CREATED_AT AS CreatedAt
FROM dbo.USERS WHERE USERNAME = @employeeId",
                new SqlParameter("@employeeId", d.EmployeeId));

        public async Task<ResponseModel<object>> DeleteDietLogAsync(DeleteDietLogDto d)
        {
            return await TransactionSafe(async (conn, trn) =>
            {
                using var ownerCommand = new SqlCommand(@"
SELECT COUNT(1)
FROM dbo.DIET_LOGS WITH (UPDLOCK, HOLDLOCK)
WHERE LOG_ID = @logId
  AND (@isAdmin = 1 OR USER_ID = @userId)", conn, trn);
                ownerCommand.Parameters.Add(new SqlParameter("@logId", d.LogId));
                ownerCommand.Parameters.Add(new SqlParameter("@isAdmin", _current.IsAdmin));
                ownerCommand.Parameters.Add(new SqlParameter("@userId", (object?)_current.UserId ?? DBNull.Value));
                if (Convert.ToInt32(await ownerCommand.ExecuteScalarAsync()) != 1)
                    return Forbidden();

                using var cmdUses = new SqlCommand(
                    "DELETE FROM dbo.NUTRITION_PRODUCT_USES WHERE LOG_ID = @logId", conn, trn);
                cmdUses.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await cmdUses.ExecuteNonQueryAsync();

                using var cmdVlm = new SqlCommand(@"
DELETE FROM dbo.VLM_ANALYSIS
WHERE PHOTO_ID IN (SELECT PHOTO_ID FROM dbo.MEAL_PHOTOS WHERE LOG_ID = @logId)", conn, trn);
                cmdVlm.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await cmdVlm.ExecuteNonQueryAsync();

                using var cmdPhotos = new SqlCommand("DELETE FROM dbo.MEAL_PHOTOS WHERE LOG_ID = @logId", conn, trn);
                cmdPhotos.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await cmdPhotos.ExecuteNonQueryAsync();

                using var cmdLog = new SqlCommand("DELETE FROM dbo.DIET_LOGS WHERE LOG_ID = @logId", conn, trn);
                cmdLog.Parameters.Add(new SqlParameter("@logId", d.LogId));
                int rows = await cmdLog.ExecuteNonQueryAsync();

                return new ResponseModel<object>
                {
                    Status = ResponseStatus.Success,
                    Description = "刪除成功",
                    Results = new List<object> { new { affectedRows = rows } }
                };
            });
        }

        // 用 COALESCE 做部分更新：前端的編輯畫面只送餐別／餐名／食材，
        // 直接覆寫會把沒送的 PORTION 與 NOTES 寫成 NULL，等於使用者改個餐名就弄丟備註。
        public async Task<ResponseModel<object>> UpdateDietLogAsync(UpdateDietLogDto d)
        {
            if (!await OwnsResourceAsync("DIET_LOGS", "LOG_ID", d.LogId))
                return Forbidden();
            var nutrition = d.Nutrition;
            if (nutrition is not null && new[] { nutrition.Calories, nutrition.Protein, nutrition.Carbs,
                    nutrition.Fat, nutrition.Sodium, nutrition.Fiber }.Any(value => value is < 0 or > 99999))
                return NotSupported("請輸入有效的非負營養值");

            static SqlParameter Nutrient(string name, decimal? value) =>
                new(name, SqlDbType.Decimal) { Precision = 8, Scale = 2, Value = (object?)value ?? DBNull.Value };

            return await ExecSafe(@"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @identityChanged bit, @analysis int, @mealWarnings nvarchar(max);
SELECT @identityChanged=CASE WHEN
    (@mealName IS NOT NULL AND @mealName<>ISNULL(MEAL_NAME,N'')) OR
    (@ingredients IS NOT NULL AND @ingredients<>ISNULL(INGREDIENTS,N'')) THEN 1 ELSE 0 END
FROM dbo.DIET_LOGS WITH (UPDLOCK,HOLDLOCK) WHERE LOG_ID=@logId;
IF @editNutrition=1 OR @identityChanged=1
BEGIN
  SELECT TOP (1) @analysis=a.ANALYSIS_ID, @mealWarnings=a.WARNINGS_JSON
  FROM dbo.DIET_LOGS d WITH (UPDLOCK,HOLDLOCK)
  JOIN dbo.MEAL_PHOTOS p ON p.LOG_ID=d.LOG_ID
  JOIN dbo.VLM_ANALYSIS a ON a.PHOTO_ID=p.PHOTO_ID
  WHERE d.LOG_ID=@logId AND (d.IS_LEFTOVER=0 OR d.IS_LEFTOVER IS NULL) AND d.LEFTOVER_WEIGHT IS NULL
    AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER')
  ORDER BY p.PHOTO_ID DESC,a.ANALYSIS_ID DESC;
  IF @editNutrition=1
  BEGIN
    IF @analysis IS NULL THROW 51015, N'餐點已有剩食或沒有原餐分析', 1;
    UPDATE dbo.VLM_ANALYSIS
    SET CALORIES=@calories, PROTEIN=@protein, CARBS=@carbs, FAT=@fat, SODIUM=@sodium, FIBER=@fiber,
        ESTIMATED_NUTRIENTS=ESTIMATED_NUTRIENTS &
            ((CASE WHEN CALORIES=@calories THEN 1 ELSE 0 END) |
             (CASE WHEN PROTEIN=@protein THEN 2 ELSE 0 END) |
             (CASE WHEN CARBS=@carbs THEN 4 ELSE 0 END) |
             (CASE WHEN FAT=@fat THEN 8 ELSE 0 END) |
             (CASE WHEN SODIUM=@sodium THEN 16 ELSE 0 END) |
             (CASE WHEN FIBER=@fiber THEN 32 ELSE 0 END)),
        ALLOW_NUTRITION_ESTIMATE=CASE WHEN
          (CALORIES IS NOT NULL AND @calories IS NULL) OR (PROTEIN IS NOT NULL AND @protein IS NULL) OR
          (CARBS IS NOT NULL AND @carbs IS NULL) OR (FAT IS NOT NULL AND @fat IS NULL) OR
          (SODIUM IS NOT NULL AND @sodium IS NULL) OR (FIBER IS NOT NULL AND @fiber IS NULL)
          THEN 0 ELSE ALLOW_NUTRITION_ESTIMATE END
    WHERE ANALYSIS_ID=@analysis;
  END
  IF @identityChanged=1
  BEGIN
    IF ISJSON(@mealWarnings)=1 AND LEFT(LTRIM(@mealWarnings),1)=N'['
    BEGIN
      SELECT @mealWarnings=N'[' + COALESCE(STRING_AGG(CONVERT(nvarchar(max),N'""'+STRING_ESCAPE([value],'json')+N'""'),N',')
             WITHIN GROUP (ORDER BY [key]),N'') + N']'
      FROM OPENJSON(@mealWarnings)
      WHERE [type]=1 AND [value] NOT IN (@uncertainSodium,@pancakeScope);
    END
    UPDATE dbo.VLM_ANALYSIS
    SET CALORIES=CASE WHEN (ESTIMATED_NUTRIENTS & 1)=0 THEN CALORIES END,
        PROTEIN= CASE WHEN (ESTIMATED_NUTRIENTS & 2)=0 THEN PROTEIN END,
        CARBS=   CASE WHEN (ESTIMATED_NUTRIENTS & 4)=0 THEN CARBS END,
        FAT=     CASE WHEN (ESTIMATED_NUTRIENTS & 8)=0 THEN FAT END,
        SODIUM=  CASE WHEN (ESTIMATED_NUTRIENTS & 16)=0 THEN SODIUM END,
        FIBER=   CASE WHEN (ESTIMATED_NUTRIENTS & 32)=0 THEN FIBER END,
        WARNINGS_JSON=@mealWarnings,
        ESTIMATED_NUTRIENTS=0
    WHERE ANALYSIS_ID=@analysis;
  END
END;
UPDATE dbo.DIET_LOGS
SET MEAL_TYPE   = COALESCE(@mealType,    MEAL_TYPE),
    MEAL_NAME   = COALESCE(@mealName,    MEAL_NAME),
    INGREDIENTS = COALESCE(@ingredients, INGREDIENTS),
    PORTION     = COALESCE(@portion,     PORTION),
    NOTES       = COALESCE(@notes,       NOTES)
WHERE LOG_ID = @logId;
COMMIT TRANSACTION;",
                new SqlParameter("@logId", d.LogId),
                new SqlParameter("@mealType", (object?)d.MealType ?? DBNull.Value),
                new SqlParameter("@mealName", (object?)d.MealName ?? DBNull.Value),
                new SqlParameter("@ingredients", (object?)d.Ingredients ?? DBNull.Value),
                new SqlParameter("@portion", (object?)d.Portion ?? DBNull.Value),
                new SqlParameter("@notes", (object?)d.Notes ?? DBNull.Value),
                new SqlParameter("@uncertainSodium", MealEstimateNotes.UncertainAnchovySodium),
                new SqlParameter("@pancakeScope", MealEstimateNotes.PancakeWithoutDrink),
                new SqlParameter("@editNutrition", nutrition is not null),
                Nutrient("@calories", nutrition?.Calories), Nutrient("@protein", nutrition?.Protein),
                Nutrient("@carbs", nutrition?.Carbs), Nutrient("@fat", nutrition?.Fat),
                Nutrient("@sodium", nutrition?.Sodium), Nutrient("@fiber", nutrition?.Fiber));
        }


        public Task<ResponseModel<object>> GetMealNutritionInputAsync(int logId) =>
            QuerySafe(@"
SELECT a.ANALYSIS_ID AS AnalysisId, d.MEAL_NAME AS MealName, d.INGREDIENTS AS Ingredients, d.FOOD_WEIGHT AS FoodWeight,
       missing.IsSodiumUncertain
FROM dbo.DIET_LOGS d
CROSS APPLY (SELECT TOP (1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p
             WHERE p.LOG_ID=d.LOG_ID AND ISNULL(p.TIMING_TAG,N'')<>N'LEFTOVER' ORDER BY p.PHOTO_ID DESC) p
CROSS APPLY (SELECT TOP (1) * FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) a
CROSS APPLY (SELECT CAST(CASE WHEN a.SODIUM IS NULL AND EXISTS (
    SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(a.WARNINGS_JSON)=1 THEN a.WARNINGS_JSON ELSE N'[]' END)
    WHERE [type]=1 AND [value]=@uncertainSodium) THEN 1 ELSE 0 END AS bit) AS IsSodiumUncertain) missing
WHERE d.LOG_ID=@logId AND d.USER_ID=@userId AND a.ALLOW_NUTRITION_ESTIMATE=1 AND
      (a.CALORIES IS NULL OR a.PROTEIN IS NULL OR a.CARBS IS NULL OR a.FAT IS NULL OR a.FIBER IS NULL
       OR (a.SODIUM IS NULL AND missing.IsSodiumUncertain=0))",
                new SqlParameter("@logId", logId), new SqlParameter("@userId", (object?)_current.UserId ?? DBNull.Value),
                new SqlParameter("@uncertainSodium", MealEstimateNotes.UncertainAnchovySodium));

        public async Task<ResponseModel<object>> FillMealNutritionEstimateAsync(FillMealNutritionEstimateDto request)
        {
            if (!_current.UserId.HasValue || request.LogId <= 0 || request.AnalysisId <= 0 ||
                request.EstimatedWeight is <= 0 or > 3000 ||
                request.NutritionNote?.Length > MealSaveInputPolicy.MaxWarningLength ||
                !MealSaveInputPolicy.NutritionIsValid(request.Calories, request.Protein, request.Carbs, request.Fat, request.Sodium, request.Fiber))
                return NotSupported("估算資料無效");

            return await TransactionSafe(async (connection, transaction) =>
            {
                using var command = new SqlCommand(@"
DECLARE @candidate int, @lc decimal(10,2), @lp decimal(10,2), @lr decimal(10,2),
        @lf decimal(10,2), @ls decimal(10,2), @li decimal(10,2);
SELECT @candidate=a.ANALYSIS_ID, @lc=d.LEFTOVER_CALORIES, @lp=d.LEFTOVER_PROTEIN, @lr=d.LEFTOVER_CARBS,
       @lf=d.LEFTOVER_FAT, @ls=d.LEFTOVER_SODIUM, @li=d.LEFTOVER_FIBER
FROM dbo.DIET_LOGS d WITH (UPDLOCK,HOLDLOCK)
CROSS APPLY (SELECT TOP (1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p
             WHERE p.LOG_ID=d.LOG_ID AND ISNULL(p.TIMING_TAG,N'')<>N'LEFTOVER' ORDER BY p.PHOTO_ID DESC) p
CROSS APPLY (SELECT TOP (1) a.ANALYSIS_ID FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) a
WHERE d.LOG_ID=@logId AND d.USER_ID=@userId
  AND ISNULL(d.MEAL_NAME,N'')=ISNULL(@name,N'') AND ISNULL(d.INGREDIENTS,N'')=ISNULL(@ingredients,N'')
  AND (d.FOOD_WEIGHT=@original OR (d.FOOD_WEIGHT IS NULL AND @original IS NULL));

UPDATE dbo.VLM_ANALYSIS SET
  ESTIMATED_NUTRIENTS = ESTIMATED_NUTRIENTS |
    (CASE WHEN CALORIES IS NULL AND @energy>=COALESCE(@lc,0) THEN 1 ELSE 0 END) |
    (CASE WHEN PROTEIN  IS NULL AND @protein>=COALESCE(@lp,0) THEN 2 ELSE 0 END) |
    (CASE WHEN CARBS    IS NULL AND @carbs>=COALESCE(@lr,0) THEN 4 ELSE 0 END) |
    (CASE WHEN FAT      IS NULL AND @fat>=COALESCE(@lf,0) THEN 8 ELSE 0 END) |
    (CASE WHEN SODIUM   IS NULL AND @sodium>=COALESCE(@ls,0) THEN 16 ELSE 0 END) |
    (CASE WHEN FIBER    IS NULL AND @fiber>=COALESCE(@li,0) THEN 32 ELSE 0 END),
  CALORIES=COALESCE(CALORIES,CASE WHEN @energy>=COALESCE(@lc,0) THEN @energy END),
  PROTEIN=COALESCE(PROTEIN,CASE WHEN @protein>=COALESCE(@lp,0) THEN @protein END),
  CARBS=COALESCE(CARBS,CASE WHEN @carbs>=COALESCE(@lr,0) THEN @carbs END),
  FAT=COALESCE(FAT,CASE WHEN @fat>=COALESCE(@lf,0) THEN @fat END),
  SODIUM=COALESCE(SODIUM,CASE WHEN @sodium>=COALESCE(@ls,0) THEN @sodium END),
  FIBER=COALESCE(FIBER,CASE WHEN @fiber>=COALESCE(@li,0) THEN @fiber END),
  WARNINGS_JSON=CASE WHEN @note IS NULL OR EXISTS (
    SELECT 1 FROM OPENJSON(CASE WHEN ISJSON(WARNINGS_JSON)=1 THEN WARNINGS_JSON ELSE N'[]' END)
    WHERE [type]=1 AND [value]=@note) THEN WARNINGS_JSON
    ELSE JSON_MODIFY(CASE WHEN ISJSON(WARNINGS_JSON)=1 AND LEFT(LTRIM(WARNINGS_JSON),1)=N'['
      THEN WARNINGS_JSON ELSE N'[]' END, 'append $', @note) END
WHERE ANALYSIS_ID=@analysisId AND ANALYSIS_ID=@candidate AND ALLOW_NUTRITION_ESTIMATE=1 AND
     ((CALORIES IS NULL AND @energy>=COALESCE(@lc,0)) OR (PROTEIN IS NULL AND @protein>=COALESCE(@lp,0))
      OR (CARBS IS NULL AND @carbs>=COALESCE(@lr,0)) OR (FAT IS NULL AND @fat>=COALESCE(@lf,0))
      OR (SODIUM IS NULL AND @sodium>=COALESCE(@ls,0)) OR (FIBER IS NULL AND @fiber>=COALESCE(@li,0)));
DECLARE @updated bit = CASE WHEN @@ROWCOUNT>0 THEN 1 ELSE 0 END;
IF @updated=1 AND @estimatedWeight IS NOT NULL
    UPDATE dbo.DIET_LOGS SET FOOD_WEIGHT=@estimatedWeight
    WHERE LOG_ID=@logId AND FOOD_WEIGHT IS NULL AND (LEFTOVER_WEIGHT IS NULL OR LEFTOVER_WEIGHT<=@estimatedWeight);
SELECT @updated;", connection, transaction);
                command.Parameters.AddWithValue("@logId", request.LogId);
                command.Parameters.AddWithValue("@userId", _current.UserId.Value);
                command.Parameters.AddWithValue("@analysisId", request.AnalysisId);
                command.Parameters.AddWithValue("@name", (object?)request.MealName ?? DBNull.Value);
                command.Parameters.AddWithValue("@ingredients", (object?)request.Ingredients ?? DBNull.Value);
                command.Parameters.Add(new SqlParameter("@note", SqlDbType.NVarChar, MealSaveInputPolicy.MaxWarningLength)
                { Value = (object?)request.NutritionNote ?? DBNull.Value });

                static SqlParameter Value(string name, decimal? value) =>
                    new(name, SqlDbType.Decimal) { Precision = 10, Scale = 2, Value = (object?)value ?? DBNull.Value };

                command.Parameters.AddRange(new[]
                {
                    Value("@original", request.OriginalWeight), Value("@estimatedWeight", request.EstimatedWeight),
                    Value("@energy", request.Calories), Value("@protein", request.Protein), Value("@carbs", request.Carbs),
                    Value("@fat", request.Fat), Value("@sodium", request.Sodium), Value("@fiber", request.Fiber)
                });
                var updated = (bool)(await command.ExecuteScalarAsync())!;
                return new ResponseModel<object> { Status = ResponseStatus.Success, Results = new List<object> { new { Updated = updated } } };
            });
        }

        public async Task<ResponseModel<object>> ApplyLeftoverAsync(ApplyLeftoverDto d)
        {
            var breakdown = LeftoverBreakdown.Read(d.BreakdownJson);
            if (d.BreakdownJson is not null && breakdown is null)
                return NotSupported("剩食食材明細格式無效");
            byte[]? photoBytes = null;
            if (d.Photo is not null)
            {
                if (d.Photo.Length is <= 0 or > MealSaveInputPolicy.MaxImageBytes)
                    return NotSupported("剩食圖片無效或超過 12 MB");
                using var stream = new MemoryStream();
                await d.Photo.CopyToAsync(stream);
                photoBytes = stream.ToArray();
                if (!MealSaveInputPolicy.IsSupportedImage(photoBytes))
                    return NotSupported("剩食圖片內容格式無效");
            }

            return await TransactionSafe(async (conn, trn) =>
            {
                LeftoverAmounts original;
                LeftoverAmounts existingDeduction;
                int? ownerId;
                DateTime? recordDate;
                bool wasLeftover;
                int photoId;
                byte[]? existingPhotoHash;
                string? existingBreakdown;
                string? existingVersion;
                using (var read = new SqlCommand(@"
SELECT d.FOOD_WEIGHT,
       COALESCE(v.CALORIES,u.CALORIES), COALESCE(v.PROTEIN,u.PROTEIN),
       COALESCE(v.CARBS,u.CARBS), COALESCE(v.FAT,u.FAT),
       COALESCE(v.SODIUM,u.SODIUM), COALESCE(v.FIBER,u.FIBER),
       d.LEFTOVER_BREAKDOWN_JSON, CONVERT(varchar(64),HASHBYTES('SHA2_256',d.LEFTOVER_BREAKDOWN_JSON),2),
       d.USER_ID, d.RECORD_TIME, d.IS_LEFTOVER,
       d.LEFTOVER_WEIGHT, d.LEFTOVER_CALORIES, d.LEFTOVER_PROTEIN, d.LEFTOVER_CARBS,
       d.LEFTOVER_FAT, d.LEFTOVER_SODIUM, d.LEFTOVER_FIBER, lp.PHOTO_ID, lp.ImageHash
FROM dbo.DIET_LOGS d WITH (UPDLOCK,HOLDLOCK)
OUTER APPLY (SELECT TOP (1) p.PHOTO_ID FROM dbo.MEAL_PHOTOS p
             WHERE p.LOG_ID=d.LOG_ID AND (p.TIMING_TAG IS NULL OR p.TIMING_TAG<>N'LEFTOVER')
             ORDER BY p.PHOTO_ID DESC) p
OUTER APPLY (SELECT TOP (1) a.CALORIES,a.PROTEIN,a.CARBS,a.FAT,a.SODIUM,a.FIBER
             FROM dbo.VLM_ANALYSIS a WHERE a.PHOTO_ID=p.PHOTO_ID ORDER BY a.ANALYSIS_ID DESC) v
OUTER APPLY (SELECT
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CALORIES) THEN NULL ELSE SUM(x.CALORIES) END AS CALORIES,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.PROTEIN) THEN NULL ELSE SUM(x.PROTEIN) END AS PROTEIN,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.CARBS) THEN NULL ELSE SUM(x.CARBS) END AS CARBS,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FAT) THEN NULL ELSE SUM(x.FAT) END AS FAT,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.SODIUM) THEN NULL ELSE SUM(x.SODIUM) END AS SODIUM,
                    CASE WHEN COUNT(*)=0 OR COUNT(*)<>COUNT(x.FIBER) THEN NULL ELSE SUM(x.FIBER) END AS FIBER
             FROM dbo.NUTRITION_PRODUCT_USES x
             WHERE x.LOG_ID=d.LOG_ID AND x.OWNER_USER_ID=d.USER_ID) u
OUTER APPLY (SELECT TOP (1) p.PHOTO_ID,
                    CASE WHEN @comparePhoto=1 THEN HASHBYTES('SHA2_256', p.PHOTO_BLOB) END AS ImageHash
             FROM dbo.MEAL_PHOTOS p WHERE p.LOG_ID=d.LOG_ID AND p.TIMING_TAG=N'LEFTOVER'
             ORDER BY p.PHOTO_ID DESC) lp
WHERE d.LOG_ID=@logId AND (@isAdmin=1 OR d.USER_ID=@userId)", conn, trn))
                {
                    read.Parameters.Add(new SqlParameter("@logId", d.LogId));
                    read.Parameters.Add(new SqlParameter("@isAdmin", _current.IsAdmin));
                    read.Parameters.Add(new SqlParameter("@userId", (object?)_current.UserId ?? DBNull.Value));
                    read.Parameters.Add(new SqlParameter("@comparePhoto", photoBytes is not null));
                    using var reader = await read.ExecuteReaderAsync();
                    if (!await reader.ReadAsync()) return Forbidden();
                    decimal? Value(int ordinal) => reader.IsDBNull(ordinal) ? null : reader.GetDecimal(ordinal);
                    original = new(Value(0), Value(1), Value(2), Value(3), Value(4), Value(5), Value(6));
                    existingBreakdown = reader.IsDBNull(7) ? null : reader.GetString(7);
                    existingVersion = reader.IsDBNull(8) ? null : reader.GetString(8);
                    ownerId = reader.IsDBNull(9) ? null : reader.GetInt32(9);
                    recordDate = reader.IsDBNull(10) ? null : reader.GetDateTime(10).Date;
                    wasLeftover = !reader.IsDBNull(11) && reader.GetBoolean(11);
                    existingDeduction = new(Value(12), Value(13), Value(14), Value(15), Value(16), Value(17), Value(18));
                    photoId = reader.IsDBNull(19) ? -1 : reader.GetInt32(19);
                    existingPhotoHash = reader.IsDBNull(20) ? null : reader.GetFieldValue<byte[]>(20);
                }

                var savedBreakdown = LeftoverBreakdown.Read(existingBreakdown);
                var deduction = new LeftoverAmounts(d.LeftoverWeight, d.Calories, d.Protein, d.Carbs, d.Fat, d.Sodium, d.Fiber);
                if (breakdown is not null)
                {
                    if (photoBytes is null)
                    {
                        if (savedBreakdown is null || !breakdown.HasSameBasis(savedBreakdown))
                            return NotSupported("剩食明細已變更，請重新開啟餐點後再儲存");
                        breakdown = breakdown with { Note = savedBreakdown.Note };
                    }
                    if (!breakdown.BasisMatches(original))
                        return NotSupported("原餐的重量或營養已變更，請重新比對餐後照片");
                    deduction = breakdown.Totals(original);
                }
                if (!LeftoverIntegrityPolicy.ValuesAreNonNegative(deduction.Weight, deduction.Calories, deduction.Protein,
                        deduction.Carbs, deduction.Fat, deduction.Sodium, deduction.Fiber))
                    return NotSupported("剩食重量與營養值必須為非負數");
                if (breakdown is null && !LeftoverIntegrityPolicy.HasMeaningfulInput(photoBytes is not null, deduction.Weight,
                        deduction.Calories, deduction.Protein, deduction.Carbs, deduction.Fat, deduction.Sodium, deduction.Fiber))
                    return NotSupported("剩食記錄至少需要照片、重量或一項營養值");
                if (deduction != deduction.CapAt(original))
                    return NotSupported("剩食重量或營養值不得超過原餐已知值");

                var replacePhoto = photoBytes is not null &&
                    (existingPhotoHash is null || !SHA256.HashData(photoBytes).AsSpan().SequenceEqual(existingPhotoHash));
                deduction = deduction.Scale(1m);
                var unchanged = wasLeftover && !replacePhoto && deduction == existingDeduction &&
                    (breakdown is null ? existingBreakdown is null : savedBreakdown is not null && breakdown.HasSameDetails(savedBreakdown));
                if (unchanged)
                    return LeftoverChange(d.LogId, ownerId, recordDate, photoId, changed: false);
                if (breakdown is not null && photoBytes is null &&
                    !string.Equals(d.ExpectedBreakdownVersion, existingVersion, StringComparison.Ordinal))
                    return NotSupported("剩食明細已變更，請重新開啟餐點後再儲存");

                using var cmdUpdate = new SqlCommand(@"
UPDATE dbo.DIET_LOGS
SET IS_LEFTOVER = 1,
    LEFTOVER_CALORIES = @calories, LEFTOVER_PROTEIN = @protein,
    LEFTOVER_CARBS = @carbs, LEFTOVER_FAT = @fat,
    LEFTOVER_SODIUM = @sodium, LEFTOVER_FIBER = @fiber,
    LEFTOVER_WEIGHT = @leftoverWeight, LEFTOVER_BREAKDOWN_JSON = @breakdown
WHERE LOG_ID = @logId", conn, trn);
                cmdUpdate.Parameters.Add(new SqlParameter("@logId", d.LogId));
                cmdUpdate.Parameters.Add(new SqlParameter("@calories", (object?)deduction.Calories ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@protein", (object?)deduction.Protein ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@carbs", (object?)deduction.Carbs ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@fat", (object?)deduction.Fat ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@sodium", (object?)deduction.Sodium ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@fiber", (object?)deduction.Fiber ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@leftoverWeight", (object?)deduction.Weight ?? DBNull.Value));
                cmdUpdate.Parameters.Add(new SqlParameter("@breakdown", SqlDbType.NVarChar, -1)
                    { Value = (object?)breakdown?.ToJson() ?? DBNull.Value });
                await cmdUpdate.ExecuteNonQueryAsync();

                if (replacePhoto)
                {
                    using var cmdDeleteAnalysis = new SqlCommand(@"
DELETE FROM dbo.VLM_ANALYSIS WHERE PHOTO_ID IN
 (SELECT PHOTO_ID FROM dbo.MEAL_PHOTOS WHERE LOG_ID=@logId AND TIMING_TAG=N'LEFTOVER')", conn, trn);
                    cmdDeleteAnalysis.Parameters.Add(new SqlParameter("@logId", d.LogId));
                    await cmdDeleteAnalysis.ExecuteNonQueryAsync();
                    using var cmdDeletePhotos = new SqlCommand(
                        "DELETE FROM dbo.MEAL_PHOTOS WHERE LOG_ID=@logId AND TIMING_TAG=N'LEFTOVER'", conn, trn);
                    cmdDeletePhotos.Parameters.Add(new SqlParameter("@logId", d.LogId));
                    await cmdDeletePhotos.ExecuteNonQueryAsync();
                    using var cmdPhoto = new SqlCommand(@"
INSERT INTO dbo.MEAL_PHOTOS (LOG_ID, PHOTO_BLOB, TIMING_TAG) VALUES (@logId, @blob, 'LEFTOVER');
SELECT CAST(SCOPE_IDENTITY() AS int);", conn, trn);
                    cmdPhoto.Parameters.Add(new SqlParameter("@logId", d.LogId));
                    cmdPhoto.Parameters.Add(new SqlParameter("@blob", SqlDbType.VarBinary) { Value = photoBytes! });
                    photoId = (int)(await cmdPhoto.ExecuteScalarAsync())!;
                }

                return LeftoverChange(d.LogId, ownerId, recordDate, photoId, changed: true);
            });
        }

        private static ResponseModel<object> LeftoverChange(int logId, int? ownerId, DateTime? recordDate,
            int photoId, bool changed, bool deleted = false) => new()
        {
            Status = ResponseStatus.Success,
            Description = deleted ? "剩食記錄已刪除" : "剩食記錄成功",
            Results = [new { LogId = logId, OwnerUserId = ownerId, RecordDate = recordDate, LeftoverPhotoId = photoId,
                Changed = changed, affectedRows = changed ? 1 : 0 }]
        };

        public async Task<ResponseModel<object>> DeleteLeftoverAsync(DeleteLeftoverDto d)
        {
            return await TransactionSafe(async (conn, trn) =>
            {
                int? ownerId;
                DateTime? recordDate;
                using (var owner = new SqlCommand(@"
SELECT d.USER_ID, d.RECORD_TIME, CAST(CASE WHEN d.IS_LEFTOVER=1 OR
    COALESCE(d.LEFTOVER_WEIGHT,d.LEFTOVER_CALORIES,d.LEFTOVER_PROTEIN,d.LEFTOVER_CARBS,d.LEFTOVER_FAT,d.LEFTOVER_SODIUM,d.LEFTOVER_FIBER) IS NOT NULL
    OR EXISTS (SELECT 1 FROM dbo.MEAL_PHOTOS p WHERE p.LOG_ID=d.LOG_ID AND p.TIMING_TAG=N'LEFTOVER')
    THEN 1 ELSE 0 END AS bit)
FROM dbo.DIET_LOGS d WITH (UPDLOCK,HOLDLOCK)
WHERE d.LOG_ID=@logId AND (@isAdmin=1 OR d.USER_ID=@userId)", conn, trn))
                {
                    owner.Parameters.Add(new SqlParameter("@logId", d.LogId));
                    owner.Parameters.Add(new SqlParameter("@isAdmin", _current.IsAdmin));
                    owner.Parameters.Add(new SqlParameter("@userId", (object?)_current.UserId ?? DBNull.Value));
                    using var stored = await owner.ExecuteReaderAsync();
                    if (!await stored.ReadAsync()) return Forbidden();
                    ownerId = stored.IsDBNull(0) ? null : stored.GetInt32(0);
                    recordDate = stored.IsDBNull(1) ? null : stored.GetDateTime(1).Date;
                    if (!stored.GetBoolean(2))
                        return LeftoverChange(d.LogId, ownerId, recordDate, -1, changed: false, deleted: true);
                }

                using var analysis = new SqlCommand(@"
DELETE FROM dbo.VLM_ANALYSIS WHERE PHOTO_ID IN
 (SELECT PHOTO_ID FROM dbo.MEAL_PHOTOS WHERE LOG_ID=@logId AND TIMING_TAG=N'LEFTOVER')", conn, trn);
                analysis.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await analysis.ExecuteNonQueryAsync();
                using var photos = new SqlCommand(
                    "DELETE FROM dbo.MEAL_PHOTOS WHERE LOG_ID=@logId AND TIMING_TAG=N'LEFTOVER'", conn, trn);
                photos.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await photos.ExecuteNonQueryAsync();
                using var update = new SqlCommand(@"
UPDATE dbo.DIET_LOGS
SET IS_LEFTOVER = 0,
    LEFTOVER_CALORIES = NULL, LEFTOVER_PROTEIN = NULL,
    LEFTOVER_CARBS = NULL, LEFTOVER_FAT = NULL,
    LEFTOVER_SODIUM = NULL, LEFTOVER_FIBER = NULL, LEFTOVER_WEIGHT = NULL, LEFTOVER_BREAKDOWN_JSON = NULL
WHERE LOG_ID = @logId", conn, trn);
                update.Parameters.Add(new SqlParameter("@logId", d.LogId));
                await update.ExecuteNonQueryAsync();
                return LeftoverChange(d.LogId, ownerId, recordDate, -1, changed: true, deleted: true);
            });
        }

        // ===== 0629 新增 =====

        public async Task<ResponseModel<object>> GetDailyAnalysisAsync(DailyAnalysisQueryDto d)
        {
            if (!CanAccessUser(d.UserId)) return Forbidden();
            try
            {
                var built = await BuildDailySummaryAsync(d.UserId, d.TargetDate);
                var shortJson = System.Text.Json.JsonSerializer.Serialize(new
                {
                    core_advice = built.Summary.ShortAdvice,
                    nutrition_complete = built.Summary.NutritionComplete,
                    incomplete_nutrients = built.Summary.IncompleteNutrients
                });
                return new ResponseModel<object>
                {
                    Status = ResponseStatus.Success,
                    Description = "Success",
                    Results = new List<object>
                    {
                        new
                        {
                            Date = d.TargetDate.ToString("yyyy-MM-dd"),
                            ShortJson = shortJson,
                            FullReport = built.Summary.FullReport,
                            UpdateDt = DateTime.UtcNow
                        }
                    }
                };
            }
            catch (Exception ex)
            {
                _ = ex;
                return new ResponseModel<object> { Status = ResponseStatus.Failed, Description = "當日營養摘要暫時無法取得" };
            }
        }

        public Task<ResponseModel<object>> UpdateUserProfileAsync(UpdateUserProfileDto d)
        {
            if (d.ExperienceMode is not null && !ExperienceModePolicy.IsAllowed(d.ExperienceMode))
                return Task.FromResult(NotSupported("experience mode 無效"));
            if (d.Medications?.Length > 1000)
                return Task.FromResult(NotSupported("用藥名稱最多 1000 字"));
            return QuerySafe(@"
UPDATE dbo.USERS
SET GENDER = @gender, BIRTHDAY = @birthday,
    EXPERIENCE_MODE = COALESCE(@mode, EXPERIENCE_MODE),
    MEDICATIONS = CASE WHEN @medications IS NULL THEN MEDICATIONS ELSE NULLIF(@medications, N'') END
WHERE USERNAME = @employeeId;
SELECT USER_ID AS UserId, USERNAME AS UserName, GENDER, BIRTHDAY, EXPERIENCE_MODE AS ExperienceMode
FROM dbo.USERS WHERE USERNAME = @employeeId",
                new SqlParameter("@employeeId", d.EmployeeId),
                new SqlParameter("@gender", (object?)d.Gender ?? DBNull.Value),
                new SqlParameter("@birthday", (object?)d.Birthday ?? DBNull.Value),
                new SqlParameter("@mode", (object?)d.ExperienceMode ?? DBNull.Value),
                new SqlParameter("@medications", System.Data.SqlDbType.NVarChar, 1000)
                { Value = (object?)d.Medications?.Trim() ?? DBNull.Value });
        }

        public Task<ResponseModel<object>> GetHealthLeafletsAsync() =>
            QuerySafe(@"
SELECT LEAFLET_ID AS LeafletId, GROUP_NAME AS GroupName, TITLE AS Title
FROM dbo.HEALTH_LEAFLETS ORDER BY GROUP_NAME, LEAFLET_ID");

        public Task<ResponseModel<object>> GetHealthLeafletByIdAsync(int leafletId) =>
            QuerySafe(@"
SELECT LEAFLET_ID AS LeafletId, GROUP_NAME AS GroupName, TITLE AS Title,
       CONTENT AS Content, FILE_URL AS FileUrl, CREATED_AT AS CreatedAt
FROM dbo.HEALTH_LEAFLETS WHERE LEAFLET_ID = @id",
                new SqlParameter("@id", leafletId));
    }
}
