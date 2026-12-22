using Brollo.Api.Folders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Brollo.Api.Endpoints;

internal static class LibraryEndpoints
{
    public static void MapLibrary(this IEndpointRouteBuilder api)
    {
        api.MapGet("/library", GetLibrary);
        api.MapPut("/library", OpenFolder).AddEndpointFilter<LocalOnlyFilter>();
        api.MapGet("/folders", ListFolders).AddEndpointFilter<LocalOnlyFilter>();
        api.MapPost("/folders/pick", PickFolder).AddEndpointFilter<LocalOnlyFilter>();
    }

    private static LibraryInfo GetLibrary(
        FolderList folders, IFolderPicker picker, IOptions<LibraryOptions> options) =>
        new(
            options.Value.HasFolder ? FolderList.Normalize(options.Value.MediaFolder) : null,
            [.. folders.GetAll().Select(known => known.Path)],
            picker.IsAvailable);

    private static Results<Ok<FolderListing>, ValidationProblem> ListFolders(FolderBrowser browser, string? path) =>
        path is not null && FolderChecker.FindReadProblem(path) is { } problem
            ? Validation.Problem(nameof(path), problem)
            : TypedResults.Ok(browser.List(path));

    private static async Task<Results<Ok<FolderChoice>, NotFound>> PickFolder(IFolderPicker picker, string? start) =>
        picker.IsAvailable ? TypedResults.Ok(new FolderChoice(await picker.Pick(start))) : TypedResults.NotFound();

    private static Results<Ok, Accepted, ValidationProblem> OpenFolder(
        FolderChoice choice, FolderChecker checker, IOptions<LibraryOptions> options, IAppRestart restart)
    {
        // Windows puts quotes around a copied path.
        var folder = choice.Folder?.Trim().Trim('"') ?? "";
        if (checker.FindProblem(folder) is { } problem)
        {
            return Validation.Problem("folder", problem);
        }

        if (options.Value.HasFolder && FolderList.AreSame(folder, options.Value.MediaFolder))
        {
            return TypedResults.Ok();
        }

        restart.Request(FolderList.Normalize(folder));
        return TypedResults.Accepted("/api/library");
    }

    private sealed record LibraryInfo(string? Folder, IReadOnlyList<string> KnownFolders, bool CanPickFolder);

    private sealed record FolderChoice(string? Folder);
}
