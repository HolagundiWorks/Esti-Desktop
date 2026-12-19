using Esti.Domain;
using Xunit;

namespace Esti.Infrastructure.Tests;

/// <summary>Every unit on a shipped works rate must map to a measurement template. Resource-only units (bag, hr, t.km) are priced as components, not measured.</summary>
public sealed class SorUnitProbeTests
{
    [Theory]
    [InlineData("m2")][InlineData("m3")][InlineData("m²")][InlineData("m³")][InlineData("Nos.")][InlineData("Nos")]
    [InlineData("unit")][InlineData("100 kg")][InlineData("kl")][InlineData("l")][InlineData("cm")][InlineData("pair")]
    [InlineData("each")][InlineData("kg")][InlineData("t")][InlineData("m")]
    public void WorksRateUnitsHaveATemplate(string unit) =>
        Assert.NotEmpty(MeasurementTemplate.ForRateUnit(unit));
}
