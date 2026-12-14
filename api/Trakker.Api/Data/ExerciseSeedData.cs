using Trakker.Api.Domain.Entities;

namespace Trakker.Api.Data;

public static class ExerciseSeedData
{
    private static readonly DateTimeOffset SeedTimestamp = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly IReadOnlyList<Exercise> SeedExercises =
    [
        // Strength (18)
        Create("10000000-0000-0000-0000-000000000001", "Barbell Bench Press", "strength", "chest", "weight_reps", 120),
        Create("10000000-0000-0000-0000-000000000002", "Incline Dumbbell Press", "strength", "chest", "weight_reps", 90),
        Create("10000000-0000-0000-0000-000000000003", "Cable Chest Fly", "strength", "chest", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000004", "Push-Up", "strength", "chest", "bodyweight_reps", 60),
        Create("10000000-0000-0000-0000-000000000005", "Barbell Back Squat", "strength", "legs", "weight_reps", 150),
        Create("10000000-0000-0000-0000-000000000006", "Romanian Deadlift", "strength", "hamstrings", "weight_reps", 120),
        Create("10000000-0000-0000-0000-000000000007", "Conventional Deadlift", "strength", "back", "weight_reps", 180),
        Create("10000000-0000-0000-0000-000000000008", "Bulgarian Split Squat", "strength", "legs", "weight_reps", 90),
        Create("10000000-0000-0000-0000-000000000009", "Leg Press", "strength", "legs", "weight_reps", 90),
        Create("10000000-0000-0000-0000-000000000010", "Standing Calf Raise", "strength", "calves", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000011", "Overhead Barbell Press", "strength", "shoulders", "weight_reps", 120),
        Create("10000000-0000-0000-0000-000000000012", "Dumbbell Lateral Raise", "strength", "shoulders", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000013", "Pull-Up", "strength", "back", "bodyweight_reps", 90),
        Create("10000000-0000-0000-0000-000000000014", "Lat Pulldown", "strength", "back", "weight_reps", 90),
        Create("10000000-0000-0000-0000-000000000015", "Bent-Over Barbell Row", "strength", "back", "weight_reps", 90),
        Create("10000000-0000-0000-0000-000000000016", "Face Pull", "strength", "shoulders", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000017", "Barbell Bicep Curl", "strength", "biceps", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000018", "Tricep Rope Pushdown", "strength", "triceps", "weight_reps", 60),

        // Core (5)
        Create("10000000-0000-0000-0000-000000000019", "Plank", "core", "core", "duration", 60),
        Create("10000000-0000-0000-0000-000000000020", "Hanging Leg Raise", "core", "core", "bodyweight_reps", 60),
        Create("10000000-0000-0000-0000-000000000021", "Ab Wheel Rollout", "core", "core", "bodyweight_reps", 60),
        Create("10000000-0000-0000-0000-000000000022", "Cable Crunch", "core", "core", "weight_reps", 60),
        Create("10000000-0000-0000-0000-000000000023", "Dead Bug", "core", "core", "bodyweight_reps", 45),

        // Cardio (4)
        Create("10000000-0000-0000-0000-000000000024", "Treadmill Run", "cardio", "cardiovascular", "distance_duration", 60),
        Create("10000000-0000-0000-0000-000000000025", "Stationary Bike", "cardio", "cardiovascular", "distance_duration", 60),
        Create("10000000-0000-0000-0000-000000000026", "Rowing Machine", "cardio", "full_body", "distance_duration", 60),
        Create("10000000-0000-0000-0000-000000000027", "Jump Rope", "cardio", "cardiovascular", "duration", 60),

        // Mobility (3)
        Create("10000000-0000-0000-0000-000000000028", "World's Greatest Stretch", "mobility", "hips", "duration", 30),
        Create("10000000-0000-0000-0000-000000000029", "Thoracic Spine Rotation", "mobility", "back", "duration", 30),
        Create("10000000-0000-0000-0000-000000000030", "Foam Rolling", "mobility", "full_body", "duration", 30),
    ];

    private static Exercise Create(
        string id,
        string name,
        string category,
        string muscleGroup,
        string trackingType,
        int defaultRestSec) => new()
    {
        Id = Guid.Parse(id),
        CreatedBy = null,
        Name = name,
        Category = category,
        MuscleGroup = muscleGroup,
        TrackingType = trackingType,
        DefaultRestSec = defaultRestSec,
        CreatedAt = SeedTimestamp
    };
}
