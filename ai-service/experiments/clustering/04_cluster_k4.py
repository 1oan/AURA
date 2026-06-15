"""Final clustering with k=4: run K-Means, automatically derive each archetype's name
from the two traits with the largest deviation from the population mean, and draw
the PCA map. Save as clusters_k4.png."""

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import pandas as pd
from sklearn.cluster import KMeans
from sklearn.decomposition import PCA

X = pd.read_csv("data/prepared_ocean.csv")
traits = ["Extraversiune", "Agreabilitate", "Conștiinciozitate",
          "Stabilitate em.", "Deschidere"]
high = {"Extraversiune": "Sociabil", "Agreabilitate": "Cald",
        "Conștiinciozitate": "Organizat", "Stabilitate em.": "Calm",
        "Deschidere": "Deschis"}
low = {"Extraversiune": "Retras", "Agreabilitate": "Critic",
       "Conștiinciozitate": "Spontan", "Stabilitate em.": "Sensibil",
       "Deschidere": "Practic"}

model = KMeans(n_clusters=4, random_state=42, n_init=10)
groups = model.fit_predict(X)
centers = model.cluster_centers_
global_mean = X.mean().values


def label(center):
    # name = the two traits that deviate most from the global mean
    dev = center - global_mean
    top = np.argsort(np.abs(dev))[::-1][:2]
    return " + ".join(high[traits[i]] if dev[i] > 0 else low[traits[i]]
                      for i in sorted(top))


names = [label(c) for c in centers]
sizes = pd.Series(groups).value_counts().sort_index()

pca = PCA(n_components=2, random_state=42)
X_2d = pca.fit_transform(X.values)
centers_2d = pca.transform(centers)

rng = np.random.RandomState(42)
idx = rng.choice(len(X), size=6000, replace=False)

plt.figure(figsize=(11, 9))
colors = plt.cm.tab10(np.linspace(0, 1, 4))
for i in range(4):
    pts = idx[groups[idx] == i]
    plt.scatter(X_2d[pts, 0], X_2d[pts, 1], color=colors[i], s=10, alpha=0.45,
                label=f"{names[i]}  (n={sizes[i]:,})")
plt.scatter(centers_2d[:, 0], centers_2d[:, 1], c="black", marker="X", s=300, edgecolors="white")
plt.title("Patru arhetipuri de personalitate pe 307.313 oameni")
plt.xlabel("componenta principală 1")
plt.ylabel("componenta principală 2")
plt.legend(loc="upper right", framealpha=0.9)
plt.grid(True, alpha=0.2)
plt.savefig("clusters_k4.png", dpi=130, bbox_inches="tight")

print("Profilul celor 4 arhetipuri:")
print(f"{'arhetip':28} {'n':>8}  " + "  ".join(f"{t[:6]:>6}" for t in traits))
for i in range(4):
    values = "  ".join(f"{v:6.2f}" for v in centers[i])
    print(f"{names[i]:28} {sizes[i]:>8}  {values}")
print("Salvat: clusters_k4.png")
