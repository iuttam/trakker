using Microsoft.EntityFrameworkCore;
using Trakker.Api.Domain.Entities;

namespace Trakker.Api.Data;

public class TrakkerDbContext(DbContextOptions<TrakkerDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<UserIdentity> UserIdentities => Set<UserIdentity>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Routine> Routines => Set<Routine>();
    public DbSet<RoutineExercise> RoutineExercises => Set<RoutineExercise>();
    public DbSet<WorkoutSession> WorkoutSessions => Set<WorkoutSession>();
    public DbSet<SessionExercise> SessionExercises => Set<SessionExercise>();
    public DbSet<ExerciseSet> ExerciseSets => Set<ExerciseSet>();
    public DbSet<CoachRecommendation> CoachRecommendations => Set<CoachRecommendation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isNpgsql = Database.IsNpgsql();

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
            entity.Property(e => e.DisplayName).HasColumnName("display_name").HasMaxLength(120).IsRequired();
            entity.Property(e => e.PreferredUnit).HasColumnName("preferred_unit").HasMaxLength(10).HasDefaultValue("lbs").IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").IsRequired();
            entity.HasIndex(e => e.Email).IsUnique();

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
                entity.Property(e => e.UpdatedAt).HasDefaultValueSql("NOW()");
            }
        });

        modelBuilder.Entity<UserIdentity>(entity =>
        {
            entity.ToTable("user_identities");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(30).IsRequired();
            entity.Property(e => e.ProviderUserId).HasColumnName("provider_user_id").HasMaxLength(255).IsRequired();
            entity.Property(e => e.AccessToken).HasColumnName("access_token");
            entity.Property(e => e.RefreshToken).HasColumnName("refresh_token");
            entity.Property(e => e.TokenExpiresAt).HasColumnName("token_expires_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasIndex(e => new { e.Provider, e.ProviderUserId }).IsUnique();
            entity.HasOne(e => e.User)
                .WithMany(u => u.Identities)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
            }
        });

        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.ToTable("exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(50).IsRequired();
            entity.Property(e => e.MuscleGroup).HasColumnName("muscle_group").HasMaxLength(50);
            entity.Property(e => e.TrackingType).HasColumnName("tracking_type").HasMaxLength(30).HasDefaultValue("weight_reps").IsRequired();
            entity.Property(e => e.DefaultRestSec).HasColumnName("default_rest_sec").HasDefaultValue(90);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasOne(e => e.Creator)
                .WithMany(u => u.CustomExercises)
                .HasForeignKey(e => e.CreatedBy)
                .OnDelete(DeleteBehavior.Cascade);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
            }

            entity.HasData(ExerciseSeedData.SeedExercises);
        });

        modelBuilder.Entity<Routine>(entity =>
        {
            entity.ToTable("routines");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(120).IsRequired();
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.IsArchived).HasColumnName("is_archived").HasDefaultValue(false).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").IsRequired();

            entity.HasOne(e => e.User)
                .WithMany(u => u.Routines)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
                entity.Property(e => e.UpdatedAt).HasDefaultValueSql("NOW()");
            }
        });

        modelBuilder.Entity<RoutineExercise>(entity =>
        {
            entity.ToTable("routine_exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.RoutineId).HasColumnName("routine_id").IsRequired();
            entity.Property(e => e.ExerciseId).HasColumnName("exercise_id").IsRequired();
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0).IsRequired();
            entity.Property(e => e.TargetSets).HasColumnName("target_sets").HasDefaultValue(3).IsRequired();
            entity.Property(e => e.TargetReps).HasColumnName("target_reps");
            entity.Property(e => e.TargetWeight).HasColumnName("target_weight").HasPrecision(6, 2);
            entity.Property(e => e.TargetSec).HasColumnName("target_sec");
            entity.Property(e => e.Notes).HasColumnName("notes");

            entity.HasOne(e => e.Routine)
                .WithMany(r => r.RoutineExercises)
                .HasForeignKey(e => e.RoutineId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Exercise)
                .WithMany()
                .HasForeignKey(e => e.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
            }
        });

        modelBuilder.Entity<WorkoutSession>(entity =>
        {
            entity.ToTable("workout_sessions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.RoutineId).HasColumnName("routine_id");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(150).IsRequired();
            entity.Property(e => e.Source).HasColumnName("source").HasMaxLength(20).HasDefaultValue("manual").IsRequired();
            entity.Property(e => e.ActivityType).HasColumnName("activity_type").HasMaxLength(40).HasDefaultValue("strength").IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("in_progress").IsRequired();
            entity.Property(e => e.StartedAt).HasColumnName("started_at").IsRequired();
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.DurationSeconds).HasColumnName("duration_seconds");
            entity.Property(e => e.DistanceMeters).HasColumnName("distance_meters").HasPrecision(10, 2);
            entity.Property(e => e.ElevationGainM).HasColumnName("elevation_gain_m").HasPrecision(8, 2);
            entity.Property(e => e.ExternalActivityId).HasColumnName("external_activity_id").HasMaxLength(100);
            entity.Property(e => e.ExternalMetadata).HasColumnName("external_metadata");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasIndex(e => e.ExternalActivityId).IsUnique();

            var recentIndex = entity.HasIndex(e => new { e.UserId, e.StartedAt })
                .HasDatabaseName("idx_workout_sessions_user_recent")
                .IsDescending(false, true);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.StartedAt).HasDefaultValueSql("NOW()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
                entity.Property(e => e.ExternalMetadata).HasColumnType("jsonb");
                recentIndex.HasFilter("status = 'completed'");
            }

            entity.HasOne(e => e.User)
                .WithMany(u => u.WorkoutSessions)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Routine)
                .WithMany()
                .HasForeignKey(e => e.RoutineId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SessionExercise>(entity =>
        {
            entity.ToTable("session_exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SessionId).HasColumnName("session_id").IsRequired();
            entity.Property(e => e.ExerciseId).HasColumnName("exercise_id").IsRequired();
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0).IsRequired();
            entity.Property(e => e.AddedOnTheFly).HasColumnName("added_on_the_fly").HasDefaultValue(false).IsRequired();
            entity.Property(e => e.Notes).HasColumnName("notes");

            entity.HasIndex(e => new { e.SessionId, e.SortOrder })
                .HasDatabaseName("idx_session_exercises_session");

            entity.HasOne(e => e.Session)
                .WithMany(s => s.SessionExercises)
                .HasForeignKey(e => e.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Exercise)
                .WithMany()
                .HasForeignKey(e => e.ExerciseId)
                .OnDelete(DeleteBehavior.Restrict);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
            }
        });

        modelBuilder.Entity<ExerciseSet>(entity =>
        {
            entity.ToTable("exercise_sets");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SessionExerciseId).HasColumnName("session_exercise_id").IsRequired();
            entity.Property(e => e.SetNumber).HasColumnName("set_number").IsRequired();
            entity.Property(e => e.Reps).HasColumnName("reps");
            entity.Property(e => e.Weight).HasColumnName("weight").HasPrecision(6, 2);
            entity.Property(e => e.DurationSeconds).HasColumnName("duration_seconds");
            entity.Property(e => e.Rpe).HasColumnName("rpe").HasPrecision(3, 1);
            entity.Property(e => e.IsWarmup).HasColumnName("is_warmup").HasDefaultValue(false).IsRequired();
            entity.Property(e => e.IsCompleted).HasColumnName("is_completed").HasDefaultValue(false).IsRequired();
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");

            entity.HasIndex(e => new { e.SessionExerciseId, e.SetNumber })
                .HasDatabaseName("idx_exercise_sets_exercise");

            entity.HasOne(e => e.SessionExercise)
                .WithMany(se => se.Sets)
                .HasForeignKey(e => e.SessionExerciseId)
                .OnDelete(DeleteBehavior.Cascade);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
            }
        });

        modelBuilder.Entity<CoachRecommendation>(entity =>
        {
            entity.ToTable("coach_recommendations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.RecommendationDate).HasColumnName("recommendation_date").IsRequired();
            entity.Property(e => e.LastSessionId).HasColumnName("last_session_id");
            entity.Property(e => e.Summary).HasColumnName("summary").IsRequired();
            entity.Property(e => e.SuggestedRoutineId).HasColumnName("suggested_routine_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").IsRequired();

            entity.HasIndex(e => new { e.UserId, e.RecommendationDate }).IsUnique();

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.LastSession)
                .WithMany()
                .HasForeignKey(e => e.LastSessionId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.SuggestedRoutine)
                .WithMany()
                .HasForeignKey(e => e.SuggestedRoutineId)
                .OnDelete(DeleteBehavior.SetNull);

            if (isNpgsql)
            {
                entity.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
                entity.Property(e => e.CreatedAt).HasDefaultValueSql("NOW()");
            }
        });
    }
}
