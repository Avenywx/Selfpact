// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 Avenywx

using FiveHourLimit.Core.Models;
using FiveHourLimit.Core.Protection;

namespace FiveHourLimit.Tests;

public class AiReviewTests
{
    [Theory]
    [InlineData("""{"approved":true,"minutes":15,"message":"Go ahead."}""", true, 15)]
    [InlineData("""{"approved": false, "minutes": 0, "message": "No."}""", false, 0)]
    [InlineData("""{"approved":true,"minutes":"12","message":""}""", true, 12)]
    [InlineData("""{"approved":true}""", true, 0)]
    [InlineData("""{"approved":true,"minutes":null,"message":"ok"}""", true, 0)]
    [InlineData("""Here you go: {"approved":true,"minutes":5,"message":"ok"}""", true, 5)]
    [InlineData("```json\n{\"approved\":true,\"minutes\":5,\"message\":\"ok\"}\n```", true, 5)]
    public void ParsesAValidReply(string content, bool approved, int minutes)
    {
        Assert.True(AiResponseParser.TryParse(content, out var decision));
        Assert.Equal(approved, decision.Approved);
        Assert.Equal(minutes, decision.Minutes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("I approve.")]
    [InlineData("""{"minutes":15,"message":"ok"}""")]
    [InlineData("""{"approved":"yes","minutes":15}""")]
    [InlineData("""{"approved":true,"minutes":"fifteen"}""")]
    [InlineData("""{"approved":true,"minutes":1.5}""")]
    [InlineData("""{"approved":true,"minutes":[5]}""")]
    [InlineData("""{"approved":true,"minutes":5""")]
    [InlineData("[1,2,3]")]
    public void RejectsAnythingThatIsNotAClearDecision(string content)
    {
        Assert.False(AiResponseParser.TryParse(content, out _));
    }

    [Theory]
    [InlineData("https://api.openai.com/v1", "https://api.openai.com/v1/chat/completions")]
    [InlineData("https://api.openai.com/v1/", "https://api.openai.com/v1/chat/completions")]
    [InlineData(" https://example.com/chat/completions ", "https://example.com/chat/completions")]
    public void BuildsTheChatCompletionsEndpoint(string baseUrl, string expected)
    {
        Assert.Equal(expected, AiReviewService.BuildEndpoint(baseUrl));
    }

    [Fact]
    public async Task WithoutConfiguration_TheRequestIsDenied()
    {
        var decision = await new AiReviewService().ReviewAsync(new AiSettings(), "extra time", "because", "English", default);

        Assert.False(decision.Approved);
        Assert.NotEmpty(decision.Message);
    }

    [Fact]
    public async Task AnUnreachableProvider_DeniesWithAReason()
    {
        var settings = new AiSettings
        {
            // Port 9 is the discard service: nothing listens there.
            BaseUrl = "http://127.0.0.1:9/v1",
            Model = "test-model",
            EncryptedApiKey = Core.Storage.SecureStorage.Protect("sk-test")
        };

        var decision = await new AiReviewService().ReviewAsync(settings, "extra time", "because", "English", default);

        Assert.False(decision.Approved);
        Assert.NotEmpty(decision.Message);
    }

    [Fact]
    public void TheSystemPrompt_CarriesTheGoalAndTheCap()
    {
        var prompt = AiReviewService.BuildSystemPrompt(
            new AiSettings { Goal = "Finish my thesis", MaxMinutesPerApproval = 20 },
            "English");

        Assert.Contains("Finish my thesis", prompt);
        Assert.Contains("from 1 to 20", prompt);
        Assert.Contains("written in English", prompt);
    }
}
