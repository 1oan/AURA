"""Signal weights for the compatibility score.

The top-level weights are a reasoned prior (AHP / Saaty), NOT coefficients fitted
on labelled data — no labelled roommate-outcome dataset exists. They encode the
"necessity before bonus" ordering: conflict-avoidance (lifestyle) outranks
affinity (interests, music). Rationale and sources:
docs/research/2026-06-04-signals-decision-and-sources.md.
"""

SIGNAL_WEIGHTS = {
    "lifestyle": 0.45,
    "personality": 0.25,
    "interests": 0.20,
    "music": 0.10,
}

# Per-trait weights inside the personality signal. Proportional to the roommate
# effect sizes in Willis & Lane (2022) (|r|: agreeableness .18, extraversion .10,
# conscientiousness .10, neuroticism .02, openness .01), corroborated by an AHP
# pairwise prior. Agreeableness dominates; emotional stability (inverse of
# neuroticism) and openness stay small-but-nonzero — absence of evidence is not
# evidence of absence.
PERSONALITY_TRAIT_WEIGHTS = {
    "agreeableness": 0.44,
    "conscientiousness": 0.24,
    "extraversion": 0.24,
    "emotional_stability": 0.05,
    "openness": 0.03,
}
