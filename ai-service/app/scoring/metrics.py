"""Per-signal similarity metrics.

Each function returns a similarity in [0, 1], or None when the signal cannot be
computed for a pair because one of the two profiles is missing that section. The
caller (scorer) treats None as "signal absent" and degrades gracefully.
"""

import math

from .weights import PERSONALITY_TRAIT_WEIGHTS

# Lifestyle fields are mixed-type, so we use a Gower-style coefficient: each field
# contributes a per-field similarity, averaged over the fields BOTH answered.
# Ordinal habits are stored as 0..2 enums; study location is nominal; cleanliness
# is numeric on 1..5.
_ORDINAL_LIFESTYLE = (
    "sleep_schedule",
    "wake_up_time",
    "noise_tolerance",
    "guest_frequency",
    "smoking_habit",
)
_ORDINAL_RANGE = 2
_CLEANLINESS_RANGE = 4


def lifestyle_similarity(a: dict, b: dict) -> float | None:
    sims: list[float] = []

    for field in _ORDINAL_LIFESTYLE:
        va, vb = a.get(field), b.get(field)
        if va is not None and vb is not None:
            sims.append(1 - abs(va - vb) / _ORDINAL_RANGE)

    # Study location is nominal (room / campus / mixed): a match or it isn't.
    sa, sb = a.get("study_location"), b.get("study_location")
    if sa is not None and sb is not None:
        sims.append(1.0 if sa == sb else 0.0)

    ca, cb = a.get("cleanliness_level"), b.get("cleanliness_level")
    if ca is not None and cb is not None:
        sims.append(1 - abs(ca - cb) / _CLEANLINESS_RANGE)

    if not sims:
        return None
    return sum(sims) / len(sims)


def _norm_tipi(x: float) -> float:
    # TIPI traits are scored 1..7; normalise to 0..1.
    return (x - 1) / 6


_TRAIT_COLUMNS = {
    "agreeableness": "tipi_agreeableness",
    "conscientiousness": "tipi_conscientiousness",
    "extraversion": "tipi_extraversion",
    "emotional_stability": "tipi_emotional_stability",
    "openness": "tipi_openness",
}


def personality_similarity(a: dict, b: dict) -> float | None:
    """Per-trait blend over the traits both profiles answered.

    Agreeableness uses LEVEL — a pairing is only as harmonious as its less
    agreeable member, so we reward the minimum of the two. Every other trait uses
    SIMILARITY (1 - normalised distance): two tidy people or two messy people both
    coexist; the mismatch is what grates.
    """
    acc = 0.0
    total_w = 0.0

    for trait, column in _TRAIT_COLUMNS.items():
        va, vb = a.get(column), b.get(column)
        if va is None or vb is None:
            continue
        na, nb = _norm_tipi(va), _norm_tipi(vb)
        if trait == "agreeableness":
            sim = min(na, nb)
        else:
            sim = 1 - abs(na - nb)
        weight = PERSONALITY_TRAIT_WEIGHTS[trait]
        acc += weight * sim
        total_w += weight

    if total_w == 0:
        return None
    return acc / total_w


def interests_similarity(a_slugs, b_slugs) -> float | None:
    """Jaccard overlap of two interest-tag sets."""
    if not a_slugs or not b_slugs:
        return None
    sa, sb = set(a_slugs), set(b_slugs)
    union = sa | sb
    if not union:
        return None
    return len(sa & sb) / len(union)


def music_similarity(a_vec, b_vec) -> float | None:
    """Cosine over Spotify-taste embeddings, remapped from [-1, 1] to [0, 1].

    Embeddings are null unless the user connected Spotify and an embedding was
    computed, so in practice this signal is usually absent.
    """
    if a_vec is None or b_vec is None:
        return None

    dot = na = nb = 0.0
    for x, y in zip(a_vec, b_vec):
        dot += x * y
        na += x * x
        nb += y * y
    if na == 0 or nb == 0:
        return None

    cosine = dot / (math.sqrt(na) * math.sqrt(nb))
    return (cosine + 1) / 2
