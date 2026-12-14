using Trakker.Api.Contracts;
using Trakker.Api.Domain.Entities;

namespace Trakker.Api.Services;

public static class DtoMappers
{
    public static ExerciseDto ToDto(this Exercise e) =>
        new(
            e.Id,
            e.CreatedBy,
            e.Name,
            e.Category,
            e.MuscleGroup,
            e.TrackingType,
            e.DefaultRestSec,
            e.CreatedBy.HasValue
        );

    public static RoutineDto ToDto(this Routine r) =>
        new(
            r.Id,
            r.Name,
            r.Notes,
            r.IsArchived,
            r.CreatedAt,
            r.UpdatedAt,
            r.RoutineExercises
                .OrderBy(re => re.SortOrder)
                .Select(re => new RoutineExerciseDto(
                    re.Id,
                    re.ExerciseId,
                    re.Exercise.Name,
                    re.Exercise.Category,
                    re.Exercise.MuscleGroup,
                    re.Exercise.TrackingType,
                    re.Exercise.DefaultRestSec,
                    re.SortOrder,
                    re.TargetSets,
                    re.TargetReps,
                    re.TargetWeight,
                    re.TargetSec,
                    re.Notes))
                .ToList()
        );

    public static WorkoutSessionSummaryDto ToSummaryDto(this WorkoutSession s)
    {
        var completedSets = s.SessionExercises
            .SelectMany(se => se.Sets)
            .Where(st => st.IsCompleted)
            .ToList();

        var totalVolume = completedSets
            .Where(st => !st.IsWarmup && st.Weight.HasValue && st.Reps.HasValue)
            .Sum(st => st.Weight!.Value * st.Reps!.Value);

        return new WorkoutSessionSummaryDto(
            s.Id,
            s.RoutineId,
            s.Title,
            s.Source,
            s.ActivityType,
            s.Status,
            s.StartedAt,
            s.CompletedAt,
            s.DurationSeconds,
            s.DistanceMeters,
            s.ElevationGainM,
            s.Notes,
            s.SessionExercises.Count,
            completedSets.Count,
            totalVolume
        );
    }

    public static WorkoutSessionDetailDto ToDetailDto(this WorkoutSession s) =>
        new(
            s.Id,
            s.RoutineId,
            s.Title,
            s.Source,
            s.ActivityType,
            s.Status,
            s.StartedAt,
            s.CompletedAt,
            s.DurationSeconds,
            s.DistanceMeters,
            s.ElevationGainM,
            s.ExternalActivityId,
            s.Notes,
            s.SessionExercises
                .OrderBy(se => se.SortOrder)
                .Select(se => new SessionExerciseDto(
                    se.Id,
                    se.ExerciseId,
                    se.Exercise.Name,
                    se.Exercise.Category,
                    se.Exercise.MuscleGroup,
                    se.Exercise.TrackingType,
                    se.Exercise.DefaultRestSec,
                    se.SortOrder,
                    se.AddedOnTheFly,
                    se.Notes,
                    se.Sets
                        .OrderBy(st => st.SetNumber)
                        .Select(st => new ExerciseSetDto(
                            st.Id,
                            st.SetNumber,
                            st.Reps,
                            st.Weight,
                            st.DurationSeconds,
                            st.Rpe,
                            st.IsWarmup,
                            st.IsCompleted,
                            st.CompletedAt))
                        .ToList()))
                .ToList()
        );
}
