"""Explained variance of each PCA component on the five traits. The first two components
give the percentage preserved by the 2D map in 04_cluster_k4.py."""

import pandas as pd
from sklearn.decomposition import PCA

X = pd.read_csv("data/prepared_ocean.csv").values

pca = PCA(n_components=5, random_state=42)
pca.fit(X)
ratios = pca.explained_variance_ratio_

print("Variatie explicata pe componenta:")
cumulative = 0
for i, r in enumerate(ratios, start=1):
    cumulative += r
    print(f"  Componenta {i}: {r * 100:5.1f}%   (cumulat: {cumulative * 100:5.1f}%)")
print(f"\nPrimele 2 componente: {ratios[:2].sum() * 100:.1f}%")
