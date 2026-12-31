// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Text.Json;
using System.Text.Json.Serialization;

namespace FiveHourLimit.Core.Rules;

public enum ParameterKind
{
    /// <summary>A length of time, entered in minutes.</summary>
    DurationMinutes,

    /// <summary>A clock time of day, stored as minutes since midnight.</summary>
    TimeOfDay
}

public sealed record ParameterField(string Key, ParameterKind Kind, int Min, int Max, int DefaultValue)
{
    public const int MaxDurationMinutes = 30 * 24 * 60;

    public static ParameterField Duration(string key, int defaultMinutes, int min = 1, int max = MaxDurationMinutes) =>
        new(key, ParameterKind.DurationMinutes, min, max, defaultMinutes);

    public static ParameterField TimeOfDay(string key, int defaultMinute) =>
        new(key, ParameterKind.TimeOfDay, 0, 24 * 60 - 1, defaultMinute);

    public bool Contains(int value) => value >= Min && value <= Max;
}

/// <summary>
/// Type-specific rule parameters. Stored as a JSON object so a new rule type needs no storage change.
/// </summary>
[JsonConverter(typeof(RuleParametersJsonConverter))]
public sealed class RuleParameters
{
    private readonly Dictionary<string, int> _values;

    public static readonly RuleParameters Empty = new(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase));

    public RuleParameters() : this(new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase))
    {
    }

    private RuleParameters(Dictionary<string, int> values) => _values = values;

    public int Get(ParameterField field) =>
        _values.TryGetValue(field.Key, out var value) ? Math.Clamp(value, field.Min, field.Max) : field.DefaultValue;

    public void Set(string key, int value) => _values[key] = value;

    public void Set(ParameterField field, int value) => _values[field.Key] = value;

    public IReadOnlyDictionary<string, int> Values => _values;

    public static RuleParameters FromValues(IEnumerable<KeyValuePair<string, int>> values)
    {
        var parameters = new RuleParameters();
        foreach (var pair in values)
        {
            parameters._values[pair.Key] = pair.Value;
        }

        return parameters;
    }

    public RuleParameters Clone() => FromValues(_values);

    internal sealed class RuleParametersJsonConverter : JsonConverter<RuleParameters>
    {
        public override RuleParameters Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var parameters = new RuleParameters();
            if (reader.TokenType != JsonTokenType.StartObject)
            {
                throw new JsonException("Rule parameters must be a JSON object.");
            }

            while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
            {
                if (reader.TokenType != JsonTokenType.PropertyName)
                {
                    continue;
                }

                var key = reader.GetString()!;
                reader.Read();
                if (reader.TokenType != JsonTokenType.Number || !reader.TryGetInt32(out var value))
                {
                    throw new JsonException($"Rule parameter '{key}' must be an integer.");
                }

                parameters._values[key] = value;
            }

            return parameters;
        }

        public override void Write(Utf8JsonWriter writer, RuleParameters value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var pair in value._values)
            {
                writer.WriteNumber(pair.Key, pair.Value);
            }

            writer.WriteEndObject();
        }
    }
}
