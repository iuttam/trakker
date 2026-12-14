namespace Trakker.Api.Domain.Entities;

public class Exercise
{
    public Guid Id { get; set; }
    public Guid? CreatedBy { get; set; } // NULL = seeded default
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty; // 'strength', 'core', 'cardio', 'mobility'
    public string? MuscleGroup { get; set; }
    public string TrackingType { get; set; } = "weight_reps"; // 'weight_reps', 'bodyweight_reps', 'duration', 'distance_duration'
    public int? DefaultRestSec { get; set; } = 90;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User? Creator { get; set; }
}
