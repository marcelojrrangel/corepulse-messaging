using System;
using CorePulse.Primitives;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Primitives;

public class MessageIdSpecs
{
    [Fact]
    public void FromSource_same_input_produces_equal_value_and_tostring_returns_source()
    {
        var a = MessageId.FromSource("ord-42");
        var b = MessageId.FromSource("ord-42");

        a.Should().Be(b);
        a.Value.Should().Be(b.Value);
        a.ToString().Should().Be("ord-42");
    }

    [Fact]
    public void FromSource_different_input_produces_different_value()
    {
        var a = MessageId.FromSource("ord-42");
        var b = MessageId.FromSource("ord-43");

        a.Should().NotBe(b);
        a.Value.Should().NotBe(b.Value);
    }

    [Fact]
    public void NewGuid_produces_distinct_values_and_exposes_underlying_guid()
    {
        var a = MessageId.NewGuid();
        var b = MessageId.NewGuid();

        a.Should().NotBe(b);
        a.Value.Should().NotBe(Guid.Empty);
        b.Value.Should().NotBe(Guid.Empty);
        a.Source.Should().BeNull();
        a.ToString().Should().Be(a.Value.ToString("D"));
    }

    [Fact]
    public void FromGuid_round_trips_to_string_D_format()
    {
        var g = Guid.NewGuid();
        var id = MessageId.FromGuid(g);

        id.Value.Should().Be(g);
        id.ToString().Should().Be(g.ToString("D"));
    }

    [Fact]
    public void Equality_operators_and_gethashcode_behave_consistently()
    {
        var a = MessageId.FromSource("x");
        var b = MessageId.FromSource("x");
        var c = MessageId.FromSource("y");

        (a == b).Should().BeTrue();
        (a != c).Should().BeTrue();
        a.GetHashCode().Should().Be(b.GetHashCode());
        a.Equals(b).Should().BeTrue();
        a.Equals((object?)c).Should().BeFalse();
        a.Equals((object?)null).Should().BeFalse();
    }

    [Fact]
    public void FromSource_null_throws_ArgumentNullException()
    {
        var act = () => MessageId.FromSource(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}