namespace Trakker.Api.Contracts;

public record RoutineExerciseDto(
    Guid Id,
    Guid ExerciseId,
    string ExerciseName,
    string Category,
    string? MuscleGroup,
    string TrackingType,
    int? DefaultRestSec,
    int SortOrder,
    int TargetSets,
    int? TargetReps,
    decimal? TargetWeight,
    int? TargetSec,
    string? Notes
);

public record RoutineDto(
    Guid Id,
    string Name,
    string? Notes,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<RoutineExerciseDto> Exercises
);

public record UpsertRoutineExerciseRequest(
    Guid ExerciseId,
    int TargetSets,
    int? TargetReps,
    decimal? TargetWeight,
    int? TargetSec,
    string? Notes
);

public record UpsertRoutineRequest(
    string Name,
    string? Notes,
    IReadOnlyList<UpsertRoutineExerciseRequest> Exercises
);
