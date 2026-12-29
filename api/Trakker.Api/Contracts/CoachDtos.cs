namespace Trakker.Api.Contracts;

public record CoachChatMessageDto(
    string Role,
    string Content
);

public record CoachChatRequest(
    string Message,
    IReadOnlyList<CoachChatMessageDto>? History = null
);

public record ProposedRoutineExerciseDto(
    Guid ExerciseId,
    string ExerciseName,
    string TrackingType,
    int TargetSets,
    int? TargetReps,
    decimal? TargetWeight,
    int? TargetSec,
    string? Notes
);

public record ProposedRoutineDto(
    string Name,
    string? Notes,
    IReadOnlyList<ProposedRoutineExerciseDto> Exercises
);

public record CoachChatResponse(
    string Reply,
    ProposedRoutineDto? ProposedRoutine = null
);

public record CoachRecommendationResponse(
    DateOnly Date,
    string Summary,
    Guid? SuggestedRoutineId,
    string? SuggestedRoutineName,
    bool FromCache,
    DateTimeOffset GeneratedAt
);
