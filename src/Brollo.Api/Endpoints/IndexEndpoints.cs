using Brollo.Api.Indexing;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Brollo.Api.Endpoints;

internal static class IndexEndpoints
{
    public static void MapIndex(this IEndpointRouteBuilder api)
    {
        api.MapGet("/index", (IndexingWorker worker) => worker.Status);
        api.MapPost("/index", StartScan);
    }

    private static Accepted StartScan(IndexingWorker worker)
    {
        worker.RequestScan();
        return TypedResults.Accepted("/api/index");
    }
}
