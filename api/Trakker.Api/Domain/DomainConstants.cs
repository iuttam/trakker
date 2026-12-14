namespace Trakker.Api.Domain;

public static class DomainConstants
{
    public static readonly HashSet<string> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        "lbs", "kg"
    };

    public static readonly HashSet<string> ExerciseCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        "strength", "core", "cardio", "mobility"
    };

    public static readonly HashSet<string> TrackingTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "weight_reps", "bodyweight_reps", "duration", "distance_duration"
    };

    public static readonly HashSet<string> SessionStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "in_progress", "completed", "discarded"
    };

    public static readonly HashSet<string> AuthProviders = new(StringComparer.OrdinalIgnoreCase)
    {
        "google", "apple"
    };
}
