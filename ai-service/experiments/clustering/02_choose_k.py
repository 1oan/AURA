"""Choose k: run K-Means for k=2..9 and report inertia (elbow method) and silhouette score. Save choose_k.png."""

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import pandas as pd
from sklearn.cluster import KMeans
from sklearn.metrics import silhouette_score

X = pd.read_csv("data/prepared_ocean.csv")

# Sample 5000 points for silhouette score calculation
# Silhouette score is O(n^2) so we don't want to run it on the full dataset.
# We use a fixed random seed for reproducibility.
X_sample = X.sample(n=5000, random_state=42)

k_values = range(2, 10)
inertias, silhouettes = [], []
for k in k_values:
    model = KMeans(n_clusters=k, random_state=42, n_init=10)
    model.fit(X)
    inertias.append(model.inertia_)
    sil = silhouette_score(X_sample, model.predict(X_sample))
    silhouettes.append(sil)
    print(f"k={k}:  inertia={model.inertia_:8.1f}   silhouette={sil:.3f}")

fig, (ax1, ax2) = plt.subplots(1, 2, figsize=(12, 5))
ax1.plot(list(k_values), inertias, "o-")
ax1.set_xlabel("k")
ax1.set_ylabel("inertie")
ax1.set_title("Metoda cotului")
ax1.grid(True, alpha=0.3)
ax2.plot(list(k_values), silhouettes, "o-", color="green")
ax2.set_xlabel("k")
ax2.set_ylabel("silhouette")
ax2.set_title("Scor silhouette")
ax2.grid(True, alpha=0.3)
plt.savefig("choose_k.png", dpi=120, bbox_inches="tight")
print("Salvat: choose_k.png")
