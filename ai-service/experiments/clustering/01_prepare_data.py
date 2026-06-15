"""Prepare Big Five Data for clustering."""

import pandas as pd

df = pd.read_csv("data/big_five_scores.csv")

df["emotional_stability_score"] = 1 - df["neuroticism_score"]

ocean_columns = [
    "extraversion_score",
    "agreeable_score",
    "conscientiousness_score",
    "emotional_stability_score",
    "openness_score",
]
X = df[ocean_columns]

X.to_csv("data/prepared_ocean.csv", index=False)
print(f"Date pregatite: {X.shape[0]} oameni, {X.shape[1]} trăsături -> data/prepared_ocean.csv")
