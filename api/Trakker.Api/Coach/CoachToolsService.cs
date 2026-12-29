using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Trakker.Api.Contracts;
using Trakker.Api.Data;

namespace Trakker.Api.Coach;

public class CoachToolExecutionContext
{
    public ProposedRoutineDto? ProposedRoutine { get; set; }
}

public interface ICoachToolsService
{
    IReadOnlyList<GeminiToolDeclaration> GetToolDeclarations();

    Task<object> ExecuteToolAsync(
        Guid userId,
        string toolName,
        JsonElement? args,
        CoachToolExecutionContext context,
        CancellationToken cancellationToken = default);
}

public class CoachToolsService(TrakkerDbContext db) : ICoachToolsService
{
    private static readonly IReadOnlyList<GeminiToolDeclaration> Declarations =
    [
        new GeminiToolDeclaration(
            "get_recent_sessions",
            "Get the user's completed gym and Strava workouts from the last N days.",
            new
            {
                type = "object",
                properties = new
                {
                    days = new { type = "integer", description = "Number of days to look back (1 to 90, default 14)." }
                }
            }),
        new GeminiToolDeclaration(
            "get_exercise_history",
            "Get recent logged sets (weight, reps, duration, RPE) for a specific exercise.",
            new
            {
                type = "object",
                properties = new
                {
                    exercise_name = new { type = "string", description = "Exercise name or partial name (e.g. 'Bench Press', 'Squat')." },
                    limit = new { type = "integer", description = "Max number of recent sessions to include (1 to 30, default 10)." }
                },
                required = new[] { "exercise_name" }
            }),
        new GeminiToolDeclaration(
            "get_routines",
            "List the user's active saved workout routine templates and their target exercises.",
            new
            {
                type = "object",
                properties = new { }
            }),
        new GeminiToolDeclaration(
            "get_exercise_catalog",
            "Search Trakker's exercise catalog to get valid exercise_id values when building a routine.",
            new
            {
                type = "object",
                properties = new
                {
                    category = new { type = "string", description = "Optional filter: strength, core, cardio, or mobility." },
                    muscle_group = new { type = "string", description = "Optional muscle group filter (e.g. chest, back, legs, shoulders)." }
                }
            }),
        new GeminiToolDeclaration(
            "propose_routine",
            "Propose a structured workout routine draft for the user to review and save in the UI.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Routine name, e.g. '45-Min Push Day'." },
                    notes = new { type = "string", description = "Optional coaching notes for the routine." },
                    exercises = new
                    {
                        type = "array",
                        items = new
                        {
                            type = "object",
                            properties = new
                            {
                                exercise_id = new { type = "string", description = "UUID from get_exercise_catalog." },
                                target_sets = new { type = "integer", description = "Number of working sets (default 3)." },
                                target_reps = new { type = "integer", description = "Target reps per set, if applicable." },
                                target_weight = new { type = "number", description = "Target weight, if applicable." },
                                target_sec = new { type = "integer", description = "Target duration in seconds, if applicable." },
                                notes = new { type = "string", description = "Optional cue or note." }
                            },
                            required = new[] { "exercise_id", "target_sets" }
                        }
                    }
                },
                required = new[] { "name", "exercises" }
            })
    ];

    public IReadOnlyList<GeminiToolDeclaration> GetToolDeclarations() => Declarations;

    public async Task<object> ExecuteToolAsync(
        Guid userId,
        string toolName,
        JsonElement? args,
        CoachToolExecutionContext context,
        CancellationToken cancellationToken = default)
    {
        return toolName switch
        {
            "get_recent_sessions" => await GetRecentSessionsAsync(userId, GetInt(args, "days", 14, 1, 90), cancellationToken),
            "get_exercise_history" => await GetExerciseHistoryAsync(
                userId,
                GetString(args, "exercise_name") ?? string.Empty,
                GetInt(args, "limit", 10, 1, 30),
                cancellationToken),
            "get_routines" => await GetRoutinesAsync(userId, cancellationToken),
            "get_exercise_catalog" => await GetExerciseCatalogAsync(
                userId,
                GetString(args, "category"),
                GetString(args, "muscle_group"),
                cancellationToken),
            "propose_routine" => await ProposeRoutineAsync(userId, args, context, cancellationToken),
            _ => new { error = $"Unknown tool '{toolName}'." }
        };
    }

    private async Task<object> GetRecentSessionsAsync(Guid userId, int days, CancellationToken cancellationToken)
    {
        var cutoff = DateTimeOffset.UtcNow.AddDays(-days);
        var sessions = await db.WorkoutSessions
            .AsNoTracking()
            .Include(s => s.SessionExercises)
                .ThenInclude(se => se.Exercise)
            .Include(s => s.SessionExercises)
                .ThenInclude(se => se.Sets)
            .Where(s => s.UserId == userId && s.Status == "completed" && s.StartedAt >= cutoff)
            .OrderByDescending(s => s.StartedAt)
            .Take(25)
            .ToListAsync(cancellationToken);

        return new
        {
            days,
            count = sessions.Count,
            sessions = sessions.Select(s => new
            {
                s.Id,
                s.Title,
                s.Source,
                s.ActivityType,
                s.StartedAt,
                s.DurationSeconds,
                s.DistanceMeters,
                s.ElevationGainM,
                s.Notes,
                exercises = s.SessionExercises
                    .OrderBy(se => se.SortOrder)
                    .Select(se => new
                    {
                        se.Exercise.Name,
                        se.Exercise.Category,
                        se.Exercise.MuscleGroup,
                        completedSets = se.Sets
                            .Where(st => st.IsCompleted)
                            .OrderBy(st => st.SetNumber)
                            .Select(st => new
                            {
                                st.SetNumber,
                                st.Reps,
                                st.Weight,
                                st.DurationSeconds,
                                st.Rpe,
                                st.IsWarmup
                            })
                    })
            })
        };
    }

    private async Task<object> GetExerciseHistoryAsync(
        Guid userId,
        string exerciseName,
        int limit,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(exerciseName))
        {
            return new { error = "exercise_name is required." };
        }

        var normalized = exerciseName.Trim().ToLowerInvariant();

        var entries = await db.SessionExercises
            .AsNoTracking()
            .Include(se => se.Exercise)
            .Include(se => se.Session)
            .Include(se => se.Sets)
            .Where(se => se.Session.UserId == userId
                         && se.Session.Status == "completed"
                         && se.Exercise.Name.ToLower().Contains(normalized))
            .OrderByDescending(se => se.Session.StartedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return new
        {
            query = exerciseName,
            matches = entries.Select(se => new
            {
                sessionId = se.SessionId,
                sessionTitle = se.Session.Title,
                startedAt = se.Session.StartedAt,
                exerciseName = se.Exercise.Name,
                sets = se.Sets
                    .Where(st => st.IsCompleted)
                    .OrderBy(st => st.SetNumber)
                    .Select(st => new
                    {
                        st.SetNumber,
                        st.Reps,
                        st.Weight,
                        st.DurationSeconds,
                        st.Rpe,
                        st.IsWarmup
                    })
            })
        };
    }

    private async Task<object> GetRoutinesAsync(Guid userId, CancellationToken cancellationToken)
    {
        var routines = await db.Routines
            .AsNoTracking()
            .Include(r => r.RoutineExercises)
                .ThenInclude(re => re.Exercise)
            .Where(r => r.UserId == userId && !r.IsArchived)
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync(cancellationToken);

        return new
        {
            routines = routines.Select(r => new
            {
                r.Id,
                r.Name,
                r.Notes,
                exercises = r.RoutineExercises
                    .OrderBy(re => re.SortOrder)
                    .Select(re => new
                    {
                        re.ExerciseId,
                        exerciseName = re.Exercise.Name,
                        re.TargetSets,
                        re.TargetReps,
                        re.TargetWeight,
                        re.TargetSec,
                        re.Notes
                    })
            })
        };
    }

    private async Task<object> GetExerciseCatalogAsync(
        Guid userId,
        string? category,
        string? muscleGroup,
        CancellationToken cancellationToken)
    {
        var query = db.Exercises
            .AsNoTracking()
            .Where(e => e.CreatedBy == null || e.CreatedBy == userId);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var cat = category.Trim().ToLowerInvariant();
            query = query.Where(e => e.Category.ToLower() == cat);
        }

        if (!string.IsNullOrWhiteSpace(muscleGroup))
        {
            var mg = muscleGroup.Trim().ToLowerInvariant();
            query = query.Where(e => e.MuscleGroup != null && e.MuscleGroup.ToLower().Contains(mg));
        }

        var exercises = await query
            .OrderBy(e => e.Name)
            .Select(e => new
            {
                e.Id,
                e.Name,
                e.Category,
                e.MuscleGroup,
                e.TrackingType
            })
            .ToListAsync(cancellationToken);

        return new { exercises };
    }

    private async Task<object> ProposeRoutineAsync(
        Guid userId,
        JsonElement? args,
        CoachToolExecutionContext context,
        CancellationToken cancellationToken)
    {
        var name = GetString(args, "name");
        if (string.IsNullOrWhiteSpace(name))
        {
            return new { error = "Routine name is required." };
        }

        var notes = GetString(args, "notes");
        if (args is null || !args.Value.TryGetProperty("exercises", out var exercisesEl) || exercisesEl.ValueKind != JsonValueKind.Array)
        {
            return new { error = "exercises array is required." };
        }

        var requestedIds = new List<Guid>();
        var items = new List<(Guid ExerciseId, int Sets, int? Reps, decimal? Weight, int? Sec, string? Notes)>();

        foreach (var item in exercisesEl.EnumerateArray())
        {
            var idStr = GetString(item, "exercise_id");
            if (!Guid.TryParse(idStr, out var exerciseId))
            {
                return new { error = $"Invalid exercise_id '{idStr}'. Use get_exercise_catalog to fetch valid UUIDs." };
            }

            requestedIds.Add(exerciseId);
            items.Add((
                exerciseId,
                GetInt(item, "target_sets", 3, 1, 20),
                GetNullableInt(item, "target_reps"),
                GetNullableDecimal(item, "target_weight"),
                GetNullableInt(item, "target_sec"),
                GetString(item, "notes")
            ));
        }

        if (items.Count == 0)
        {
            return new { error = "At least one exercise is required." };
        }

        var catalogMap = await db.Exercises
            .AsNoTracking()
            .Where(e => requestedIds.Contains(e.Id) && (e.CreatedBy == null || e.CreatedBy == userId))
            .ToDictionaryAsync(e => e.Id, cancellationToken);

        var missing = requestedIds.Where(id => !catalogMap.ContainsKey(id)).Distinct().ToList();
        if (missing.Count > 0)
        {
            return new { error = $"Unknown exercise_id(s): {string.Join(", ", missing)}. Call get_exercise_catalog first." };
        }

        var proposed = new ProposedRoutineDto(
            name.Trim(),
            string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            items.Select(i =>
            {
                var ex = catalogMap[i.ExerciseId];
                return new ProposedRoutineExerciseDto(
                    ex.Id,
                    ex.Name,
                    ex.TrackingType,
                    i.Sets,
                    i.Reps,
                    i.Weight,
                    i.Sec,
                    i.Notes);
            }).ToList()
        );

        context.ProposedRoutine = proposed;
        return new { status = "draft_ready", routineName = proposed.Name, exerciseCount = proposed.Exercises.Count };
    }

    private static string? GetString(JsonElement? el, string property) =>
        el is not null && el.Value.ValueKind == JsonValueKind.Object && el.Value.TryGetProperty(property, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    private static int GetInt(JsonElement? el, string property, int fallback, int min, int max)
    {
        if (el is not null && el.Value.ValueKind == JsonValueKind.Object && el.Value.TryGetProperty(property, out var prop) && prop.TryGetInt32(out var val))
        {
            return Math.Clamp(val, min, max);
        }
        return fallback;
    }

    private static int? GetNullableInt(JsonElement el, string property) =>
        el.TryGetProperty(property, out var prop) && prop.TryGetInt32(out var val) ? val : null;

    private static decimal? GetNullableDecimal(JsonElement el, string property) =>
        el.TryGetProperty(property, out var prop) && prop.TryGetDecimal(out var val) ? val : null;
}
