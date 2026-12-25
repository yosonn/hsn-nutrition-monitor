using API_HSN_DDM.Dtos.Hsn;
using API_HSN_DDM.Interfaces;
using API_HSN_DDM.Security;
using API_HSN_DDM.Services;

namespace API_HSN_DDM.EndPoints;

public sealed class NutritionProductEndPoints : IEndPoint
{
    private const int MaxImageBytes = 12 * 1024 * 1024;

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("nutrition-products").RequireAuthorization()
            .AddEndpointFilter<CurrentUserEndpointFilter>();
        group.MapPost("/List", async (IHsnHttpServices service, NutritionProductListRequestDto request) =>
        {
            var products = await service.GetNutritionProductsAsync(request) ?? [];
            return Results.Ok(products.Select(NutritionProductPublicMapper.ToPublic));
        });
        group.MapPost("/Get", async (IHsnHttpServices service, Guid productId) =>
        {
            var product = await service.GetNutritionProductAsync(productId);
            return product is null ? Results.NotFound() : Results.Ok(NutritionProductPublicMapper.ToPublic(product));
        });
        group.MapPost("/Save", async (IHsnHttpServices service, NutritionProductSaveDto request) =>
        {
            var product = await service.SaveNutritionProductAsync(request);
            return product is null ? Results.BadRequest() : Results.Ok(NutritionProductPublicMapper.ToPublic(product));
        });
        group.MapPost("/Deactivate", async (IHsnHttpServices service, Guid productId) =>
            await service.DeactivateNutritionProductAsync(productId) ? Results.Ok() : Results.Conflict());
        group.MapPost("/RecordUse", async (IHsnHttpServices service, NutritionProductUseRequestDto request) =>
        {
            var result = await service.RecordNutritionProductUseAsync(request);
            return result is null ? Results.BadRequest() : Results.Ok(result);
        });
        group.MapPost("/LabelDraft/Get", async (IHsnHttpServices service, NutritionLabelDraftRequestDto request) =>
        {
            var draft = await service.GetNutritionLabelDraftAsync(request.JobId);
            return draft is null ? Results.NotFound() : Results.Ok(draft);
        });
        group.MapPost("/LabelDraft/Confirm", async (IHsnHttpServices service, NutritionLabelDraftConfirmRequestDto request) =>
            await service.ConfirmNutritionLabelDraftAsync(request) ? Results.Ok() : Results.Conflict());
        group.MapGet("/{productId:guid}/Image", async (IHsnHttpServices service, Guid productId) =>
        {
            var image = await service.GetNutritionProductImageAsync(productId);
            return image is null ? Results.NotFound() : Results.File(image.Bytes, image.ContentType);
        });
        group.MapPost("/{productId:guid}/SaveImage", async (HttpRequest request, IHsnHttpServices service, Guid productId) =>
        {
            var image = await ReadImageAsync(request);
            if (image is null) return Results.BadRequest();
            return await service.SaveNutritionProductImageAsync(productId, image.Value.Bytes, image.Value.FileName, image.Value.ContentType)
                ? Results.Ok() : Results.BadRequest();
        }).DisableAntiforgery();
        group.MapPost("/{productId:guid}/QueueLabel", async (HttpRequest request, IHsnHttpServices service, Guid productId) =>
        {
            var image = await ReadImageAsync(request);
            if (image is null) return Results.BadRequest();
            var job = await service.QueueNutritionLabelAsync(
                productId, image.Value.Bytes, image.Value.FileName, image.Value.ContentType);
            return job is null ? Results.Conflict() : Results.Ok(AiJobPublicMapper.ToPublic(job));
        }).DisableAntiforgery();
    }

    private static async Task<(byte[] Bytes, string FileName, string ContentType)?> ReadImageAsync(HttpRequest request)
    {
        if (!request.HasFormContentType || request.ContentLength > MaxImageBytes + 64 * 1024) return null;
        var form = await request.ReadFormAsync();
        var file = form.Files.GetFile("image");
        if (file is null || file.Length <= 0 || file.Length > MaxImageBytes) return null;
        await using var stream = new MemoryStream((int)file.Length);
        await file.CopyToAsync(stream);
        var bytes = stream.ToArray();
        return ImageInputValidator.IsSupportedImage(bytes, file.ContentType)
            ? (bytes, ImageInputValidator.SafeFileName(file.FileName), file.ContentType.ToLowerInvariant())
            : null;
    }
}
