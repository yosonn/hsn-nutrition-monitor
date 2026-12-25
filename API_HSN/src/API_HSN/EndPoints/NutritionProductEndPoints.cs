using API_HSN.Dtos;
using API_HSN.Interfaces;
using API_HSN.Security;
using API_HSN.Services;

namespace API_HSN.EndPoints;

public sealed class NutritionProductEndPoints : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("nutrition-products").RequireAuthorization();
        group.MapPost("/list", async (INutritionProductService service, NutritionProductListRequestDto request) =>
            Results.Ok(await service.ListAsync(request)));
        group.MapPost("/get", async (INutritionProductService service, Guid productId) =>
        {
            var product = await service.GetAsync(productId);
            return product is null ? Results.NotFound() : Results.Ok(product);
        });
        group.MapPost("/save", async (INutritionProductService service, NutritionProductSaveDto request) =>
        {
            var product = await service.SaveAsync(request);
            return product is null ? Results.BadRequest() : Results.Ok(product);
        });
        group.MapPost("/deactivate", async (INutritionProductService service, Guid productId) =>
            await service.DeactivateAsync(productId) ? Results.Ok() : Results.Conflict());
        group.MapPost("/record-use", async (INutritionProductService service, NutritionProductUseRequestDto request) =>
        {
            var result = await service.RecordUseAsync(request);
            return result is null ? Results.BadRequest() : Results.Ok(result);
        });
        group.MapPost("/{productId:guid}/queue-label-with-image", async (
            HttpRequest request, INutritionProductService service, Guid productId) =>
        {
            if (!request.HasFormContentType || request.ContentLength > NutritionProductPolicy.MaxImageBytes + 64 * 1024)
                return Results.BadRequest();
            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("image");
            if (file is null || file.Length <= 0 || file.Length > NutritionProductPolicy.MaxImageBytes)
                return Results.BadRequest();
            await using var stream = new MemoryStream((int)file.Length);
            await file.CopyToAsync(stream);
            var job = await service.QueueLabelWithImageAsync(productId, stream.ToArray(), file.ContentType);
            return job is null ? Results.Conflict() : Results.Ok(job);
        }).DisableAntiforgery();
        group.MapGet("/{productId:guid}/image", async (INutritionProductService service, Guid productId) =>
        {
            var image = await service.GetImageAsync(productId);
            return image is null ? Results.NotFound() : Results.File(image.Bytes, image.ContentType);
        });
        group.MapPost("/{productId:guid}/image", async (HttpRequest request, INutritionProductService service, Guid productId) =>
        {
            if (!request.HasFormContentType || request.ContentLength > NutritionProductPolicy.MaxImageBytes + 64 * 1024)
                return Results.BadRequest();
            var form = await request.ReadFormAsync();
            var file = form.Files.GetFile("image");
            if (file is null || file.Length <= 0 || file.Length > NutritionProductPolicy.MaxImageBytes)
                return Results.BadRequest();
            await using var stream = new MemoryStream((int)file.Length);
            await file.CopyToAsync(stream);
            return await service.SaveImageAsync(productId, stream.ToArray(), file.ContentType)
                ? Results.Ok() : Results.BadRequest();
        }).DisableAntiforgery();

        group.MapPost("/label-drafts/{jobId:guid}", async (INutritionProductService service, Guid jobId) =>
        {
            var draft = await service.GetLabelDraftAsync(jobId);
            return draft is null ? Results.NotFound() : Results.Ok(draft);
        });
        group.MapPost("/label-drafts/{jobId:guid}/confirm", async (
            INutritionProductService service, Guid jobId, NutritionLabelDraftConfirmRequestDto body) =>
            await service.ConfirmLabelDraftAsync(jobId, body) ? Results.Ok() : Results.Conflict());

        app.MapPost("nutrition-products/worker/label-image", async (
            HttpRequest request, WorkerKeyValidator key, INutritionProductService service, AiJobLeaseRequestDto body) =>
        {
            var auth = key.Check(request);
            if (auth == WorkerKeyCheck.NotConfigured) return Results.Problem("worker 尚未設定", statusCode: 503);
            if (auth == WorkerKeyCheck.Invalid) return Results.Unauthorized();
            var image = await service.GetLabelImageForWorkerAsync(body);
            return image is null ? Results.NotFound() : Results.Ok(image);
        });
        app.MapPost("nutrition-products/worker/save-label-draft", async (
            HttpRequest request,
            WorkerKeyValidator key,
            INutritionProductService service,
            NutritionLabelJobResultDto body) =>
        {
            var auth = key.Check(request);
            if (auth == WorkerKeyCheck.NotConfigured) return Results.Problem("worker 尚未設定", statusCode: 503);
            if (auth == WorkerKeyCheck.Invalid) return Results.Unauthorized();
            return await service.SaveLabelDraftFromJobAsync(body) ? Results.Ok() : Results.Conflict();
        });
    }
}
