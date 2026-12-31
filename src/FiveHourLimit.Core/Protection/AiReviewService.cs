// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Protection;

public sealed record AiDecision(bool Approved, int Minutes, string Message)
{
    public static AiDecision Denied(string message) => new(false, 0, message);
}

public interface IAiReviewService
{
    Task<AiDecision> ReviewAsync(
        AiSettings settings,
        string actionDescription,
        string reason,
        string language,
        CancellationToken cancellationToken);
}

/// <summary>
/// Asks an OpenAI-compatible chat model to judge a protected operation. Anything that does not come back as a
/// clear approval is a denial.
/// </summary>
public sealed class AiReviewService : IAiReviewService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };

    public async Task<AiDecision> ReviewAsync(
        AiSettings settings,
        string actionDescription,
        string reason,
        string language,
        CancellationToken cancellationToken)
    {
        var apiKey = SecureStorage.Unprotect(settings.EncryptedApiKey);
        if (string.IsNullOrWhiteSpace(settings.BaseUrl) || string.IsNullOrWhiteSpace(settings.Model) || string.IsNullOrEmpty(apiKey))
        {
            return AiDecision.Denied(Loc.Get("Ai.Error.NotConfigured"));
        }

        var request = new
        {
            model = settings.Model,
            messages = new[]
            {
                new { role = "system", content = BuildSystemPrompt(settings, language) },
                new { role = "user", content = $"Requested action: {actionDescription}\nThe user's reason: {reason}" }
            },
            temperature = 0.2
        };

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, BuildEndpoint(settings.BaseUrl));
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            message.Content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json");

            using var response = await Http.SendAsync(message, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return AiDecision.Denied(Loc.Format("Ai.Error.Http", (int)response.StatusCode, Summarize(body)));
            }

            var content = ExtractContent(body);
            if (content is null)
            {
                return AiDecision.Denied(Loc.Get("Ai.Error.BadResponse"));
            }

            return AiResponseParser.TryParse(content, out var decision)
                ? decision
                : AiDecision.Denied(Loc.Get("Ai.Error.Parse"));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return AiDecision.Denied(Loc.Get("Ai.Error.Timeout"));
        }
        catch (HttpRequestException exception)
        {
            return AiDecision.Denied(Loc.Format("Ai.Error.Network", exception.Message));
        }
        catch (Exception exception)
        {
            return AiDecision.Denied(Loc.Format("Ai.Error.Unexpected", exception.Message));
        }
    }

    public static string BuildEndpoint(string baseUrl)
    {
        var url = baseUrl.Trim().TrimEnd('/');
        return url.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase) ? url : url + "/chat/completions";
    }

    public static string BuildSystemPrompt(AiSettings settings, string language)
    {
        var goal = string.IsNullOrWhiteSpace(settings.Goal) ? "(not stated)" : settings.Goal.Trim();
        return string.Format(
            CultureInfo.InvariantCulture,
            """
            You are the gatekeeper of a self-imposed screen-time limit. The user set this limit voluntarily to protect their own goals and asked you to judge requests that would bend it. Your job is to add friction to impulses, not to punish.

            The user's goal: {0}

            How to judge:
            - Approve when the reason is consistent with the goal, or reflects a genuine need.
            - Deny when the reason is an impulse, a vague excuse, or contradicts the goal. When unsure, deny.
            - Be brief, calm and respectful. Never lecture.

            How to reply:
            - Reply with one JSON object and nothing else. No markdown, no code fences.
            - "approved": true or false.
            - "minutes": for a request for extra screen time, the number of minutes you grant, from 1 to {1}. Grant only what the reason needs. Use 0 for every other request and for denials.
            - "message": one or two sentences addressed to the user, written in {2}.
            """,
            goal,
            settings.MaxMinutesPerApproval,
            language);
    }

    /// <summary>Reads choices[0].message.content from a chat completion response.</summary>
    internal static string? ExtractContent(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0
                || choices[0].ValueKind != JsonValueKind.Object
                || !choices[0].TryGetProperty("message", out var message)
                || message.ValueKind != JsonValueKind.Object
                || !message.TryGetProperty("content", out var content)
                || content.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            return content.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Summarize(string body)
    {
        var text = body.ReplaceLineEndings(" ").Trim();
        return text.Length <= 200 ? text : text[..200] + "…";
    }
}

public static class AiResponseParser
{
    /// <summary>
    /// Parses the model's reply. The reply must contain a JSON object with a boolean "approved"; anything else
    /// is a parse failure, which callers treat as a denial.
    /// </summary>
    public static bool TryParse(string content, out AiDecision decision)
    {
        decision = AiDecision.Denied("");

        var start = content.IndexOf('{');
        var end = content.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(content[start..(end + 1)]);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("approved", out var approved)
                || approved.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return false;
            }

            var minutes = 0;
            if (root.TryGetProperty("minutes", out var minutesElement))
            {
                if (minutesElement.ValueKind == JsonValueKind.Number)
                {
                    if (!minutesElement.TryGetInt32(out minutes))
                    {
                        return false;
                    }
                }
                else if (minutesElement.ValueKind == JsonValueKind.String)
                {
                    if (!int.TryParse(minutesElement.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out minutes))
                    {
                        return false;
                    }
                }
                else if (minutesElement.ValueKind != JsonValueKind.Null)
                {
                    return false;
                }
            }

            var message = root.TryGetProperty("message", out var messageElement) && messageElement.ValueKind == JsonValueKind.String
                ? messageElement.GetString()!
                : "";

            decision = new AiDecision(approved.GetBoolean(), Math.Max(0, minutes), message);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
