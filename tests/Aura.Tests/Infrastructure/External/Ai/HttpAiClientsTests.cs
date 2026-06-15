using System.Net;
using System.Text;
using Aura.Application.Common.Settings;
using Aura.Infrastructure.External.Ai;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Aura.Tests.Infrastructure.External.Ai;

public class HttpCompatibilityScorerTests
{
    private static HttpCompatibilityScorer Create(HttpMessageHandler handler) =>
        new(new HttpClient(handler),
            Options.Create(new AiServiceSettings { BaseUrl = "http://ai-test" }),
            Substitute.For<ILogger<HttpCompatibilityScorer>>());

    [Fact]
    public async Task ScoreCandidatesAsync_MapsResponseFieldsIncludingSpotify()
    {
        var candidate = Guid.NewGuid();
        var json =
            "[{\"candidate_user_id\":\"" + candidate + "\",\"score\":0.8," +
            "\"lifestyle_contribution\":0.5,\"personality_contribution\":0.3," +
            "\"spotify_contribution\":null,\"interests_contribution\":null," +
            "\"signals_used\":[\"lifestyle\",\"personality\"]}]";

        var scorer = Create(new StubHandler(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        }));

        var result = await scorer.ScoreCandidatesAsync(
            Guid.NewGuid(), [candidate], Guid.NewGuid(), CancellationToken.None);

        result.Should().ContainSingle();
        result[0].CandidateUserId.Should().Be(candidate);
        result[0].Score.Should().Be(0.8m);
        result[0].LifestyleContribution.Should().Be(0.5m);
        result[0].PersonalityContribution.Should().Be(0.3m);
        result[0].SpotifyContribution.Should().BeNull();
        result[0].SignalsUsed.Should().BeEquivalentTo(new[] { "lifestyle", "personality" });
    }

    [Fact]
    public async Task ScoreCandidatesAsync_ServiceUnreachable_DegradesToEmpty()
    {
        var scorer = Create(new ThrowingHandler());

        var result = await scorer.ScoreCandidatesAsync(
            Guid.NewGuid(), [Guid.NewGuid()], Guid.NewGuid(), CancellationToken.None);

        result.Should().BeEmpty();
    }

    [Fact]
    public async Task ScoreCandidatesAsync_NoCandidates_SkipsCallAndReturnsEmpty()
    {
        // ThrowingHandler would blow up if the client made a request.
        var scorer = Create(new ThrowingHandler());

        var result = await scorer.ScoreCandidatesAsync(
            Guid.NewGuid(), [], Guid.NewGuid(), CancellationToken.None);

        result.Should().BeEmpty();
    }
}

public class HttpTextEmbedderTests
{
    [Fact]
    public async Task EmbedAsync_ReturnsEmbeddingVector()
    {
        var json = "{\"embedding\":[0.1,0.2,0.3]}";
        var embedder = new HttpTextEmbedder(
            new HttpClient(new StubHandler(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            })),
            Options.Create(new AiServiceSettings { BaseUrl = "http://ai-test" }));

        var result = await embedder.EmbedAsync("indie, Radiohead", CancellationToken.None);

        result.Should().Equal(0.1f, 0.2f, 0.3f);
    }
}

internal sealed class StubHandler(HttpResponseMessage response) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => Task.FromResult(response);
}

internal sealed class ThrowingHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
        => throw new HttpRequestException("AI service down");
}
