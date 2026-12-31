// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Text;

namespace FiveHourLimit.Core.Services;

/// <summary>Minimal file log. Writing a log line must never take the application down.</summary>
public static class Log
{
    private static readonly Lock Gate = new();
    private const long MaxFileBytes = 2 * 1024 * 1024;

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}{Environment.NewLine}{exception}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (Gate)
            {
                var path = AppPaths.LogFile;
                var directory = Path.GetDirectoryName(path)!;
                Directory.CreateDirectory(directory);

                var info = new FileInfo(path);
                if (info.Exists && info.Length > MaxFileBytes)
                {
                    var previous = path + ".1";
                    File.Move(path, previous, overwrite: true);
                }

                var line = new StringBuilder()
                    .Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"))
                    .Append(" [").Append(level).Append("] ")
                    .Append(message)
                    .AppendLine()
                    .ToString();
                File.AppendAllText(path, line);
            }
        }
        catch (Exception)
        {
            // Logging failures are ignored on purpose.
        }
    }
}
