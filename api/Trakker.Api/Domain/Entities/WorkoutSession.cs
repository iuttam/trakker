namespace Trakker.Api.Domain.Entities;

public class WorkoutSession
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? RoutineId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Source { get; set; } = "manual"; // 'manual' | 'strava'
    public string ActivityType { get; set; } = "strength"; // 'strength', 'run', 'ride', 'hike'
    public string Status { get; set; } = "in_progress"; // 'in_progress' | 'completed' | 'discarded'
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
    public int? DurationSeconds { get; set; }
    public decimal? DistanceMeters { get; set; }
    public decimal? ElevationGainM { get; set; }
    public string? ExternalActivityId { get; set; }
    public string? ExternalMetadata { get; set; } // JSONB
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public Routine? Routine { get; set; }
    public ICollection<SessionExercise> SessionExercises { get; set; } = new List<SessionExercise>();
}

public class SessionExercise
{
    public Guid Id { get; set; }
    public Guid SessionId { get; set; }
    public Guid ExerciseId { get; set; }
    public int SortOrder { get; set; }
    public bool AddedOnTheFly { get; set; }
    public string? Notes { get; set; }

    public WorkoutSession Session { get; set; } = null!;
    public Exercise Exercise { get; set; } = null!;
    public ICollection<ExerciseSet> Sets { get; set; } = new List<ExerciseSet>();
}

public class ExerciseSet
{
    public Guid Id { get; set; }
    public Guid SessionExerciseId { get; set; }
    public int SetNumber { get; set; }
    public int? Reps { get; set; }
    public decimal? Weight { get; set; }
    public int? DurationSeconds { get; set; }
    public decimal? Rpe { get; set; }
    public bool IsWarmup { get; set; }
    public bool IsCompleted { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public SessionExercise SessionExercise { get; set; } = null!;
}
