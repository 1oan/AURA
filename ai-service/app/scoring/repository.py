"""Reads profile + embedding rows straight from the tables the C# app owns via EF
Core. EF maps entities to quoted PascalCase identifiers, hence the quoting here.
"""

import json
import uuid

_PROFILE_QUERY = """
    SELECT p."UserId", p."SleepSchedule", p."WakeUpTime", p."NoiseTolerance",
           p."StudyLocation", p."GuestFrequency", p."SmokingHabit", p."CleanlinessLevel",
           p."TipiExtraversion", p."TipiAgreeableness", p."TipiConscientiousness",
           p."TipiEmotionalStability", p."TipiOpenness", p."InterestSlugs",
           e."Embedding"
    FROM "StudentProfiles" p
    LEFT JOIN "StudentEmbeddings" e ON e."UserId" = p."UserId"
    WHERE p."UserId" = ANY($1::uuid[])
"""


def _to_float(value):
    return float(value) if value is not None else None


def _row_to_profile(row) -> dict:
    interests = row["InterestSlugs"]
    if isinstance(interests, str):
        interests = json.loads(interests)

    return {
        "user_id": str(row["UserId"]),
        "sleep_schedule": row["SleepSchedule"],
        "wake_up_time": row["WakeUpTime"],
        "noise_tolerance": row["NoiseTolerance"],
        "study_location": row["StudyLocation"],
        "guest_frequency": row["GuestFrequency"],
        "smoking_habit": row["SmokingHabit"],
        "cleanliness_level": row["CleanlinessLevel"],
        "tipi_extraversion": _to_float(row["TipiExtraversion"]),
        "tipi_agreeableness": _to_float(row["TipiAgreeableness"]),
        "tipi_conscientiousness": _to_float(row["TipiConscientiousness"]),
        "tipi_emotional_stability": _to_float(row["TipiEmotionalStability"]),
        "tipi_openness": _to_float(row["TipiOpenness"]),
        "interest_slugs": interests or [],
        "embedding": row["Embedding"],
    }


async def fetch_profiles(pool, user_ids: list[str]) -> dict[str, dict]:
    """Returns {user_id: profile_dict} for the ids that have a StudentProfile row.
    Ids without a profile are simply absent from the result."""
    uuids = [uuid.UUID(uid) for uid in user_ids]
    async with pool.acquire() as conn:
        rows = await conn.fetch(_PROFILE_QUERY, uuids)
    return {str(row["UserId"]): _row_to_profile(row) for row in rows}
