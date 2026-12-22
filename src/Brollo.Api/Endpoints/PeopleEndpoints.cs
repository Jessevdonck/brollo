using Brollo.Api.Thumbnails;
using Brollo.Indexing.People;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Brollo.Api.Endpoints;

internal static class PeopleEndpoints
{
    private const int MaxNameLength = 100;
    private const int MaxMovedFaces = 500;

    public static void MapPeople(this IEndpointRouteBuilder api)
    {
        api.MapGet("/people", (PersonIndex people) => people.GetPeople());
        api.MapPut("/people/{id:long}/name", SetName);
        api.MapDelete("/people/{id:long}/name", RemoveName);
        api.MapGet("/people/{id:long}/faces", GetFaces);
        api.MapPost("/faces/move", MoveFaces);
        api.MapGet("/faces/{id:long}/thumbnail", GetThumbnail);
    }

    private static Results<Ok<PersonFaces>, ValidationProblem> GetFaces(long id, PersonIndex people, int limit = 200) =>
        limit < 1
            ? Validation.Problem(nameof(limit), "Choose a limit of at least 1.")
            : TypedResults.Ok(people.GetFaces(id, limit));

    private static Results<Ok<PersonId>, NotFound, Conflict<PersonId>, ValidationProblem> SetName(
        long id, PersonName person, PersonIndex people)
    {
        if (person.Name?.Trim() is not { Length: > 0 and <= MaxNameLength } name)
        {
            return InvalidName();
        }

        var result = people.SetName(id, name, person.JoinExisting);
        return result.Status switch
        {
            NamingStatus.UnknownPerson => TypedResults.NotFound(),
            NamingStatus.NameExists => TypedResults.Conflict(new PersonId(result.PersonId)),
            _ => TypedResults.Ok(new PersonId(result.PersonId)),
        };
    }

    private static Results<NoContent, NotFound> RemoveName(long id, PersonIndex people) =>
        people.RemoveName(id) ? TypedResults.NoContent() : TypedResults.NotFound();

    // Without a name, the faces become a new person.
    private static Results<Ok<PersonId>, NotFound, ValidationProblem> MoveFaces(FaceMove move, PersonIndex people)
    {
        var name = string.IsNullOrWhiteSpace(move.Name) ? null : move.Name.Trim();
        if (name?.Length > MaxNameLength)
        {
            return InvalidName();
        }

        if (move.FaceIds is not { Count: > 0 and <= MaxMovedFaces } faces)
        {
            return Validation.Problem("faceIds", $"Choose between 1 and {MaxMovedFaces} faces.");
        }

        return people.MoveFaces(faces, name) is { } target
            ? TypedResults.Ok(new PersonId(target))
            : TypedResults.NotFound();
    }

    private static async Task<Results<FileStreamHttpResult, NotFound>> GetThumbnail(
        long id,
        FaceIndex faces,
        ThumbnailSender thumbnails,
        HttpResponse response,
        CancellationToken cancellationToken) =>
        faces.Find(id) is { } face
            ? await thumbnails.SendAsync(
                face.FileId,
                new ThumbnailView(face.Timestamp ?? TimeSpan.Zero, ThumbnailSize.Large, face.Area),
                response,
                cancellationToken)
            : TypedResults.NotFound();

    private static ValidationProblem InvalidName() =>
        Validation.Problem("name", $"Enter between 1 and {MaxNameLength} characters.");

    private sealed record PersonName(string? Name, bool JoinExisting = false);

    private sealed record PersonId(long Id);

    private sealed record FaceMove(IReadOnlyList<long>? FaceIds, string? Name);
}
