namespace Trakker.Api.Contracts;

public record ExerciseDto(
    Guid Id,
    Guid? CreatedBy,
    string Name,
    string Category,
    string? MuscleGroup,
    string TrackingType,
    int? DefaultRestSec,
    bool IsCustom
);

public record CreateExerciseRequest(
    string Name,
    string Category,
    string? MuscleGroup,
    string TrackingType,
    int? DefaultRestSec
);
