namespace Trakker.Api.Contracts;

public record ExerciseSetDto(
    Guid Id,
    int SetNumber,
    int? Reps,
    decimal? Weight,
    int? DurationSeconds,
    decimal? Rpe,
    bool IsWarmup,
    bool IsCompleted,
    DateTimeOffset? CompletedAt
);

public record SessionExerciseDto(
    Guid Id,
    Guid ExerciseId,
    string ExerciseName,
    string Category,
    string? MuscleGroup,
    string TrackingType,
    int? DefaultRestSec,
    int SortOrder,
    bool AddedOnTheFly,
    string? Notes,
    IReadOnlyList<ExerciseSetDto> Sets
);

public record WorkoutSessionSummaryDto(
    Guid Id,
    Guid? RoutineId,
    string Title,
    string Source,
    string ActivityType,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int? DurationSeconds,
    decimal? DistanceMeters,
    decimal? ElevationGainM,
    string? Notes,
    int ExerciseCount,
    int CompletedSetCount,
    decimal TotalVolume
);

public record WorkoutSessionDetailDto(
    Guid Id,
    Guid? RoutineId,
    string Title,
    string Source,
    string ActivityType,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int? DurationSeconds,
    decimal? DistanceMeters,
    decimal? ElevationGainM,
    string? ExternalActivityId,
    string? Notes,
    IReadOnlyList<SessionExerciseDto> Exercises
);

public record StartSessionRequest(
    Guid? RoutineId,
    string? Title,
    string? ActivityType
);

public record AddSessionExerciseRequest(
    Guid ExerciseId,
    int? InitialSets,
    string? Notes
);

public record AddSetRequest(
    int? Reps,
    decimal? Weight,
    int? DurationSeconds,
    bool IsWarmup = false
);

public record UpdateSetRequest(
    int? Reps,
    decimal? Weight,
    int? DurationSeconds,
    decimal? Rpe,
    bool? IsWarmup,
    bool? IsCompleted
);

public record FinishSessionRequest(
    string? Title,
    string? Notes,
    int? DurationSeconds
);
