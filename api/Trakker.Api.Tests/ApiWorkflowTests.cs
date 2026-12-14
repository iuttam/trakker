using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Trakker.Api.Contracts;
using Trakker.Api.Data;

namespace Trakker.Api.Tests;

public class ApiWorkflowTests(TrakkerApiFactory factory) : IClassFixture<TrakkerApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task HealthEndpoint_ReturnsOk()
    {
        var response = await _client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SocialLogin_GoogleAndAppleWithSameEmail_LinkToSingleUser()
    {
        var googleRes = await _client.PostAsJsonAsync("/api/auth/social",
            new SocialLoginRequest("google", "google-sub-1|athlete@example.com|Alex Athlete", null));
        googleRes.EnsureSuccessStatusCode();
        var googleAuth = await googleRes.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(googleAuth);
        Assert.True(googleAuth.IsNewUser);

        var appleRes = await _client.PostAsJsonAsync("/api/auth/social",
            new SocialLoginRequest("apple", "apple-sub-99|ATHLETE@example.com|Alex", null));
        appleRes.EnsureSuccessStatusCode();
        var appleAuth = await appleRes.Content.ReadFromJsonAsync<AuthResponse>();

        Assert.NotNull(appleAuth);
        Assert.False(appleAuth.IsNewUser);
        Assert.Equal(googleAuth.User.Id, appleAuth.User.Id);
    }

    [Fact]
    public async Task Exercises_Contains30SeededExercises_AndSupportsCustomExercise()
    {
        await AuthenticateAsync("catalog@example.com");

        var seeded = await _client.GetFromJsonAsync<List<ExerciseDto>>("/api/exercises");
        Assert.NotNull(seeded);
        Assert.Equal(30, seeded.Count(e => !e.IsCustom));

        var createRes = await _client.PostAsJsonAsync("/api/exercises",
            new CreateExerciseRequest("Zercher Squat", "strength", "legs", "weight_reps", 120));
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var custom = await createRes.Content.ReadFromJsonAsync<ExerciseDto>();
        Assert.NotNull(custom);
        Assert.True(custom.IsCustom);

        var after = await _client.GetFromJsonAsync<List<ExerciseDto>>("/api/exercises?q=Zercher");
        Assert.NotNull(after);
        Assert.Single(after);
    }

    [Fact]
    public async Task RoutineToLiveSessionLifecycle_DoesNotMutateRoutineTemplate()
    {
        await AuthenticateAsync("lifter@example.com");

        var benchId = ExerciseSeedData.SeedExercises[0].Id;
        var plankId = ExerciseSeedData.SeedExercises[18].Id;

        var routineRes = await _client.PostAsJsonAsync("/api/routines", new UpsertRoutineRequest(
            "Push & Core",
            "Focus on controlled eccentric",
            [
                new UpsertRoutineExerciseRequest(benchId, 3, 8, 135m, null, null)
            ]));
        Assert.Equal(HttpStatusCode.Created, routineRes.StatusCode);
        var routine = await routineRes.Content.ReadFromJsonAsync<RoutineDto>();
        Assert.NotNull(routine);

        // Begin live session from routine
        var startRes = await _client.PostAsJsonAsync("/api/sessions/start",
            new StartSessionRequest(routine.Id, null, null));
        Assert.Equal(HttpStatusCode.Created, startRes.StatusCode);
        var session = await startRes.Content.ReadFromJsonAsync<WorkoutSessionDetailDto>();
        Assert.NotNull(session);
        Assert.Equal("in_progress", session.Status);
        Assert.Single(session.Exercises);
        Assert.Equal(3, session.Exercises[0].Sets.Count);

        // Update first set
        var firstSet = session.Exercises[0].Sets[0];
        var patchRes = await _client.PutAsJsonAsync(
            $"/api/sessions/{session.Id}/sets/{firstSet.Id}",
            new UpdateSetRequest(10, 145m, null, 8.5m, false, true));
        patchRes.EnsureSuccessStatusCode();
        var updatedSet = await patchRes.Content.ReadFromJsonAsync<ExerciseSetDto>();
        Assert.NotNull(updatedSet);
        Assert.True(updatedSet.IsCompleted);
        Assert.Equal(145m, updatedSet.Weight);

        // Add exercise on the fly
        var addExRes = await _client.PostAsJsonAsync(
            $"/api/sessions/{session.Id}/exercises",
            new AddSessionExerciseRequest(plankId, 2, "Finisher"));
        addExRes.EnsureSuccessStatusCode();
        var addedEx = await addExRes.Content.ReadFromJsonAsync<SessionExerciseDto>();
        Assert.NotNull(addedEx);
        Assert.True(addedEx.AddedOnTheFly);
        Assert.Equal(2, addedEx.Sets.Count);

        // Finish session
        var finishRes = await _client.PostAsJsonAsync(
            $"/api/sessions/{session.Id}/finish",
            new FinishSessionRequest(null, "Felt strong", null));
        finishRes.EnsureSuccessStatusCode();
        var finished = await finishRes.Content.ReadFromJsonAsync<WorkoutSessionDetailDto>();
        Assert.NotNull(finished);
        Assert.Equal("completed", finished.Status);
        Assert.NotNull(finished.CompletedAt);
        Assert.NotNull(finished.DurationSeconds);

        // Verify Home feed returns the completed session
        var feed = await _client.GetFromJsonAsync<List<WorkoutSessionSummaryDto>>("/api/sessions?status=completed");
        Assert.NotNull(feed);
        Assert.Contains(feed, s => s.Id == session.Id && s.CompletedSetCount == 1 && s.TotalVolume == 1450m);

        // Verify underlying routine template remained unmodified
        var routineAfter = await _client.GetFromJsonAsync<RoutineDto>($"/api/routines/{routine.Id}");
        Assert.NotNull(routineAfter);
        Assert.Single(routineAfter.Exercises);
        Assert.Equal(135m, routineAfter.Exercises[0].TargetWeight);
        Assert.Equal(8, routineAfter.Exercises[0].TargetReps);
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
