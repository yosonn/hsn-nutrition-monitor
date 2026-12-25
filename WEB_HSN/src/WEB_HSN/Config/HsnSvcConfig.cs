namespace WEB_HSN.Config;

public static class HsnSvcConfig
{
    public static string BaseUrl { get; set; } = Environment.GetEnvironmentVariable("HSN_SERVICE_DOMAIN")
        ?? Environment.GetEnvironmentVariable("BASE_URL")
        ?? throw new ArgumentException("Invalid argument value.", nameof(BaseUrl));

    // 帳號路由（DDM /auth，login 與 register 為匿名）
    public static string AuthGroupRoute { get; set; } = "/auth";
    public static string LoginRoute { get; set; } = "/login";
    public static string RegisterRoute { get; set; } = "/register";

    // HSN 路由
    public static string GroupRoute { get; set; } = "/hsn";
    public static string GetUserProfileRoute { get; set; } = "/GetUserProfile";
    public static string GetDashboardSummaryRoute { get; set; } = "/GetDashboardSummary";
    public static string GetDietLogsRoute { get; set; } = "/GetDietLogs";
    public static string GetDietLogHistoryRoute { get; set; } = "/GetDietLogHistory";
    public static string GetDailyFeedbackRoute { get; set; } = "/GetDailyFeedback";
    public static string GetDailyAnalysisRoute { get; set; } = "/GetDailyAnalysis";
    public static string DeleteDietLogRoute { get; set; } = "/DeleteDietLog";
    public static string UpdateDietLogRoute { get; set; } = "/UpdateDietLog";
    // 以下三支雖然語意屬於 user / photo，但 DDM 實際都掛在 hsn 群組底下
    public static string UpdateUserProfileRoute { get; set; } = "/UpdateUserProfile";
    public static string ApplyLeftoverRoute { get; set; } = "/ApplyLeftover";
    public static string DeleteLeftoverRoute { get; set; } = "/DeleteLeftover";

    // User 路由（DDM 的 user 群組只有 GetUserList / GetUserById / CreateUser / UpdateUser）
    public static string UserGroupRoute { get; set; } = "/user";
    public static string CreateUserRoute { get; set; } = "/CreateUser";

    // Photo 路由（DDM 的 photo 群組只有 RecognizeFood / GetPhotosByLog / GetPhotoById）
    public static string PhotoGroupRoute { get; set; } = "/photo";
    public static string RecognizeFoodRoute { get; set; } = "/RecognizeFood";
    // DDM 目前沒有這支：辨識後另外儲存的流程在 DDM 尚未實作
    public static string SaveMealRoute { get; set; } = "/SaveMeal";

    // Disease 路由
    public static string DiseaseGroupRoute { get; set; } = "/disease";
    public static string GetDiseaseCategoriesRoute { get; set; } = "/GetDiseaseCategories";
    public static string GetUserDiseasesRoute { get; set; } = "/GetUserDiseases";
    public static string AddUserDiseaseRoute { get; set; } = "/AddUserDisease";
    public static string RemoveUserDiseaseRoute { get; set; } = "/RemoveUserDisease";

    // Restriction 路由（飲食禁忌與過敏原）
    public static string RestrictionGroupRoute { get; set; } = "/restriction";
    public static string GetRestrictionCategoriesRoute { get; set; } = "/GetRestrictionCategories";
    public static string GetUserRestrictionsRoute { get; set; } = "/GetUserRestrictions";
    public static string AddUserRestrictionRoute { get; set; } = "/AddUserRestriction";
    public static string RemoveUserRestrictionRoute { get; set; } = "/RemoveUserRestriction";

    // Health 路由
    public static string HealthGroupRoute { get; set; } = "/health";
    public static string RecordHealthMetricRoute { get; set; } = "/RecordHealthMetric";

    // Leaflet 路由（衛教單張 #9354）
    // DDM 沒有 /leaflet 群組，兩支都掛在 hsn 群組底下且為 GET。
    public static string LeafletGroupRoute { get; set; } = "/hsn";
    public static string GetLeafletsRoute { get; set; } = "/GetHealthLeaflets";
    public static string DownloadLeafletRoute { get; set; } = "/DownloadHealthLeaflet";

    public static string JobsGroupRoute { get; set; } = "/jobs";
    public static string EnqueueJobRoute { get; set; } = "/EnqueueJob";
    public static string GetUserJobsRoute { get; set; } = "/GetUserJobs";
    public static string GetJobRoute { get; set; } = "/GetJob";
    public static string RetryJobRoute { get; set; } = "/RetryJob";
    public static string CancelJobRoute { get; set; } = "/CancelJob";
    public static string QueueHealthyRecipeRoute { get; set; } = "/QueueHealthyRecipe";

    public static string NutritionProductsGroupRoute { get; set; } = "/nutrition-products";
    public static string NutritionProductsListRoute { get; set; } = "/List";
    public static string NutritionProductsSaveRoute { get; set; } = "/Save";
    public static string NutritionProductsDeactivateRoute { get; set; } = "/Deactivate";
    public static string NutritionProductsRecordUseRoute { get; set; } = "/RecordUse";

    public static string NutritionMonitoringGroupRoute { get; set; } = "/nutrition-monitoring";
    public static string GetTargetsRoute { get; set; } = "/GetTargets";
    public static string SaveTargetsRoute { get; set; } = "/SaveTargets";
    public static string RefreshAlertsRoute { get; set; } = "/RefreshAlerts";
    public static string ListAlertsRoute { get; set; } = "/ListAlerts";
    public static string ReadAlertRoute { get; set; } = "/ReadAlert";
    public static string GetMyHealthHistoryRoute { get; set; } = "/GetMyHealthMetricHistory";
    public static string UsageReportGroupRoute { get; set; } = "/usage-report";
    public static string UsageReportAggregateRoute { get; set; } = "/GetAggregate";

    // 通用 CRUD 路由（保留相容性）
    public static string QueryListRoute { get; set; } = "/search";
    public static string AddRoute { get; set; } = "/add";
    public static string BatchAddRoute { get; set; } = "/batch/add";
    public static string UpdateRoute { get; set; } = "/update/basic";
    public static string DeleteRoute { get; set; } = "/delete";
    public static string BatchDeleteRoute { get; set; } = "/batch/delete";
}
