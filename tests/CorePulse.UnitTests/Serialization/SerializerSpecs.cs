using CorePulse.Contracts;
using CorePulse.Core.Serialization;
using CorePulse.Serialization;
using FluentAssertions;
using Xunit;

namespace CorePulse.UnitTests.Serialization;

public sealed record TestEvent(string Name, int Value) : Message, IEvent;

public class SerializerSpecs
{
    private readonly ISerializer _sut = new SystemTextJsonSerializer();

    [Fact]
    public void Serialize_deserializa_mensagem_corretamente()
    {
        var original = new TestEvent("test", 42);

        var bytes = _sut.Serialize(original);
        var deserialized = _sut.Deserialize<TestEvent>(bytes);

        deserialized.Name.Should().Be(original.Name);
        deserialized.Value.Should().Be(original.Value);
    }

    [Fact]
    public void Serialize_deserializa_via_Type()
    {
        var original = new TestEvent("hello", 99);

        var bytes = _sut.Serialize(original);
        var deserialized = _sut.Deserialize(bytes, typeof(TestEvent));

        deserialized.Should().BeOfType<TestEvent>();
        var typed = (TestEvent)deserialized;
        typed.Name.Should().Be("hello");
        typed.Value.Should().Be(99);
    }

    [Fact]
    public void Serialize_produz_json_valido()
    {
        var msg = new TestEvent("json-test", 7);
        var bytes = _sut.Serialize(msg);
        var json = System.Text.Encoding.UTF8.GetString(bytes);

        json.Should().Contain("name").And.Contain("value");
        json.Should().Contain("json-test");
    }

    [Fact]
    public void Deserialize_null_json_lanca_excecao()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("null");

        var act = () => _sut.Deserialize(bytes, typeof(TestEvent));
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Deserialize_generico_null_json_lanca_excecao()
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes("null");

        var act = () => _sut.Deserialize<TestEvent>(bytes);
        act.Should().Throw<InvalidOperationException>();
    }
}
