"""Validation of archetypes (k=4): internal cluster quality (silhouette, Davies-Bouldin,
Calinski-Harabasz) and stability (the same archetypes reappear on two independent halves of the data)."""

import numpy as np
import pandas as pd
from sklearn.cluster import KMeans
from sklearn.metrics import (silhouette_score, davies_bouldin_score,
                             calinski_harabasz_score)

X = pd.read_csv("data/prepared_ocean.csv").values
K = 4

# --- Internal cluster quality ---
model = KMeans(n_clusters=K, random_state=42, n_init=10)
groups = model.fit_predict(X)

rng = np.random.RandomState(42)
sample = rng.choice(len(X), size=5000, replace=False) # silhouette is expensive, so we sample a subset of the data

sil = silhouette_score(X[sample], groups[sample])
db = davies_bouldin_score(X, groups)
ch = calinski_harabasz_score(X, groups)
print("=== Calitatea gruparii (k=4) ===")
print(f"  Silhouette        : {sil:.3f}")
print(f"  Davies-Bouldin    : {db:.3f}")
print(f"  Calinski-Harabasz : {ch:,.0f}")

# --- Stability: two independent halves, compare the centers ---
order = rng.permutation(len(X))
half1, half2 = X[order[:len(X) // 2]], X[order[len(X) // 2:]]
m1 = KMeans(n_clusters=K, random_state=1, n_init=10).fit(half1)
m2 = KMeans(n_clusters=K, random_state=2, n_init=10).fit(half2)

# k-means numbers clusters arbitrarily, so we match each center to the closest one
# in the other half and measure the Euclidean distance.
distances = [np.linalg.norm(m2.cluster_centers_ - c, axis=1).min()
             for c in m1.cluster_centers_]
print("\n=== Stabilitatea (2 jumătăți independente) ===")
print(f"  Distanța medie între arhetipuri: {np.mean(distances):.4f}  (scala trăsăturilor 0-1)")
