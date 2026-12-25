using API_HSN.Dtos;
using API_HSN.Entities; // 假設您的資料表實體類別放在這裡
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace API_HSN.Mappers
{
    public static class HsnMapper
    {
        /// <summary>
        /// 1. 個人檔案轉換 (GET 回傳用)：整合使用者、最新健康指標與疾病清單
        /// </summary>
        public static UserProfileDto? ToDto(this UserInfo? user, HealthMetric? health, List<string>? diseases)
        {
            if (user == null) return null;

            var dto = new UserProfileDto
            {
                UserName = user.UserName,
                Diseases = diseases ?? new List<string>(),
                Height = health?.UserHeight,
                Weight = health?.UserWeight,
                BloodGlucose = health?.BloodGlucose,
                BloodPressure = health?.BloodPressure
            };

            // 自動計算 BMI (體重kg / 身高m^2)
            if (dto.Height.HasValue && dto.Height > 0 && dto.Weight.HasValue && dto.Weight > 0)
            {
                decimal heightInMeter = dto.Height.Value / 100m;
                dto.BMI = Math.Round(dto.Weight.Value / (heightInMeter * heightInMeter), 1);
            }

            return dto;
        }

        /// <summary>
        /// 2. 飲食日誌轉換 (GET 回傳用)：整合紀錄、照片與 VLM 分析結果 (含 JSON 解析)
        /// </summary>
        public static DietLogDetailDto? ToDto(this DietLog? log, MealPhoto? photo, VlmAnalysis? vlm)
        {
            if (log == null) return null;

            decimal totalCal = 0m;
            string mealName = log.MealType ?? "未知餐點";
            string advice = "尚無分析建議";

            // 解析儲存在 AnalyzeRemark (NCLOB) 中的 VLM 分析 JSON
            if (!string.IsNullOrEmpty(vlm?.AnalyzeRemark))
            {
                try
                {
                    using var doc = JsonDocument.Parse(vlm.AnalyzeRemark);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("TotalCalories", out var cal)) totalCal = cal.GetDecimal();
                    if (root.TryGetProperty("MealName", out var name)) mealName = name.GetString() ?? mealName;
                    if (root.TryGetProperty("DietaryAdvice", out var adv)) advice = adv.GetString() ?? advice;
                }
                catch
                {
                    // 若 JSON 解析失敗則維持預設值
                }
            }

            return new DietLogDetailDto
            {
                RecordDate = log.RecordTime,
                MealName = mealName,
                TotalCalories = totalCal,
                DietaryAdvice = advice,
                RecipeContent = "查看詳細食譜步驟...", // 這裡可根據需求擴充
                PhotoBase64 = photo?.PhotoBlob != null ? Convert.ToBase64String(photo.PhotoBlob) : null
            };
        }

        /// <summary>
        /// 3. 健康指標實體轉換 (POST 寫入用)：將前端傳來的 HealthMetricsDto 轉為 DB 實體
        /// ✅ 已修正：改用專屬的 HealthMetricsDto
        /// </summary>
        public static HealthMetric? ToEntity(this HealthMetricsDto dto)
        {
            if (dto == null) return null;

            return new HealthMetric
            {
                UniqueId = Guid.NewGuid().ToString(),
                UserId = dto.UserId.ToString(),
                UserHeight = null,
                UserWeight = dto.Weight,
                BloodPressure = dto.BloodPressure,
                BloodGlucose = dto.BloodGlucose,
                RecordDate = DateTime.Now,
                InsertDt = DateTime.Now,
                InsertOp = "System"
            };
        }
    }

    public class UserProfileDto
    {
        public string UserName { get; set; }
        public List<string> Diseases { get; set; }
        public int? Height { get; set; }
        public decimal? Weight { get; set; }
        public decimal? BloodGlucose { get; set; }
        public string BloodPressure { get; set; }
        public decimal BMI { get; internal set; }
    }

    public class DietLogDetailDto
    {
        public DateTime? RecordDate { get; set; }
        public string MealName { get; set; }
        public decimal TotalCalories { get; set; }
        public string DietaryAdvice { get; set; }
        public string RecipeContent { get; set; }
        public string PhotoBase64 { get; set; }
    }
}