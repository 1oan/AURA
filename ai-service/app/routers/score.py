"""Scores a set of candidate roommates for one user. C# supplies the already
shortlisted candidate ids (filtered by period, dorm and gender); this endpoint
reads their profiles, computes the multi-signal score, and returns it. The field
names mirror the C# CompatibilityScoreDto (music is exposed as 'spotify')."""

from fastapi import APIRouter, Request
from pydantic import BaseModel

from app.scoring.repository import fetch_profiles
from app.scoring.scorer import score_candidate

router = APIRouter(prefix="/score", tags=["score"])


class ScoreRequest(BaseModel):
    user_id: str
    candidate_ids: list[str]
    period_id: str | None = None


class CandidateScore(BaseModel):
    candidate_user_id: str
    score: float
    lifestyle_contribution: float
    personality_contribution: float | None
    spotify_contribution: float | None
    interests_contribution: float | None
    signals_used: list[str]


def _empty(candidate_id: str) -> CandidateScore:
    return CandidateScore(
        candidate_user_id=candidate_id,
        score=0.0,
        lifestyle_contribution=0.0,
        personality_contribution=None,
        spotify_contribution=None,
        interests_contribution=None,
        signals_used=[],
    )


@router.post("", response_model=list[CandidateScore])
async def score(req: ScoreRequest, request: Request):
    pool = request.app.state.db_pool
    profiles = await fetch_profiles(pool, [req.user_id, *req.candidate_ids])
    target = profiles.get(req.user_id)

    results: list[CandidateScore] = []
    for candidate_id in req.candidate_ids:
        candidate = profiles.get(candidate_id)
        if target is None or candidate is None:
            results.append(_empty(candidate_id))
            continue
        scored = score_candidate(target, candidate, candidate_id)
        results.append(
            CandidateScore(
                candidate_user_id=scored.candidate_user_id,
                score=scored.score,
                lifestyle_contribution=scored.lifestyle_contribution,
                personality_contribution=scored.personality_contribution,
                spotify_contribution=scored.music_contribution,
                interests_contribution=scored.interests_contribution,
                signals_used=scored.signals_used,
            )
        )
    return results
