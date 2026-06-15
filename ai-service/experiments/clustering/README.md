# Antrenarea arhetipurilor de personalitate (offline)

Analiza prin care au fost descoperite cele patru arhetipuri de personalitate
folosite de modulul de potrivire din AURA. Rulează separat de aplicație și
produce `archetypes.json`, ai cărui centroizi sunt apoi livrați aplicației prin
`src/Aura.Application/Compatibility/ArchetypeClassifier.cs` (atribuire
nearest-centroid).

## Date

Set public Big Five (automoto, licență MIT):
<https://github.com/automoto/big-five-data>

Descarcă `big_five_scores.csv` în `data/`. Conținutul folderului `data/` nu este
versionat (fișiere mari, disponibile public la sursa de mai sus).

## Pipeline (în ordine)

| Pas | Script | Ce face |
|-----|--------|---------|
| 1 | `01_prepare_data.py` | inversează neuroticismul în stabilitate emoțională, selectează cele cinci coloane OCEAN, salvează `data/prepared_ocean.csv` |
| 2 | `02_choose_k.py` | inerția (metoda cotului) și silhouette pentru k = 2..9 |
| 3 | `03_compare_k.py` | profilul arhetipurilor pentru k = 2, 3, 4, 5 |
| 4 | `04_cluster_k4.py` | clusterizarea finală k = 4, nume derivate automat, harta PCA |
| 5 | `05_validate.py` | silhouette, Davies-Bouldin, Calinski-Harabasz, stabilitate |
| 6 | `06_pca_variance.py` | variația explicată de componentele PCA |
| 7 | `07_export_centroids.py` | exportă centroizii în `archetypes.json` |

Rezultatele incluse: `archetypes.json` (modelul exportat) și
`validation_results.txt` (metricile de validare).

## Rulare

```bash
python -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt
python 01_prepare_data.py   # apoi 02, 03, ... în ordine
```

Toate scripturile folosesc `random_state=42`, deci rezultatele sunt reproductibile.
