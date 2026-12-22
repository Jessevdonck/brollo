using Microsoft.AspNetCore.Http.HttpResults;

namespace Brollo.Api.Endpoints;

internal static class Validation
{
    public static ValidationProblem Problem(string name, string message) =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]> { [name] = [message] });
}
