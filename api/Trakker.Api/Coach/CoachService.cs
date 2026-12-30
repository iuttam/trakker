using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Trakker.Api.Contracts;
using Trakker.Api.Data;
using Trakker.Api.Domain.Entities;

namespace Trakker.Api.Coach;

public interface ICoachService
{
    Task<CoachChatResponse> ChatAsync(
        Guid userId,
        CoachChatRequest request,
        CancellationToken cancellationToken = default);

    Task<CoachRecommendationResponse> GetRecommendationAsync(
        Guid userId,
        bool refresh = false,
        CancellationToken cancellationToken = default);
}

public class CoachService(
    TrakkerDbContext db,
    IGeminiClient gemini,
    ICoachToolsService tools,
    IOptions<GeminiOptions> options) : ICoachService
{
    private const string SystemInstruction = """
        You are Trakker Coach, a concise, practical, evidence-based fitness and endurance coach.
        You have access to the user's gym workouts, Strava runs/rides, routines, and exercise catalog via tools.
        Always call tools to inspect real workout data before making claims about the user's history, PRs, or recent training load.
        Never invent weights, reps, distances, or session dates.
        When asked to create or suggest a workout routine, call get_exercise_catalog first to get valid exercise_id UUIDs, then call propose_routine so the user gets a saveable draft card in the UI.
        Keep replies clear, actionable, and concise.
        """;

    public async Task<CoachChatResponse> ChatAsync(
        Guid userId,
        CoachChatRequest request,
        CancellationToken cancellationToken = default)
    {
        var contents = new List<GeminiContent>();

        if (request.History is not null)
        {
            foreach (var msg in request.History.TakeLast(20))
            {
                if (string.IsNullOrWhiteSpace(msg.Content)) continue;
                var role = string.Equals(msg.Role, "model", StringComparison.OrdinalIgnoreCase)
                    ? "model"
                    : "user";
                contents.Add(new GeminiContent(role, [new GeminiPart { Text = msg.Content }]));
            }
        }

        contents.Add(new GeminiContent("user", [new GeminiPart { Text = request.Message.Trim() }]));

        var (reply, toolCtx) = await RunAgentLoopAsync(userId, contents, cancellationToken);
        return new CoachChatResponse(reply, toolCtx.ProposedRoutine);
    }

    public async Task<CoachRecommendationResponse> GetRecommendationAsync(
        Guid userId,
        bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var latestSessionId = await db.WorkoutSessions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.Status == "completed")
            .OrderByDescending(s => s.StartedAt)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

        var existing = await db.CoachRecommendations
            .Include(r => r.SuggestedRoutine)
            .FirstOrDefaultAsync(r => r.UserId == userId && r.RecommendationDate == today, cancellationToken);

        if (!refresh && existing is not null && existing.LastSessionId == latestSessionId)
        {
            return new CoachRecommendationResponse(
                existing.RecommendationDate,
                existing.Summary,
                existing.SuggestedRoutineId,
                existing.SuggestedRoutine?.Name,
                FromCache: true,
                existing.CreatedAt);
        }

        var prompt = """
            Review my completed workouts from the last 7 days (gym and Strava) and my saved routines.
            Give me a concise 2-4 sentence recommendation for what I should do today (or whether I should rest/recover), accounting for recent muscle-group and cardio load.
            If one of my saved routines fits best, mention its exact name.
            """;

        var contents = new List<GeminiContent>
        {
            new("user", [new GeminiPart { Text = prompt }])
        };

        var (summary, _) = await RunAgentLoopAsync(userId, contents, cancellationToken);

        var routines = await db.Routines
            .AsNoTracking()
            .Where(r => r.UserId == userId && !r.IsArchived)
            .Select(r => new { r.Id, r.Name })
            .ToListAsync(cancellationToken);

        var matchedRoutine = routines
            .FirstOrDefault(r => summary.Contains(r.Name, StringComparison.OrdinalIgnoreCase));

        var now = DateTimeOffset.UtcNow;
        if (existing is null)
        {
            existing = new CoachRecommendation
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                RecommendationDate = today,
                LastSessionId = latestSessionId,
                Summary = summary,
                SuggestedRoutineId = matchedRoutine?.Id,
                CreatedAt = now
            };
            db.CoachRecommendations.Add(existing);
        }
        else
        {
            existing.LastSessionId = latestSessionId;
            existing.Summary = summary;
            existing.SuggestedRoutineId = matchedRoutine?.Id;
            existing.CreatedAt = now;
        }

        await db.SaveChangesAsync(cancellationToken);

        return new CoachRecommendationResponse(
            today,
            summary,
            matchedRoutine?.Id,
            matchedRoutine?.Name,
            FromCache: false,
            now);
    }

    private async Task<(string Reply, CoachToolExecutionContext Context)> RunAgentLoopAsync(
        Guid userId,
        List<GeminiContent> contents,
        CancellationToken cancellationToken)
    {
        var maxIterations = Math.Clamp(options.Value.MaxToolIterations, 1, 10);
        var declarations = tools.GetToolDeclarations();
        var toolCtx = new CoachToolExecutionContext();

        for (var step = 0; step < maxIterations; step++)
        {
            var modelContent = await gemini.GenerateContentAsync(
                SystemInstruction,
                contents,
                declarations,
                cancellationToken);

            contents.Add(modelContent);

            var functionCalls = modelContent.Parts
                .Where(p => p.FunctionCall is not null)
                .Select(p => p.FunctionCall!)
                .ToList();

            if (functionCalls.Count == 0)
            {
                var replyText = string.Join("\n", modelContent.Parts
                    .Where(p => !string.IsNullOrWhiteSpace(p.Text)
                                && !(p.ExtensionData is not null
                                     && p.ExtensionData.TryGetValue("thought", out var isThought)
                                     && isThought.ValueKind == JsonValueKind.True))
                    .Select(p => p.Text!.Trim()));

                if (string.IsNullOrWhiteSpace(replyText))
                {
                    replyText = "I reviewed your data, but didn't generate a text response. Please try asking again.";
                }

                return (replyText, toolCtx);
            }

            var responseParts = new List<GeminiPart>();
            foreach (var call in functionCalls)
            {
                var result = await tools.ExecuteToolAsync(userId, call.Name, call.Args, toolCtx, cancellationToken);
                responseParts.Add(new GeminiPart
                {
                    FunctionResponse = new GeminiFunctionResponse(call.Name, result)
                });
            }

            contents.Add(new GeminiContent("user", responseParts));
        }

        var fallback = toolCtx.ProposedRoutine is not null
            ? $"I put together a draft routine \"{toolCtx.ProposedRoutine.Name}\" for you below."
            : "I reached the tool-call limit while gathering your workout data. Try asking a more specific question.";

        return (fallback, toolCtx);
    }
}
