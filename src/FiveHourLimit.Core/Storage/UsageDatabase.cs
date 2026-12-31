// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Globalization;
using FiveHourLimit.Core.Models;
using Microsoft.Data.Sqlite;

namespace FiveHourLimit.Core.Storage;

/// <summary>Foreground usage segments and time exemptions. Timestamps are stored as UTC ISO-8601 text.</summary>
public sealed class UsageDatabase
{
    private readonly string _connectionString;

    public UsageDatabase(string path)
    {
        _connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        EnsureSchema();
    }

    public void EnsureSchema()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode = WAL;

            CREATE TABLE IF NOT EXISTS usage (
                id        INTEGER PRIMARY KEY AUTOINCREMENT,
                exe       TEXT NOT NULL,
                start_utc TEXT NOT NULL,
                end_utc   TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_usage_end ON usage (end_utc);
            CREATE INDEX IF NOT EXISTS ix_usage_exe ON usage (exe);

            CREATE TABLE IF NOT EXISTS exemption (
                id        INTEGER PRIMARY KEY AUTOINCREMENT,
                kind      TEXT NOT NULL,
                rule_id   TEXT NULL,
                exe       TEXT NULL,
                start_utc TEXT NOT NULL,
                end_utc   TEXT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_exemption_rule ON exemption (rule_id);
            CREATE INDEX IF NOT EXISTS ix_exemption_exe ON exemption (exe);
            """;
        command.ExecuteNonQuery();
    }

    public List<UsageSegment> LoadUsageSince(DateTimeOffset cutoff)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, exe, start_utc, end_utc FROM usage WHERE end_utc >= $cutoff ORDER BY start_utc";
        command.Parameters.AddWithValue("$cutoff", ToText(cutoff));

        var segments = new List<UsageSegment>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            segments.Add(new UsageSegment
            {
                Id = reader.GetInt64(0),
                Exe = reader.GetString(1),
                Start = FromText(reader.GetString(2)),
                End = FromText(reader.GetString(3))
            });
        }

        return segments;
    }

    public long InsertUsage(string exe, DateTimeOffset start, DateTimeOffset end)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO usage (exe, start_utc, end_utc) VALUES ($exe, $start, $end);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$exe", exe);
        command.Parameters.AddWithValue("$start", ToText(start));
        command.Parameters.AddWithValue("$end", ToText(end));
        return (long)command.ExecuteScalar()!;
    }

    public void UpdateUsageEnd(long id, DateTimeOffset end)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE usage SET end_utc = $end WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$end", ToText(end));
        command.ExecuteNonQuery();
    }

    public List<Exemption> LoadExemptions()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, kind, rule_id, exe, start_utc, end_utc FROM exemption ORDER BY start_utc";

        var exemptions = new List<Exemption>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            exemptions.Add(new Exemption
            {
                Id = reader.GetInt64(0),
                Kind = Enum.Parse<ExemptionKind>(reader.GetString(1)),
                RuleId = reader.IsDBNull(2) ? null : Guid.Parse(reader.GetString(2)),
                Exe = reader.IsDBNull(3) ? null : reader.GetString(3),
                Start = FromText(reader.GetString(4)),
                End = reader.IsDBNull(5) ? null : FromText(reader.GetString(5))
            });
        }

        return exemptions;
    }

    public long InsertExemption(Exemption exemption)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO exemption (kind, rule_id, exe, start_utc, end_utc)
            VALUES ($kind, $ruleId, $exe, $start, $end);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$kind", exemption.Kind.ToString());
        command.Parameters.AddWithValue("$ruleId", (object?)exemption.RuleId?.ToString() ?? DBNull.Value);
        command.Parameters.AddWithValue("$exe", (object?)exemption.Exe ?? DBNull.Value);
        command.Parameters.AddWithValue("$start", ToText(exemption.Start));
        command.Parameters.AddWithValue("$end", exemption.End is null ? DBNull.Value : ToText(exemption.End.Value));
        return (long)command.ExecuteScalar()!;
    }

    public void UpdateExemptionEnd(long id, DateTimeOffset end)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE exemption SET end_utc = $end WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$end", ToText(end));
        command.ExecuteNonQuery();
    }

    public void DeleteExemptionsForRule(Guid ruleId)
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM exemption WHERE rule_id = $ruleId";
        command.Parameters.AddWithValue("$ruleId", ruleId.ToString());
        command.ExecuteNonQuery();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static string ToText(DateTimeOffset time) => time.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset FromText(string text) =>
        DateTimeOffset.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
