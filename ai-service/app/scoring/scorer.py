"""Late-fusion scorer with graceful degradation.

For each pair we compute only the signals both profiles provide, then renormalise
their weights so the final score stays in [0, 1] regardless of which signals are
present. A candidate with no usable signals scores 0.
"""

from dataclasses import dataclass

from . import metrics
from .weights import SIGNAL_WEIGHTS


@dataclass
class ScoredCandidate:
    candidate_user_id: str
    score: float
    lifestyle_contribution: float
    personality_contribution: float | None
    music_contribution: float | None
    interests_contribution: float | None
    signals_used: list[str]


def _pair_signals(target: dict, candidate: dict) -> dict[str, float]:
    sims: dict[str, float] = {}

    lifestyle = metrics.lifestyle_similarity(target, candidate)
    if lifestyle is not None:
        sims["lifestyle"] = lifestyle

    personality = metrics.personality_similarity(target, candidate)
    if personality is not None:
        sims["personality"] = personality

    interests = metrics.interests_similarity(
        target.get("interest_slugs"), candidate.get("interest_slugs")
    )
    if interests is not None:
        sims["interests"] = interests

    music = metrics.music_similarity(target.get("embedding"), candidate.get("embedding"))
    if music is not None:
        sims["music"] = music

    return sims


def score_candidate(target: dict, candidate: dict, candidate_user_id: str) -> ScoredCandidate:
    sims = _pair_signals(target, candidate)
    contributions: dict[str, float | None] = {signal: None for signal in SIGNAL_WEIGHTS}

    if not sims:
        return ScoredCandidate(candidate_user_id, 0.0, 0.0, None, None, None, [])

    total_weight = sum(SIGNAL_WEIGHTS[signal] for signal in sims)
    score = 0.0
    for signal, similarity in sims.items():
        contribution = (SIGNAL_WEIGHTS[signal] / total_weight) * similarity
        contributions[signal] = contribution
        score += contribution

    return ScoredCandidate(
        candidate_user_id=candidate_user_id,
        score=score,
        lifestyle_contribution=contributions["lifestyle"] or 0.0,
        personality_contribution=contributions["personality"],
        music_contribution=contributions["music"],
        interests_contribution=contributions["interests"],
        signals_used=list(sims.keys()),
    )
