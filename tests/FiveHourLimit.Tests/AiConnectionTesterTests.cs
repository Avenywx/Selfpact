// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using System.Net;
using System.Text.Json;
using FiveHourLimit.Core.Localization;
using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Protection;
using FiveHourLimit.Core.Storage;

namespace FiveHourLimit.Tests;

public class AiConnectionTesterTests
{
    private const string GoodReply = """{"choices":[{"message":{"content":"OK"}}]}""";
    private const string BaseUrl = "https://provider.example/v1";

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) => respond(request);
    }

    private static HttpResponseMessage Reply(HttpStatusCode status, string body = GoodReply) => new(status)
    {
        Content = new StringContent(body)
    };

    [Fact]
    public async Task UsesDraftValuesAndSendsOnlyTheTestMessage()
    {
        const string credential = "example-draft-key";
        var saved = new AiSettings { BaseUrl = "https://old.example/v1", Model = "saved-model", Goal = "private goal" };
        using var client = new HttpClient(new StubHandler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(BaseUrl + "/chat/completions", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(credential, request.Headers.Authorization?.Parameter);
            var body = await request.Content!.ReadAsStringAsync();
            Assert.DoesNotContain(saved.Goal, body);
            Assert.DoesNotContain(credential, body);
            using var json = JsonDocument.Parse(body);
            Assert.Equal("draft-model", json.RootElement.GetProperty("model").GetString());
            var message = Assert.Single(json.RootElement.GetProperty("messages").EnumerateArray());
            Assert.Equal("user", message.GetProperty("role").GetString());
            Assert.Equal("Reply with only OK.", message.GetProperty("content").GetString());
            return Reply(HttpStatusCode.OK);
        }));

        var result = await new AiConnectionTester(client).TestAsync(BaseUrl + "/", " draft-model ", $" {credential} ", saved);

        Assert.Equal(Loc.Get("Ai.Test.Success"), result);
        Assert.Equal("https://old.example/v1", saved.BaseUrl);
        Assert.Equal("saved-model", saved.Model);
        Assert.Empty(saved.EncryptedApiKey);
    }

    [Theory]
    [InlineData("https://other.example/v1")]
    [InlineData("https://provider.example/v2")]
    [InlineData("https://provider.example:8443/v1")]
    [InlineData("https://provider.example/V1")]
    public async Task NeverSendsTheSavedKeyToADifferentEndpoint(string draftUrl)
    {
        using var client = new HttpClient(new StubHandler(_ => throw new InvalidOperationException("Must not send a request.")));
        var saved = new AiSettings { BaseUrl = BaseUrl, EncryptedApiKey = SecureStorage.Protect("example-saved-key") };
        var result = await new AiConnectionTester(client).TestAsync(draftUrl, "test-model", " ", saved);

        Assert.Equal(Loc.Get("Ai.Test.KeyForNewAddress"), result);
    }

    [Fact]
    public async Task ReusesTheSavedKeyAtTheSameResolvedEndpoint()
    {
        const string credential = "example-saved-key";
        var saved = new AiSettings { BaseUrl = BaseUrl, EncryptedApiKey = SecureStorage.Protect(credential) };
        using var client = new HttpClient(new StubHandler(request =>
        {
            Assert.Equal(credential, request.Headers.Authorization?.Parameter);
            return Task.FromResult(Reply(HttpStatusCode.OK));
        }));

        var result = await new AiConnectionTester(client).TestAsync("https://PROVIDER.example/v1/chat/completions/", "test-model", "", saved);

        Assert.Equal(Loc.Get("Ai.Test.Success"), result);
    }

    [Theory]
    [InlineData("not-a-url", "model", "key", "InvalidAddress")]
    [InlineData("http://provider.example/v1", "model", "key", "InvalidAddress")]
    [InlineData("https://user@provider.example/v1", "model", "key", "InvalidAddress")]
    [InlineData("https://provider.example/v1?query=1", "model", "key", "InvalidAddress")]
    [InlineData(BaseUrl, " ", "key", "MissingModel")]
    [InlineData(BaseUrl, "model", " ", "MissingKey")]
    [InlineData(BaseUrl, "model", "foo\r\nbar", "InvalidKeyFormat")]
    public async Task InvalidDraftsFailBeforeAnyNetworkRequest(string address, string model, string key, string message)
    {
        using var client = new HttpClient(new StubHandler(_ => throw new InvalidOperationException("Must not send a request.")));
        var result = await new AiConnectionTester(client).TestAsync(address, model, key, new AiSettings());

        Assert.Equal(Loc.Get("Ai.Test." + message), result);
    }

    [Theory]
    [InlineData(302, "Redirect")]
    [InlineData(400, "Rejected")]
    [InlineData(401, "Unauthorized")]
    [InlineData(403, "Forbidden")]
    [InlineData(404, "NotFound")]
    [InlineData(429, "RateLimited")]
    [InlineData(503, "ServiceError")]
    public async Task ExplainsProviderErrorsWithoutEchoingTheResponse(int status, string expectedMessage)
    {
        const string body = "Unexpected private details in response";
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(Reply((HttpStatusCode)status, body))));
        var result = await new AiConnectionTester(client).TestAsync(BaseUrl, "model", "example-key", new AiSettings());

        Assert.Equal(Loc.Format("Ai.Test." + expectedMessage, status), result);
        Assert.DoesNotContain(body, result);
    }

    [Theory]
    [InlineData("<html>Welcome to the provider home page</html>")]
    [InlineData("""{"choices":[null]}""")]
    [InlineData("""{"choices":[{"message":{"content":" "}}]}""")]
    public async Task HttpOkAloneDoesNotIndicateAValidChatEndpoint(string body)
    {
        using var client = new HttpClient(new StubHandler(_ => Task.FromResult(Reply(HttpStatusCode.OK, body))));
        var result = await new AiConnectionTester(client).TestAsync(BaseUrl, "model", "example-key", new AiSettings());

        Assert.Equal(Loc.Get("Ai.Test.BadResponse"), result);
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError, "DnsError")]
    [InlineData(HttpRequestError.SecureConnectionError, "TlsError")]
    [InlineData(HttpRequestError.ConnectionError, "NetworkError")]
    public async Task ExplainsNetworkFailuresWithoutExposingExceptionDetails(HttpRequestError error, string expectedMessage)
    {
        using var client = new HttpClient(new StubHandler(_ => throw new HttpRequestException(error, "Private transport details")));
        var result = await new AiConnectionTester(client).TestAsync(BaseUrl, "model", "example-key", new AiSettings());

        Assert.Equal(Loc.Get("Ai.Test." + expectedMessage), result);
    }
}
