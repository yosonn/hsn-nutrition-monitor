using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HSN.FoodSafety;
using Microsoft.Data.SqlClient;

namespace API_HSN.Services;

public sealed class FoodSafetyService(IConfiguration config)
{
    private readonly string _connection = config.GetConnectionString("DefaultConnection")!;

    public async Task<FoodSafetyProfile> GetProfileAsync(int userId, CancellationToken token)
    {
        await using var conn = new SqlConnection(_connection);
        await conn.OpenAsync(token);
        var selection = await ReadSelectionAsync(conn, null, userId, token);
        await using var cmd = new SqlCommand("""
            SELECT CAT_ID, CAT_NAME, N'condition' FROM dbo.DISEASE_CATEGORIES
            UNION ALL
            SELECT RESTRICTION_ID, RESTRICTION_NAME,
                   CASE WHEN RESTRICTION_TYPE=N'過敏原' THEN N'allergy' ELSE N'restriction' END
            FROM dbo.DIET_RESTRICTION_CATEGORIES
            ORDER BY 3, 2;

            SELECT m.MEDICATION_ID,m.INGREDIENT,m.DISPLAY_NAME,m.CATEGORY,m.KEYWORDS,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.FOOD_SAFETY_RULES r WHERE r.MEDICATION_ID=m.MEDICATION_ID)
                             THEN 1 ELSE 0 END AS bit)
            FROM dbo.MEDICATION_CATALOG m
            ORDER BY m.CATEGORY,m.DISPLAY_NAME;

            SELECT MEDICATIONS FROM dbo.USERS WHERE USER_ID=@user;
            """, conn);
        cmd.Parameters.Add("@user", SqlDbType.Int).Value = userId;
        await using var data = await cmd.ExecuteReaderAsync(token);
        var choices = new List<FoodSafetyChoice>();
        while (await data.ReadAsync(token))
            choices.Add(new(data.GetInt32(0), data.GetString(1), data.GetString(2)));
        await data.NextResultAsync(token);
        var meds = new List<MedicationChoice>();
        while (await data.ReadAsync(token))
            meds.Add(new(data.GetInt32(0), data.GetString(1), data.GetString(2), data.GetString(3), data.GetString(4), data.GetBoolean(5)));
        await data.NextResultAsync(token);
        var note = await data.ReadAsync(token) && !data.IsDBNull(0) ? data.GetString(0) : null;
        return new(choices.ToArray(), meds.ToArray(), selection, Revision(selection), note);
    }

    public async Task<int> SaveProfileAsync(int userId, FoodSafetyUpdate update, CancellationToken token)
    {
        if (update is not { Revision.Length: 64, Selection: { } selection } ||
            !ValidIds(selection.DiseaseIds) || !ValidIds(selection.RestrictionIds) || !ValidIds(selection.MedicationIds))
            return 400;
        await using var conn = new SqlConnection(_connection);
        await conn.OpenAsync(token);
        await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable, token);
        await using (var claim = new SqlCommand("SELECT USER_ID FROM dbo.USERS WITH (UPDLOCK,HOLDLOCK) WHERE USER_ID=@user", conn, tx))
        {
            claim.Parameters.Add("@user", SqlDbType.Int).Value = userId;
            if (await claim.ExecuteScalarAsync(token) is null) return 404;
        }

        var before = await ReadSelectionAsync(conn, tx, userId, token);
        if (Revision(before) != update.Revision) return 409;
        await using var cmd = new SqlCommand("""
            DECLARE @d TABLE (Id int PRIMARY KEY);
            DECLARE @r TABLE (Id int PRIMARY KEY);
            DECLARE @m TABLE (Id int PRIMARY KEY);
            INSERT @d SELECT DISTINCT TRY_CONVERT(int,[value]) FROM OPENJSON(@disease);
            INSERT @r SELECT DISTINCT TRY_CONVERT(int,[value]) FROM OPENJSON(@restriction);
            INSERT @m SELECT DISTINCT TRY_CONVERT(int,[value]) FROM OPENJSON(@medication);
            IF EXISTS (SELECT Id FROM @d EXCEPT SELECT CAT_ID FROM dbo.DISEASE_CATEGORIES)
                OR EXISTS (SELECT Id FROM @r EXCEPT SELECT RESTRICTION_ID FROM dbo.DIET_RESTRICTION_CATEGORIES)
                OR EXISTS (SELECT Id FROM @m EXCEPT SELECT MEDICATION_ID FROM dbo.MEDICATION_CATALOG)
            BEGIN
                SELECT 400;
                RETURN;
            END;

            DELETE d FROM dbo.USER_DISEASES d
            WHERE d.USER_ID=@user AND NOT EXISTS (SELECT 1 FROM @d s WHERE s.Id=d.CATEGORY_ID);
            INSERT dbo.USER_DISEASES (USER_ID,CATEGORY_ID,CREATED_AT)
            SELECT @user,s.Id,SYSUTCDATETIME() FROM @d s
            WHERE NOT EXISTS (SELECT 1 FROM dbo.USER_DISEASES t WHERE t.USER_ID=@user AND t.CATEGORY_ID=s.Id);

            DELETE r FROM dbo.USER_DIET_RESTRICTIONS r
            WHERE r.USER_ID=@user AND NOT EXISTS (SELECT 1 FROM @r s WHERE s.Id=r.RESTRICTION_ID);
            INSERT dbo.USER_DIET_RESTRICTIONS (USER_ID,RESTRICTION_ID,CREATED_AT)
            SELECT @user,s.Id,SYSUTCDATETIME() FROM @r s
            WHERE NOT EXISTS (SELECT 1 FROM dbo.USER_DIET_RESTRICTIONS t WHERE t.USER_ID=@user AND t.RESTRICTION_ID=s.Id);

            DELETE m FROM dbo.USER_MEDICATIONS m
            WHERE m.USER_ID=@user AND NOT EXISTS (SELECT 1 FROM @m s WHERE s.Id=m.MEDICATION_ID);
            INSERT dbo.USER_MEDICATIONS (USER_ID,MEDICATION_ID)
            SELECT @user,s.Id FROM @m s
            WHERE NOT EXISTS (SELECT 1 FROM dbo.USER_MEDICATIONS t WHERE t.USER_ID=@user AND t.MEDICATION_ID=s.Id);
            SELECT 200;
            """, conn, tx);
        cmd.Parameters.Add("@user", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@disease", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(selection.DiseaseIds);
        cmd.Parameters.Add("@restriction", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(selection.RestrictionIds);
        cmd.Parameters.Add("@medication", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(selection.MedicationIds);
        var result = (int)(await cmd.ExecuteScalarAsync(token))!;
        if (result == 200) await tx.CommitAsync(token);
        return result;
    }

    public async Task<IReadOnlyList<FoodSafetyRule>> GetRulesAsync(int userId, CancellationToken token)
    {
        await using var conn = new SqlConnection(_connection);
        await conn.OpenAsync(token);
        return await ReadRulesAsync(conn, userId, token);
    }

    public async Task<IReadOnlyList<FoodConflict>> CheckAsync(int userId, FoodSafetyCheck food, CancellationToken token) =>
        FoodSafetyMatcher.Check(await GetRulesAsync(userId, token), FoodSafetyMatcher.FoodLabels(food.MealName, food.Ingredients));

    public async Task<IReadOnlyList<FoodConflict>> GetAlertsAsync(int userId, FoodSafetyDay day, CancellationToken token)
    {
        await using var conn = new SqlConnection(_connection);
        await conn.OpenAsync(token);
        var rules = await ReadRulesAsync(conn, userId, token);
        if (rules.Count == 0) return [];
        var date = day.Date.ToDateTime(TimeOnly.MinValue);
        await using var cmd = new SqlCommand("""
            SELECT LOG_ID,RECORD_TIME,MEAL_TYPE,MEAL_NAME,INGREDIENTS
            FROM dbo.DIET_LOGS
            WHERE USER_ID=@user AND RECORD_TIME>=@date AND RECORD_TIME<@next
              AND (@log IS NULL OR LOG_ID=@log)
              AND (FOOD_WEIGHT IS NULL OR FOOD_WEIGHT<=0 OR LEFTOVER_WEIGHT IS NULL OR LEFTOVER_WEIGHT<FOOD_WEIGHT)
            ORDER BY RECORD_TIME DESC,LOG_ID DESC;
            """, conn);
        cmd.Parameters.Add("@user", SqlDbType.Int).Value = userId;
        cmd.Parameters.Add("@date", SqlDbType.Date).Value = date;
        cmd.Parameters.Add("@next", SqlDbType.Date).Value = date.AddDays(1);
        cmd.Parameters.Add("@log", SqlDbType.Int).Value = (object?)day.LogId ?? DBNull.Value;
        await using var data = await cmd.ExecuteReaderAsync(token);
        var alerts = new List<FoodConflict>();
        while (await data.ReadAsync(token))
        {
            var log = data.GetInt32(0);
            var time = data.GetDateTime(1);
            var type = data.IsDBNull(2) ? null : data.GetString(2);
            var name = data.IsDBNull(3) ? null : data.GetString(3);
            var ingredients = data.IsDBNull(4) ? null : data.GetString(4);
            alerts.AddRange(FoodSafetyMatcher.Check(rules, FoodSafetyMatcher.FoodLabels(name, ingredients))
                .Select(alert => alert with { LogId = log, RecordTime = time, MealType = type, MealName = name }));
        }
        return alerts.OrderByDescending(alert => alert.Severity).ThenByDescending(alert => alert.RecordTime).ToArray();
    }

    internal static async Task<IReadOnlyList<FoodSafetyRule>> ReadRulesAsync(
        SqlConnection conn, int userId, CancellationToken token, SqlTransaction? transaction = null)
    {
        await using var cmd = new SqlCommand("""
            SELECT r.RULE_ID,r.KIND,COALESCE(m.DISPLAY_NAME,r.SUBJECT_NAME),f.FOOD_NAME,f.TERMS_JSON,
                   r.SEVERITY,r.ACTION,r.IMPACT,r.ADVICE,r.SOURCE_TITLE,r.SOURCE_URL
            FROM dbo.FOOD_SAFETY_RULES r
            JOIN dbo.FOOD_SAFETY_FOODS f ON f.FOOD_KEY=r.FOOD_KEY
            LEFT JOIN dbo.MEDICATION_CATALOG m ON m.MEDICATION_ID=r.MEDICATION_ID
            WHERE (r.KIND='medication' AND EXISTS
                   (SELECT 1 FROM dbo.USER_MEDICATIONS u WHERE u.MEDICATION_ID=r.MEDICATION_ID AND u.USER_ID=@user))
               OR (r.KIND='condition' AND EXISTS
                   (SELECT 1 FROM dbo.USER_DISEASES u JOIN dbo.DISEASE_CATEGORIES c ON c.CAT_ID=u.CATEGORY_ID
                    WHERE c.CAT_NAME=r.SUBJECT_NAME AND u.USER_ID=@user))
               OR (r.KIND IN ('allergy','restriction') AND EXISTS
                   (SELECT 1 FROM dbo.USER_DIET_RESTRICTIONS u JOIN dbo.DIET_RESTRICTION_CATEGORIES c ON c.RESTRICTION_ID=u.RESTRICTION_ID
                    WHERE c.RESTRICTION_NAME=r.SUBJECT_NAME AND u.USER_ID=@user
                      AND c.RESTRICTION_TYPE=CASE WHEN r.KIND='allergy' THEN N'過敏原' ELSE N'飲食禁忌' END))
            ORDER BY r.SEVERITY DESC,r.RULE_ID;
            """, conn, transaction);
        cmd.Parameters.Add("@user", SqlDbType.Int).Value = userId;
        await using var data = await cmd.ExecuteReaderAsync(token);
        var rules = new List<FoodSafetyRule>();
        while (await data.ReadAsync(token))
        {
            var terms = JsonSerializer.Deserialize<string[]>(data.GetString(4)) ?? [];
            rules.Add(ReviewedMedication.Resolve(new(data.GetString(0), data.GetString(1), data.GetString(2), data.GetString(3), terms,
                data.GetByte(5), data.GetString(6), data.GetString(7), data.GetString(8), data.GetString(9), data.GetString(10))));
        }
        return rules;
    }

    private static async Task<FoodSafetySelection> ReadSelectionAsync(
        SqlConnection conn, SqlTransaction? tx, int userId, CancellationToken token)
    {
        await using var cmd = new SqlCommand("""
            SELECT 0,CATEGORY_ID FROM dbo.USER_DISEASES WHERE USER_ID=@user
            UNION ALL SELECT 1,RESTRICTION_ID FROM dbo.USER_DIET_RESTRICTIONS WHERE USER_ID=@user
            UNION ALL SELECT 2,MEDICATION_ID FROM dbo.USER_MEDICATIONS WHERE USER_ID=@user
            ORDER BY 1,2;
            """, conn, tx);
        cmd.Parameters.Add("@user", SqlDbType.Int).Value = userId;
        await using var data = await cmd.ExecuteReaderAsync(token);
        List<int>[] ids = [[], [], []];
        while (await data.ReadAsync(token)) ids[data.GetInt32(0)].Add(data.GetInt32(1));
        return new(ids[0].ToArray(), ids[1].ToArray(), ids[2].ToArray());
    }

    private static bool ValidIds(int[]? ids) => ids is { Length: <= 150 } && ids.All(id => id > 0);

    private static string Revision(FoodSafetySelection selection) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(selection))));
}
