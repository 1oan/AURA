"""Export the trained model: run the same k=4 clustering as in 04_cluster_k4.py and save
the four centroids and their derived names in archetypes.json. These centroids are
delivered to the AURA app, which assigns each student the closest archetype (nearest-centroid)."""

import json

import numpy as np
import pandas as pd
from sklearn.cluster import KMeans

X = pd.read_csv("data/prepared_ocean.csv")
traits = ["extraversion", "agreeableness", "conscientiousness",
          "emotional_stability", "openness"]
high = {"extraversion": "Sociabil", "agreeableness": "Cald",
        "conscientiousness": "Organizat", "emotional_stability": "Calm",
        "openness": "Deschis"}
low = {"extraversion": "Retras", "agreeableness": "Critic",
       "conscientiousness": "Spontan", "emotional_stability": "Sensibil",
       "openness": "Practic"}

model = KMeans(n_clusters=4, random_state=42, n_init=10)
groups = model.fit_predict(X)
centers = model.cluster_centers_
global_mean = X.mean().values
sizes = pd.Series(groups).value_counts().sort_index()


def label(center):
    dev = center - global_mean
    top = np.argsort(np.abs(dev))[::-1][:2]
    return " + ".join(high[traits[i]] if dev[i] > 0 else low[traits[i]]
                      for i in sorted(top))


payload = {
    "traits": traits,
    "global_mean": [round(float(m), 4) for m in global_mean],
    "archetypes": [
        {"name": label(centers[i]), "size": int(sizes[i]),
         "centroid": [round(float(v), 4) for v in centers[i]]}
        for i in range(4)
    ],
}
with open("archetypes.json", "w", encoding="utf-8") as f:
    json.dump(payload, f, indent=2, ensure_ascii=False)
print(json.dumps(payload, indent=2, ensure_ascii=False))
