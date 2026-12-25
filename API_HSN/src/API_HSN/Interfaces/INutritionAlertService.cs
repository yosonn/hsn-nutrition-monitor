using API_HSN.Dtos;

namespace API_HSN.Interfaces;

public interface INutritionAlertService
{
    Task<NutritionTargetDto?> GetTargetsAsync();
    Task<NutritionTargetDto?> SaveTargetsAsync(NutritionTargetDto request);
    Task<IReadOnlyList<NutritionAlertDto>> RefreshAsync(NutritionAlertRefreshDto request);
    Task<IReadOnlyList<NutritionAlertDto>> ListAsync(NutritionAlertListDto request);
    Task<bool> MarkReadAsync(Guid alertId);
}
