
"""Compare archetypes for k=2,3,4,5: for each k print the centers
(means on the five traits) and the size of each group, as a basis 
for choosing k from an interpretive perspective."""


import pandas as pd
from sklearn.cluster import KMeans

X = pd.read_csv("data/prepared_ocean.csv")
trait_labels = ["Extrav", "Agreab", "Conșt", "StabEm", "Deschid"]

for k in [2, 3, 4, 5]:
    print("\n" + "=" * 60)
    print(f"  k = {k} arhetipuri")
    print("=" * 60)
    model = KMeans(n_clusters=k, random_state=42, n_init=10)
    groups = model.fit_predict(X)
    sizes = pd.Series(groups).value_counts().sort_index()
    print(f"{'grup':>5} {'n':>8}  " + "  ".join(f"{t:>7}" for t in trait_labels))
    for i, center in enumerate(model.cluster_centers_):
        values = "  ".join(f"{v:7.2f}" for v in center)
        print(f"{i:>5} {sizes[i]:>8}  {values}")
