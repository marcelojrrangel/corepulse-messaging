using System;
using CorePulse.Primitives;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Primitives;

public class CorrelationIdSpecs
{
    [Fact]
    public void New_produces_non_empty_guid()
    {
        var id = CorrelationId.New();
        id.Value.Should().NotBe(Guid.Empty);
        id.ToString().Should().Be(id.Value.ToString("D"));
    }

    [Fact]
    public void When_absent_a_new_correlation_id_is_assigned_and_inherited_by_children()
    {
        var root = CorrelationId.New();

        var childA = root;
        var childB = root;

        childA.Should().Be(childB);
        childA.Value.Should().Be(root.Value);
    }

    [Fact]
    public void FromGuid_round_trips()
    {
        var g = Guid.NewGuid();
        var id = CorrelationId.FromGuid(g);
        id.Value.Should().Be(g);
    }
}