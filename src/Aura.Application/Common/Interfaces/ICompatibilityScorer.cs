namespace Aura.Application.Common.Interfaces;

// AI seam. Live implementation: HttpCompatibilityScorer (Aura.Infrastructure), which calls the
// Python AI service. NullCompatibilityScorer is the test double used by integration tests.
// The chosen implementation is invisible to call sites, the DTO, and the frontend.
public interface ICompatibilityScorer
{
    Task<List<CompatibilityScoreDto>> ScoreCandidatesAsync(
        Guid userId,
        IReadOnlyCollection<Guid> candidateUserIds,
        Guid periodId,
        CancellationToken cancellationToken);
}

public record CompatibilityScoreDto(
    Guid CandidateUserId,
    decimal Score,
    decimal LifestyleContribution,
    decimal? PersonalityContribution,
    decimal? SpotifyContribution,
    decimal? InterestsContribution,
    string[] SignalsUsed);
