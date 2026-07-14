using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CorePulse.Primitives
{
    /// <summary>
    /// Conversor JSON para <see cref="Headers"/>: serializa como objeto JSON plano
    /// (chave-valor string) e desserializa via <see cref="HeadersBuilder"/>.
    /// </summary>
    public sealed class HeadersJsonConverter : JsonConverter<Headers>
    {
        /// <inheritdoc />
        public override Headers? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.Null) return null;

            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException($"Esperado StartObject para Headers, recebido {reader.TokenType}.");
            }

            var builder = new HeadersBuilder();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    throw new JsonException($"Esperado PropertyName em Headers, recebido {reader.TokenType}.");
                }

                var key = reader.GetString()!;
                if (!reader.Read()) throw new JsonException("Token de valor ausente para header.");

                string value;
                switch (reader.TokenType)
                {
                    case JsonTokenType.String:
                        value = reader.GetString() ?? string.Empty;
                        break;
                    case JsonTokenType.Null:
                        value = string.Empty;
                        break;
                    case JsonTokenType.True:
                        value = "true";
                        break;
                    case JsonTokenType.False:
                        value = "false";
                        break;
                    case JsonTokenType.Number:
                        value = reader.GetDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new JsonException($"Tipo de token {reader.TokenType} não suportado para valor de Header.");
                }

                builder.Add(key, value);
            }

            return builder.Build();
        }

        /// <inheritdoc />
        public override void Write(Utf8JsonWriter writer, Headers value, JsonSerializerOptions options)
        {
            if (value is null)
            {
                writer.WriteNullValue();
                return;
            }

            writer.WriteStartObject();
            foreach (var kv in value)
            {
                writer.WriteString(kv.Key, kv.Value);
            }
            writer.WriteEndObject();
        }
    }
}