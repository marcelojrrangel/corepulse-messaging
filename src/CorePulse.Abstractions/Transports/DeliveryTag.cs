using System;
using CorePulse.Primitives;

namespace CorePulse.Transports
{
    /// <summary>
    /// Etiqueta única gerada pelo transporte quando uma mensagem é recebida/produzida
    /// (ex.: RabbitMQ delivery tag, Kafka offset).
    /// </summary>
    public readonly struct DeliveryTag : IEquatable<DeliveryTag>
    {
        /// <summary>Valor textual da etiqueta (transporte específico).</summary>
        public string Value { get; }

        /// <summary>Valor numérico opcional (ex.: offset Kafka).</summary>
        public long? Sequence { get; }

        public DeliveryTag(string value, long? sequence = null)
        {
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Sequence = sequence;
        }

        public static bool operator ==(DeliveryTag left, DeliveryTag right) => left.Equals(right);
        public static bool operator !=(DeliveryTag left, DeliveryTag right) => !left.Equals(right);

        public bool Equals(DeliveryTag other) => string.Equals(Value, other.Value, StringComparison.Ordinal) && Sequence == other.Sequence;
        public override bool Equals(object? obj) => obj is DeliveryTag other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + (Value?.GetHashCode() ?? 0);
                h = h * 31 + (Sequence ?? 0).GetHashCode();
                return h;
            }
        }
        public override string ToString() => Sequence.HasValue ? $"{Value}@{Sequence}" : Value;
    }

    /// <summary>Recibo emitido após entrega ao broker (consultar confirmações).</summary>
    public readonly struct DeliveryReceipt : IEquatable<DeliveryReceipt>
    {
        /// <summary>Etiqueta de entrega atribuída pelo broker.</summary>
        public DeliveryTag Tag { get; }

        /// <summary>Se a entrega foi confirmada (publisher confirms).</summary>
        public bool Confirmed { get; }

        public DeliveryReceipt(DeliveryTag tag, bool confirmed)
        {
            Tag = tag;
            Confirmed = confirmed;
        }

        public static bool operator ==(DeliveryReceipt left, DeliveryReceipt right) => left.Equals(right);
        public static bool operator !=(DeliveryReceipt left, DeliveryReceipt right) => !left.Equals(right);

        public bool Equals(DeliveryReceipt other) => Tag.Equals(other.Tag) && Confirmed == other.Confirmed;
        public override bool Equals(object? obj) => obj is DeliveryReceipt other && Equals(other);
        public override int GetHashCode()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + Tag.GetHashCode();
                h = h * 31 + Confirmed.GetHashCode();
                return h;
            }
        }
    }
}