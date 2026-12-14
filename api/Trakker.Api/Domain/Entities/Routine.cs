namespace Trakker.Api.Domain.Entities;

public class Routine
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Notes { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public ICollection<RoutineExercise> RoutineExercises { get; set; } = new List<RoutineExercise>();
}

public class RoutineExercise
{
    public Guid Id { get; set; }
    public Guid RoutineId { get; set; }
    public Guid ExerciseId { get; set; }
    public int SortOrder { get; set; }
    public int TargetSets { get; set; } = 3;
    public int? TargetReps { get; set; }
    public decimal? TargetWeight { get; set; }
    public int? TargetSec { get; set; }
    public string? Notes { get; set; }

    public Routine Routine { get; set; } = null!;
    public Exercise Exercise { get; set; } = null!;
}
