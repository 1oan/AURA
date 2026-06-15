using System.Net.Http.Json;
using System.Text.Json;
using Aura.Application.Common.Interfaces;
using Aura.Application.Common.Settings;
using Microsoft.Extensions.Options;

namespace Aura.Infrastructure.External.Ai;

public class HttpTextEmbedder(HttpClient httpClient, IOptions<AiServiceSettings> options) : ITextEmbedder
{
    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly AiServiceSettings _settings = options.Value;

    public async Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken)
    {
        var url = $"{_settings.BaseUrl.TrimEnd('/')}/embed";

        var response = await httpClient.PostAsJsonAsync(url, new EmbedRequest(text), JsonOptions, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<EmbedResponse>(JsonOptions, cancellationToken)
            ?? throw new InvalidOperationException("AI embed endpoint returned an empty body.");

        return payload.Embedding;
    }

    private sealed record EmbedRequest(string Text);

    private sealed record EmbedResponse(float[] Embedding);
}
