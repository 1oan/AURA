using System.Net.Http.Json;
using System.Text.Json;
using Aura.Application.Common.Interfaces;
using Aura.Application.Common.Settings;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Aura.Infrastructure.External.Ai;

public class HttpCompatibilityScorer(
    HttpClient httpClient,
    IOptions<AiServiceSettings> options,
    ILogger<HttpCompatibilityScorer> logger) : ICompatibilityScorer
{
    private static readonly JsonSerializerOptions JsonOptions =
        new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly AiServiceSettings _settings = options.Value;

    public async Task<List<CompatibilityScoreDto>> ScoreCandidatesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> candidateUserIds,
        Guid periodId,
        CancellationToken cancellationToken)
    {
        if (candidateUserIds.Count == 0)
            return [];

        try
        {
            var url = $"{_settings.BaseUrl.TrimEnd('/')}/score";
            var payload = new ScoreRequest(userId, candidateUserIds, periodId);

            var response = await httpClient.PostAsJsonAsync(url, payload, JsonOptions, cancellationToken);
            response.EnsureSuccessStatusCode();

            var scores = await response.Content
                .ReadFromJsonAsync<List<ScoreResponse>>(JsonOptions, cancellationToken) ?? [];

            return scores.Select(s => new CompatibilityScoreDto(
                s.CandidateUserId,
                s.Score,
                s.LifestyleContribution,
                s.PersonalityContribution,
                s.SpotifyContribution,
                s.InterestsContribution,
                s.SignalsUsed ?? [])).ToList();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            // The AI service is best-effort. If it is unreachable or slow, suggestions
            // degrade to empty rather than failing the whole request.
            logger.LogWarning(ex, "Compatibility scoring via the AI service failed; returning no suggestions.");
            return [];
        }
    }

    private sealed record ScoreRequest(
        Guid UserId, IReadOnlyCollection<Guid> CandidateIds, Guid PeriodId);

    private sealed record ScoreResponse(
        Guid CandidateUserId,
        decimal Score,
        decimal LifestyleContribution,
        decimal? PersonalityContribution,
        decimal? SpotifyContribution,
        decimal? InterestsContribution,
        string[]? SignalsUsed);
}
