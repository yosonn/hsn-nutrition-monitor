using API_HSN.Dtos;

namespace API_HSN.Interfaces;

public interface INutritionProductService
{
    Task<IReadOnlyList<NutritionProductDto>> ListAsync(NutritionProductListRequestDto request);
    Task<NutritionProductDto?> GetAsync(Guid productId);
    Task<NutritionProductDto?> SaveAsync(NutritionProductSaveDto request);
    Task<bool> DeactivateAsync(Guid productId);
    Task<NutritionProductImageDto?> GetImageAsync(Guid productId);
    Task<bool> SaveImageAsync(Guid productId, byte[] bytes, string contentType);
    Task<AiJobDto?> QueueLabelWithImageAsync(Guid productId, byte[] bytes, string contentType);
    Task<NutritionProductUseResultDto?> RecordUseAsync(NutritionProductUseRequestDto request);
    Task<bool> SaveLabelDraftFromJobAsync(NutritionLabelJobResultDto request);
    Task<NutritionProductImageDto?> GetLabelImageForWorkerAsync(AiJobLeaseRequestDto request);
    Task<NutritionLabelDraftDto?> GetLabelDraftAsync(Guid jobId);
    Task<bool> ConfirmLabelDraftAsync(Guid jobId, NutritionLabelDraftConfirmRequestDto request);
}
