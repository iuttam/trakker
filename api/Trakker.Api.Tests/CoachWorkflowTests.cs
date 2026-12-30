using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Trakker.Api.Coach;
using Trakker.Api.Contracts;

namespace Trakker.Api.Tests;

public class CoachWorkflowTests(TrakkerApiFactory factory) : IClassFixture<TrakkerApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Chat_WithToolCallsAndProposeRoutine_ReturnsReplyAndDraft()
    {
        await AuthenticateAsync("coach-chat@example.com");
        factory.FakeGemini.Reset();

        // Pick a seeded exercise ID from the catalog
        var exercises = await _client.GetFromJsonAsync<List<ExerciseDto>>("/api/exercises");
        Assert.NotNull(exercises);
        var bench = exercises.First(e => e.Name.Contains("Bench", StringComparison.OrdinalIgnoreCase));

        // Step 1: Gemini requests exercise catalog
        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
        [
            new GeminiPart
            {
                FunctionCall = new GeminiFunctionCall(
                    "get_exercise_catalog",
                    JsonSerializer.SerializeToElement(new { category = "strength" }))
            }
        ]));

        // Step 2: Gemini calls propose_routine with the valid exercise_id
        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
        [
            new GeminiPart
            {
                FunctionCall = new GeminiFunctionCall(
                    "propose_routine",
                    JsonSerializer.SerializeToElement(new
                    {
                        name = "Quick Push",
                        notes = "Focused chest session",
                        exercises = new[]
                        {
                            new
                            {
                                exercise_id = bench.Id.ToString(),
                                target_sets = 3,
                                target_reps = 8,
                                target_weight = 135m
                            }
                        }
                    }))
            }
        ]));

        // Step 3: Gemini returns final text reply
        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
        [
            new GeminiPart { Text = "Here is a Quick Push routine tailored for you." }
        ]));

        var res = await _client.PostAsJsonAsync("/api/coach/chat",
            new CoachChatRequest("Build me a quick push routine"));
        res.EnsureSuccessStatusCode();

        var body = await res.Content.ReadFromJsonAsync<CoachChatResponse>();
        Assert.NotNull(body);
        Assert.Equal("Here is a Quick Push routine tailored for you.", body.Reply);
        Assert.NotNull(body.ProposedRoutine);
        Assert.Equal("Quick Push", body.ProposedRoutine.Name);
        Assert.Single(body.ProposedRoutine.Exercises);
        Assert.Equal(bench.Id, body.ProposedRoutine.Exercises[0].ExerciseId);
        Assert.Equal(3, factory.FakeGemini.CallCount);
    }

    [Fact]
    public async Task Recommendation_CachesPerDay_AndSupportsRefresh()
    {
        await AuthenticateAsync("coach-rec@example.com");
        factory.FakeGemini.Reset();

        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
        [
            new GeminiPart { Text = "Go for a light 30-minute recovery walk today." }
        ]));

        var first = await _client.GetFromJsonAsync<CoachRecommendationResponse>("/api/coach/recommendation");
        Assert.NotNull(first);
        Assert.False(first.FromCache);
        Assert.Equal(1, factory.FakeGemini.CallCount);

        // Second call should hit DB cache without calling Gemini
        var second = await _client.GetFromJsonAsync<CoachRecommendationResponse>("/api/coach/recommendation");
        Assert.NotNull(second);
        Assert.True(second.FromCache);
        Assert.Equal(first.Summary, second.Summary);
        Assert.Equal(1, factory.FakeGemini.CallCount);

        // Refresh=true bypasses cache
        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
        [
            new GeminiPart { Text = "Updated recommendation: Upper body hypertrophy." }
        ]));

        var refreshed = await _client.GetFromJsonAsync<CoachRecommendationResponse>("/api/coach/recommendation?refresh=true");
        Assert.NotNull(refreshed);
        Assert.False(refreshed.FromCache);
        Assert.Equal("Updated recommendation: Upper body hypertrophy.", refreshed.Summary);
        Assert.Equal(2, factory.FakeGemini.CallCount);
    }

    [Fact]
    public async Task Chat_EnforcesToolLoopCap()
    {
        await AuthenticateAsync("coach-cap@example.com");
        factory.FakeGemini.Reset();

        // Enqueue more tool calls than MaxToolIterations (5)
        for (var i = 0; i < 6; i++)
        {
            factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model",
            [
                new GeminiPart
                {
                    FunctionCall = new GeminiFunctionCall("get_routines", null)
                }
            ]));
        }

        var res = await _client.PostAsJsonAsync("/api/coach/chat", new CoachChatRequest("Loop forever"));
        res.EnsureSuccessStatusCode();

        var body = await res.Content.ReadFromJsonAsync<CoachChatResponse>();
        Assert.NotNull(body);
        Assert.Contains("tool-call limit", body.Reply, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(5, factory.FakeGemini.CallCount);
    }

    [Fact]
    public async Task Chat_PreservesThoughtSignatureExtensionDataAcrossToolTurns()
    {
        await AuthenticateAsync("coach-sig@example.com");
        factory.FakeGemini.Reset();

        var sigJson = "{\"functionCall\":{\"name\":\"get_routines\",\"args\":{}},\"thoughtSignature\":\"sig-abc-123\"}";
        var partWithSig = JsonSerializer.Deserialize<GeminiPart>(sigJson)!;

        factory.FakeGemini.EnqueueResponse(_ => new GeminiContent("model", [partWithSig]));

        IReadOnlyList<GeminiContent>? capturedContents = null;
        factory.FakeGemini.EnqueueResponse(contents =>
        {
            capturedContents = contents;
            return new GeminiContent("model", [new GeminiPart { Text = "All set." }]);
        });

        var res = await _client.PostAsJsonAsync("/api/coach/chat", new CoachChatRequest("List my routines"));
        res.EnsureSuccessStatusCode();

        Assert.NotNull(capturedContents);
        var echoedModelPart = capturedContents![1].Parts[0];
        var serialized = JsonSerializer.Serialize(echoedModelPart);
        Assert.Contains("sig-abc-123", serialized);
    }

    [Fact]
    public async Task Chat_WhenGeminiRateLimited_Returns429()
    {
        await AuthenticateAsync("coach-429@example.com");
        factory.FakeGemini.Reset();

        factory.FakeGemini.EnqueueResponse(_ => throw new GeminiRateLimitException("Rate limited"));

        var res = await _client.PostAsJsonAsync("/api/coach/chat", new CoachChatRequest("Hi coach"));
        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
    }

    private async Task AuthenticateAsync(string email)
    {
        var res = await _client.PostAsJsonAsync("/api/auth/dev", new DevLoginRequest(email, "Test User"));
        res.EnsureSuccessStatusCode();
        var auth = await res.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(auth);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
    }
}
