using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace CorePulse.Primitives
{
    /// <summary>
    /// Coleção imutável e case-sensitive de cabeçalhos de mensagem CorePulse.
    /// Use <see cref="HeadersBuilder"/> para construir; chaves duplicadas lançam <see cref="ArgumentException"/>.
    /// </summary>
    [SuppressMessage("Design", "CA1710:IdentifiersShouldHaveCorrectSuffix",
        Justification = "Nome 'Headers' é idiomático em frameworks de mensageria (MassTransit/NServiceBus).")]
    [JsonConverter(typeof(HeadersJsonConverter))]
    public sealed class Headers : IReadOnlyDictionary<string, string>
    {
        private static readonly Headers _empty = new Headers(new Dictionary<string, string>(0, StringComparer.Ordinal));

        private readonly Dictionary<string, string> _values;

        internal Headers(Dictionary<string, string> values) => _values = values;

        /// <summary>Instância vazia para uso idiomático (<c>Headers.Empty</c>).</summary>
        public static Headers Empty => _empty;

        /// <summary>Cria um <see cref="Headers"/> a partir de um dicionário mutável (cópia interna).</summary>
        public static Headers FromDictionary(Dictionary<string, string> values)
            => new Headers(new Dictionary<string, string>(values ?? new Dictionary<string, string>(), StringComparer.Ordinal));

        /// <inheritdoc />
        public string this[string key]
        {
            get
            {
                if (key is null) throw new ArgumentNullException(nameof(key));
                if (_values.TryGetValue(key, out var value)) return value;
                throw new KeyNotFoundException($"Header '{key}' not found. Use GetOrNull(key) for safe access.");
            }
        }

        /// <summary>Retorna o valor ou null quando ausente (case-sensitive).</summary>
        public string? GetOrNull(string key)
        {
            if (key is null) throw new ArgumentNullException(nameof(key));
            return _values.TryGetValue(key, out var value) ? value : null;
        }

        public IEnumerable<string> Keys => _values.Keys;
        public IEnumerable<string> Values => _values.Values;
        public int Count => _values.Count;

        public bool ContainsKey(string key) => _values.ContainsKey(key);
        public bool TryGetValue(string key, out string value) => _values.TryGetValue(key, out value!);
        public IEnumerator<KeyValuePair<string, string>> GetEnumerator() => _values.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => ((IEnumerable)_values).GetEnumerator();
    }
}