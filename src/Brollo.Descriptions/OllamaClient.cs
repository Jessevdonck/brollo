using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brollo.Descriptions;

internal sealed class OllamaClient(HttpClient client, string model)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public Task<ModelDetails> GetDetailsAsync(CancellationToken cancellationToken) =>
        PostAsync<ModelRequest, ModelDetails>("/api/show", new ModelRequest(model), cancellationToken);

    public Task<ChatResponse> ChatAsync(ChatRequest request, CancellationToken cancellationToken) =>
        PostAsync<ChatRequest, ChatResponse>("/api/chat", request, cancellationToken);

    private async Task<TResponse> PostAsync<TRequest, TResponse>(
        string path, TRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.PostAsJsonAsync(path, request, Json, cancellationToken);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                throw new DescriberUnavailableException(
                    $"Videos can't be described, because Ollama does not have the model. Run: ollama pull {model}");
            }

            if (!response.IsSuccessStatusCode)
            {
                var problem = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new IOException($"Ollama could not describe the video: {problem}");
            }

            return await response.Content.ReadFromJsonAsync<TResponse>(Json, cancellationToken)
                ?? throw new IOException("Ollama gave an empty answer.");
        }
        catch (HttpRequestException exception)
        {
            throw new DescriberUnavailableException(
                "Videos can't be described, because Ollama can't be reached. See docs/optional-features.md.", exception);
        }
        catch (JsonException exception)
        {
            throw new IOException("Ollama gave an answer that can't be read.", exception);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new IOException("Ollama took too long to describe the video.", exception);
        }
    }
}
