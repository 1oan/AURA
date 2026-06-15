using Aura.Application.Profile.Common;

namespace Aura.Application.Compatibility;

public static class ArchetypeClassifier
{
    // The four personality archetypes from the K-Means model trained on 307,313 real
    // Big Five profiles (k=4; see ai-service/experiments/clustering, exported by
    // 07_export_centroids.py). Centroids live in the normalised 0..1 space, ordered
    // [extraversion, agreeableness, conscientiousness, emotional_stability, openness].
    // Training stays offline in Python; these shipped centroids drive nearest-centroid
    // assignment. The grouping is descriptive segmentation, not a claim that personality
    // "types" are real.
    private static readonly Archetype[] Archetypes =
    [
        new("retras-organizat", "Retras + Organizat",
            "Reserved and organized — you recharge in calm, keep things tidy, and prefer steady routines to a busy social scene.",
            [0.6078, 0.7168, 0.751, 0.4257, 0.6902]),
        new("retras-sensibil", "Retras + Sensibil",
            "Reserved and sensitive — you value quiet and depth and feel things keenly; a calm, low-drama space suits you best.",
            [0.5649, 0.6617, 0.6059, 0.2643, 0.7248]),
        new("sociabil-spontan", "Sociabil + Spontan",
            "Sociable and spontaneous — outgoing and easygoing, you like an open, lively home and go with the flow.",
            [0.7398, 0.6581, 0.6365, 0.4164, 0.7608]),
        new("organizat-calm", "Organizat + Calm",
            "Organized and even-keeled — dependable and steady, you keep a tidy space and stay calm under pressure.",
            [0.7514, 0.7432, 0.7925, 0.5583, 0.7588]),
    ];

    public static ArchetypeDto? Classify(
        decimal? extraversion,
        decimal? agreeableness,
        decimal? conscientiousness,
        decimal? emotionalStability,
        decimal? openness)
    {
        if (extraversion is null || agreeableness is null || conscientiousness is null
            || emotionalStability is null || openness is null)
            return null;

        double[] point =
        [
            Normalize(extraversion.Value),
            Normalize(agreeableness.Value),
            Normalize(conscientiousness.Value),
            Normalize(emotionalStability.Value),
            Normalize(openness.Value),
        ];

        var best = Archetypes[0];
        var bestDistance = double.MaxValue;
        foreach (var archetype in Archetypes)
        {
            var distance = SquaredDistance(point, archetype.Centroid);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = archetype;
            }
        }

        return new ArchetypeDto(best.Key, best.Name, best.Description);
    }

    // TIPI traits are scored 1..7; the centroids live in 0..1 space.
    private static double Normalize(decimal score) => ((double)score - 1) / 6;

    private static double SquaredDistance(double[] a, double[] b)
    {
        var sum = 0.0;
        for (var i = 0; i < a.Length; i++)
        {
            var diff = a[i] - b[i];
            sum += diff * diff;
        }
        return sum;
    }

    private sealed record Archetype(string Key, string Name, string Description, double[] Centroid);
}
