from app.scoring import metrics
from app.scoring.scorer import score_candidate


def _full(**overrides):
    base = {
        "sleep_schedule": 0, "wake_up_time": 0, "noise_tolerance": 0,
        "study_location": 0, "guest_frequency": 0, "smoking_habit": 0,
        "cleanliness_level": 1,
        "tipi_extraversion": 5, "tipi_agreeableness": 5, "tipi_conscientiousness": 5,
        "tipi_emotional_stability": 5, "tipi_openness": 5,
        "interest_slugs": ["music", "sport"],
        "embedding": None,
    }
    base.update(overrides)
    return base


def test_identical_full_profiles_score_high():
    # Agreeableness uses LEVEL (min), so a near-perfect score needs both members
    # genuinely high on it — identical-but-mediocre agreeableness caps the score.
    a = _full(tipi_agreeableness=7)
    result = score_candidate(a, dict(a), "cand-1")
    assert result.score > 0.99
    assert set(result.signals_used) == {"lifestyle", "personality", "interests"}


def test_contributions_sum_to_score():
    a = _full()
    b = _full(sleep_schedule=2, tipi_agreeableness=2, interest_slugs=["art"])
    r = score_candidate(a, b, "cand-2")
    present = [c for c in (r.lifestyle_contribution, r.personality_contribution,
                           r.interests_contribution, r.music_contribution) if c is not None]
    assert abs(sum(present) - r.score) < 1e-9


def test_graceful_degradation_single_signal_renormalises():
    # Only lifestyle is present for both -> its renormalised weight is 1, so the
    # final score equals the raw lifestyle similarity (not lifestyle * 0.45).
    a = {"sleep_schedule": 0, "cleanliness_level": 1}
    b = {"sleep_schedule": 2, "cleanliness_level": 1}
    r = score_candidate(a, b, "cand-3")
    assert r.signals_used == ["lifestyle"]
    assert r.score == metrics.lifestyle_similarity(a, b)


def test_no_usable_signals_scores_zero():
    r = score_candidate({}, {}, "cand-4")
    assert r.score == 0.0
    assert r.signals_used == []
    assert r.lifestyle_contribution == 0.0
