// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Core.Protection;

public sealed class AiConnectionTester(HttpClient? client = null)
{
    private static readonly HttpClient SharedHttp = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        Timeout = TimeSpan.FromSeconds(20),
        MaxResponseContentBufferSize = 256 * 1024
    };

    private readonly HttpClient _http = client ?? SharedHttp;

    public static bool HasSameEndpoint(string savedBaseUrl, string draftBaseUrl) =>
        string.Equals(savedBaseUrl.Trim(), draftBaseUrl.Trim(), StringComparison.Ordinal)
        || (Uri.TryCreate(AiReviewService.BuildEndpoint(savedBaseUrl), UriKind.Absolute, out var saved)
            && Uri.TryCreate(AiReviewService.BuildEndpoint(draftBaseUrl), UriKind.Absolute, out var draft)
            && string.Equals(saved.AbsoluteUri, draft.AbsoluteUri, StringComparison.Ordinal));

    public async Task<string> TestAsync(
        string baseUrl, string model, string enteredKey, AiSettings saved, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var address)
            || address.Host.Length == 0 || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0
            || (address.Scheme != Uri.UriSchemeHttps && (address.Scheme != Uri.UriSchemeHttp || !address.IsLoopback)))
        {
            return Loc.Get("Ai.Test.InvalidAddress");
        }

        if (string.IsNullOrWhiteSpace(model))
        {
            return Loc.Get("Ai.Test.MissingModel");
        }

        var key = enteredKey.Trim();
        if (key.Length == 0 && !string.IsNullOrEmpty(saved.EncryptedApiKey))
        {
            if (!HasSameEndpoint(saved.BaseUrl, baseUrl))
            {
                return Loc.Get("Ai.Test.KeyForNewAddress");
            }

            key = SecureStorage.Unprotect(saved.EncryptedApiKey)?.Trim() ?? "";
        }

        if (key.Length == 0)
        {
            return Loc.Get("Ai.Test.MissingKey");
        }

        if (key.Any(character => character is < '!' or > '~'))
        {
            return Loc.Get("Ai.Test.InvalidKeyFormat");
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, AiReviewService.BuildEndpoint(address.AbsoluteUri));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            var payload = new
            {
                model = model.Trim(),
                messages = new[] { new { role = "user", content = "Reply with only OK." } }
            };
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return Loc.Format(StatusMessage(response.StatusCode), (int)response.StatusCode);
            }

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            return Loc.Get(string.IsNullOrWhiteSpace(AiReviewService.ExtractContent(body))
                ? "Ai.Test.BadResponse"
                : "Ai.Test.Success");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Loc.Get("Ai.Test.Timeout");
        }
        catch (HttpRequestException ex)
        {
            return Loc.Get(ex.HttpRequestError switch
            {
                HttpRequestError.NameResolutionError => "Ai.Test.DnsError",
                HttpRequestError.SecureConnectionError => "Ai.Test.TlsError",
                _ => "Ai.Test.NetworkError"
            });
        }
        catch (InvalidOperationException)
        {
            return Loc.Get("Ai.Test.BadResponse");
        }
    }

    private static string StatusMessage(HttpStatusCode statusCode) => (int)statusCode switch
    {
        >= 300 and < 400 => "Ai.Test.Redirect",
        400 or 422 => "Ai.Test.Rejected",
        401 => "Ai.Test.Unauthorized",
        403 => "Ai.Test.Forbidden",
        404 => "Ai.Test.NotFound",
        429 => "Ai.Test.RateLimited",
        >= 500 and < 600 => "Ai.Test.ServiceError",
        _ => "Ai.Test.HttpError"
    };
}
