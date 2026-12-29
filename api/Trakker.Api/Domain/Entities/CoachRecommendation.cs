namespace Trakker.Api.Domain.Entities;

public class CoachRecommendation
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public DateOnly RecommendationDate { get; set; }
    public Guid? LastSessionId { get; set; }
    public string Summary { get; set; } = string.Empty;
    public Guid? SuggestedRoutineId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public User User { get; set; } = null!;
    public WorkoutSession? LastSession { get; set; }
    public Routine? SuggestedRoutine { get; set; }
}
