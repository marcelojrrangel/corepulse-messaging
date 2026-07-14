using System;

namespace CorePulse.Primitives
{
    /// <summary>
    /// Identificador de correlação (cascata) entre operações de mensageria.
    /// </summary>
    public readonly struct CorrelationId : IEquatable<CorrelationId>
    {
        /// <summary>Valor binário do identificador.</summary>
        public Guid Value { get; }

        private CorrelationId(Guid value) => Value = value;

        /// <summary>Cria um novo <see cref="CorrelationId"/> aleatório.</summary>
        public static CorrelationId New() => new CorrelationId(Guid.NewGuid());

        /// <summary>Constrói a partir de Guid existente.</summary>
        public static CorrelationId FromGuid(Guid value) => new CorrelationId(value);

        public static bool operator ==(CorrelationId left, CorrelationId right) => left.Equals(right);
        public static bool operator !=(CorrelationId left, CorrelationId right) => !left.Equals(right);

        public bool Equals(CorrelationId other) => Value.Equals(other.Value);
        public override bool Equals(object? obj) => obj is CorrelationId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString("D");
    }
}