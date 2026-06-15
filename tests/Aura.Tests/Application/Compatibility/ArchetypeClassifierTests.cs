using Aura.Application.Compatibility;
using FluentAssertions;

namespace Aura.Tests.Application.Compatibility;

public class ArchetypeClassifierTests
{
    [Fact]
    public void Classify_IncompleteTipi_ReturnsNull()
    {
        ArchetypeClassifier.Classify(5m, 5m, 5m, null, 5m).Should().BeNull();
    }

    // TIPI values denormalised from each centroid (value * 6 + 1) must classify back
    // to that archetype, since a point sitting on a centroid is nearest to itself.
    [Theory]
    [InlineData(5.5084, 5.4592, 5.755, 4.3498, 5.5528, "organizat-calm")]
    [InlineData(4.3894, 4.9702, 4.6354, 2.5858, 5.3488, "retras-sensibil")]
    public void Classify_PointAtCentroid_ReturnsThatArchetype(
        double e, double a, double c, double es, double o, string expectedKey)
    {
        var result = ArchetypeClassifier.Classify(
            (decimal)e, (decimal)a, (decimal)c, (decimal)es, (decimal)o);

        result.Should().NotBeNull();
        result!.Key.Should().Be(expectedKey);
    }
}
