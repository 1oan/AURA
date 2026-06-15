from app.scoring import metrics


def _lifestyle(**overrides):
    base = {
        "sleep_schedule": 0,
        "wake_up_time": 0,
        "noise_tolerance": 0,
        "study_location": 0,
        "guest_frequency": 0,
        "smoking_habit": 0,
        "cleanliness_level": 1,
    }
    base.update(overrides)
    return base


def test_lifestyle_identical_profiles_score_one():
    a = _lifestyle()
    assert metrics.lifestyle_similarity(a, dict(a)) == 1.0


def test_lifestyle_single_ordinal_mismatch_averages_in():
    a = _lifestyle()
    b = _lifestyle(sleep_schedule=2)  # max ordinal distance on one of seven fields
    assert metrics.lifestyle_similarity(a, b) == 6 / 7


def test_lifestyle_only_shared_fields_count():
    a = {"sleep_schedule": 0}
    b = {"sleep_schedule": 2, "cleanliness_level": 5}  # only sleep_schedule overlaps
    assert metrics.lifestyle_similarity(a, b) == 0.0


def test_lifestyle_returns_none_when_no_overlap():
    assert metrics.lifestyle_similarity({"sleep_schedule": 0}, {"cleanliness_level": 3}) is None


def test_personality_identical_is_one():
    a = {f"tipi_{t}": 7 for t in
         ["extraversion", "agreeableness", "conscientiousness", "emotional_stability", "openness"]}
    assert metrics.personality_similarity(a, dict(a)) == 1.0


def test_personality_agreeableness_uses_level_not_distance():
    # Same distance on agreeableness, but LEVEL rewards both-high, so high+high
    # must beat low+low even though both pairs are "identical" in distance terms.
    high = {"tipi_agreeableness": 7}
    low = {"tipi_agreeableness": 1}
    assert metrics.personality_similarity(high, dict(high)) > metrics.personality_similarity(low, dict(low))


def test_personality_returns_none_without_tipi():
    assert metrics.personality_similarity({}, {}) is None


def test_interests_jaccard():
    assert metrics.interests_similarity(["music", "sport"], ["sport", "art"]) == 1 / 3


def test_interests_none_when_either_empty():
    assert metrics.interests_similarity([], ["sport"]) is None


def test_music_identical_vectors_is_one():
    assert metrics.music_similarity([1.0, 2.0, 3.0], [1.0, 2.0, 3.0]) == 1.0


def test_music_orthogonal_maps_to_half():
    assert metrics.music_similarity([1.0, 0.0], [0.0, 1.0]) == 0.5


def test_music_none_when_missing():
    assert metrics.music_similarity(None, [1.0]) is None
