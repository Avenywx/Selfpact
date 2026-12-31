// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Text.Json;
using System.Text.Json.Serialization;
using FiveHourLimit.Core.Services;

namespace FiveHourLimit.Core.Storage;

/// <summary>Loads and saves one JSON document, replacing the file atomically.</summary>
public sealed class JsonFileStore<T>
    where T : class, new()
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _path;
    private readonly Lock _gate = new();

    public JsonFileStore(string path) => _path = path;

    public T Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
            {
                return new T();
            }

            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(_path), Options) ?? new T();
            }
            catch (Exception exception)
            {
                Log.Error($"Could not read {_path}; keeping the damaged file aside.", exception);
                File.Move(_path, $"{_path}.damaged-{DateTime.Now:yyyyMMddHHmmss}", overwrite: true);
                return new T();
            }
        }
    }

    public void Save(T value)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(value, Options));
            File.Move(temporary, _path, overwrite: true);
        }
    }
}
