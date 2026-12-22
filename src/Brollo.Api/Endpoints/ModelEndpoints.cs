using Brollo.Api.Models;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Brollo.Api.Endpoints;

internal static class ModelEndpoints
{
    public static void MapModels(this IEndpointRouteBuilder api)
    {
        api.MapGet("/models", GetModels);
        api.MapPost("/models", Install).AddEndpointFilter<LocalOnlyFilter>();
        api.MapDelete("/models/download", Stop).AddEndpointFilter<LocalOnlyFilter>();
    }

    private static ModelsInfo GetModels(ModelCatalog catalog, ModelInstaller installer) =>
        new(
            catalog.CanSearch,
            [.. catalog.VisibleParts.Select(part => new PartInfo(
                part.Id,
                part.Title,
                part.Description,
                part.Files.Sum(file => file.Size),
                catalog.GetFinishedBytes(part),
                part.IsRequired,
                part.IsSuggested,
                catalog.IsInstalled(part)))],
            installer.Status);

    private static Results<Accepted, ValidationProblem> Install(PartChoice choice, ModelInstaller installer) =>
        installer.Start(choice.Parts ?? []) is { } problem
            ? Validation.Problem("parts", problem)
            : TypedResults.Accepted("/api/models");

    private static NoContent Stop(ModelInstaller installer)
    {
        installer.Stop();
        return TypedResults.NoContent();
    }

    private sealed record ModelsInfo(bool CanSearch, IReadOnlyList<PartInfo> Parts, InstallStatus Download);

    private sealed record PartInfo(
        string Id, string Title, string Description, long Size, long Downloaded,
        bool IsRequired, bool IsSuggested, bool IsInstalled);

    private sealed record PartChoice(IReadOnlyList<string>? Parts);
}
