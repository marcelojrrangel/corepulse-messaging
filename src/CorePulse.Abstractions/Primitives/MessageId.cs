using System;
using System.Security.Cryptography;
using System.Text;

namespace CorePulse.Primitives
{
    /// <summary>
    /// Identidade única e fortemente tipada de uma mensagem CorePulse.
    /// </summary>
    public readonly struct MessageId : IEquatable<MessageId>
    {
        /// <summary>Valor binário (Guid) estável — determinístico quando gerado via <see cref="FromSource"/>.</summary>
        public Guid Value { get; }

        /// <summary>Fonte textual opcional usada para geração determinística.</summary>
        public string? Source { get; }

        private MessageId(Guid value, string? source)
        {
            Value = value;
            Source = source;
        }

        /// <summary>Cria um <see cref="MessageId"/> aleatório (não determinístico).</summary>
        public static MessageId NewGuid() => new MessageId(Guid.NewGuid(), null);

        /// <summary>
        /// Cria um <see cref="MessageId"/> determinístico a partir de uma fonte textual.
        /// Chamadas sucessivas com a mesma fonte produzem o mesmo <see cref="Value"/>.
        /// </summary>
        public static MessageId FromSource(string source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));

            var bytes = Encoding.UTF8.GetBytes(source);
            byte[] hash;
            using (var sha = SHA256.Create())
            {
                hash = sha.ComputeHash(bytes);
            }

            var guidBytes = new byte[16];
            Array.Copy(hash, guidBytes, 16);
            return new MessageId(new Guid(guidBytes), source);
        }

        /// <summary>Constrói a partir de um <see cref="Guid"/> existente.</summary>
        public static MessageId FromGuid(Guid value) => new MessageId(value, null);

        public static bool operator ==(MessageId left, MessageId right) => left.Equals(right);
        public static bool operator !=(MessageId left, MessageId right) => !left.Equals(right);

        public bool Equals(MessageId other) => Value.Equals(other.Value);

        public override bool Equals(object? obj) => obj is MessageId other && Equals(other);

        public override int GetHashCode() => Value.GetHashCode();

        /// <summary>Retorna a fonte textual quando presente, senão o Guid em formato "D".</summary>
        public override string ToString() => Source ?? Value.ToString("D");
    }
}