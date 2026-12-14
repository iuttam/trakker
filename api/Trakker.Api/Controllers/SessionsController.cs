using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trakker.Api.Auth;
using Trakker.Api.Contracts;
using Trakker.Api.Data;
using Trakker.Api.Domain;
using Trakker.Api.Domain.Entities;
using Trakker.Api.Services;

namespace Trakker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sessions")]
public class SessionsController(TrakkerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<WorkoutSessionSummaryDto>>> List(
        [FromQuery] string status = "completed",
        [FromQuery] int limit = 25,
        [FromQuery] int offset = 0,
        CancellationToken cancellationToken = default)
    {
        var normalizedStatus = status.Trim().ToLowerInvariant();
        if (!DomainConstants.SessionStatuses.Contains(normalizedStatus))
        {
            return BadRequest(new { error = "Status must be 'in_progress', 'completed', or 'discarded'." });
        }

        limit = Math.Clamp(limit, 1, 100);
        offset = Math.Max(0, offset);

        var userId = User.GetUserId();

        var sessions = await db.WorkoutSessions
            .AsNoTracking()
            .Include(s => s.SessionExercises)
            .ThenInclude(se => se.Sets)
            .Where(s => s.UserId == userId && s.Status == normalizedStatus)
            .OrderByDescending(s => s.StartedAt)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return Ok(sessions.Select(s => s.ToSummaryDto()).ToList());
    }

    [HttpGet("active")]
    public async Task<ActionResult<WorkoutSessionDetailDto>> GetActive(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var active = await LoadSessionDetailQuery(userId)
            .Where(s => s.Status == "in_progress")
            .OrderByDescending(s => s.StartedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (active is null)
        {
            return NoContent();
        }

        return Ok(active.ToDetailDto());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<WorkoutSessionDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var session = await LoadSessionDetailQuery(userId)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (session is null)
        {
            return NotFound();
        }

        return Ok(session.ToDetailDto());
    }

    [HttpPost("start")]
    public async Task<ActionResult<WorkoutSessionDetailDto>> Start(
        [FromBody] StartSessionRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;

        Routine? routine = null;
        if (request?.RoutineId is Guid routineId)
        {
            routine = await db.Routines
                .AsNoTracking()
                .Include(r => r.RoutineExercises)
                .ThenInclude(re => re.Exercise)
                .FirstOrDefaultAsync(r => r.Id == routineId && r.UserId == userId, cancellationToken);

            if (routine is null)
            {
                return NotFound(new { error = "Routine not found." });
            }
        }

        var title = !string.IsNullOrWhiteSpace(request?.Title)
            ? request.Title.Trim()
            : routine?.Name ?? "Quick Workout";

        if (title.Length > 150)
        {
            title = title[..150];
        }

        var activityType = string.IsNullOrWhiteSpace(request?.ActivityType)
            ? "strength"
            : request.ActivityType.Trim().ToLowerInvariant();

        var session = new WorkoutSession
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            RoutineId = routine?.Id,
            Title = title,
            Source = "manual",
            ActivityType = activityType,
            Status = "in_progress",
            StartedAt = now,
            CreatedAt = now
        };

        if (routine is not null)
        {
            foreach (var re in routine.RoutineExercises.OrderBy(x => x.SortOrder))
            {
                var sessionExercise = new SessionExercise
                {
                    Id = Guid.NewGuid(),
                    SessionId = session.Id,
                    ExerciseId = re.ExerciseId,
                    SortOrder = re.SortOrder,
                    AddedOnTheFly = false,
                    Notes = re.Notes
                };

                var setCount = Math.Max(1, re.TargetSets);
                for (var setNum = 1; setNum <= setCount; setNum++)
                {
                    sessionExercise.Sets.Add(new ExerciseSet
                    {
                        Id = Guid.NewGuid(),
                        SessionExerciseId = sessionExercise.Id,
                        SetNumber = setNum,
                        Reps = re.TargetReps,
                        Weight = re.TargetWeight,
                        DurationSeconds = re.TargetSec,
                        IsWarmup = false,
                        IsCompleted = false
                    });
                }

                session.SessionExercises.Add(sessionExercise);
            }
        }

        db.WorkoutSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        var created = await LoadSessionDetailQuery(userId)
            .FirstAsync(s => s.Id == session.Id, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created.ToDetailDto());
    }

    [HttpPost("{id:guid}/exercises")]
    public async Task<ActionResult<SessionExerciseDto>> AddExercise(
        Guid id,
        [FromBody] AddSessionExerciseRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var session = await db.WorkoutSessions
            .Include(s => s.SessionExercises)
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

        if (session is null)
        {
            return NotFound();
        }

        if (session.Status != "in_progress")
        {
            return Conflict(new { error = "Cannot modify exercises of a session that is not in progress." });
        }

        var exercise = await db.Exercises
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.Id == request.ExerciseId && (e.CreatedBy == null || e.CreatedBy == userId),
                cancellationToken);

        if (exercise is null)
        {
            return BadRequest(new { error = "Exercise not found or not accessible." });
        }

        var nextSortOrder = session.SessionExercises.Count == 0
            ? 0
            : session.SessionExercises.Max(se => se.SortOrder) + 1;

        var initialSets = Math.Clamp(request.InitialSets ?? 3, 1, 20);
        var sessionExercise = new SessionExercise
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            ExerciseId = exercise.Id,
            SortOrder = nextSortOrder,
            AddedOnTheFly = true,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
        };

        for (var setNum = 1; setNum <= initialSets; setNum++)
        {
            sessionExercise.Sets.Add(new ExerciseSet
            {
                Id = Guid.NewGuid(),
                SessionExerciseId = sessionExercise.Id,
                SetNumber = setNum,
                IsWarmup = false,
                IsCompleted = false
            });
        }

        db.SessionExercises.Add(sessionExercise);
        await db.SaveChangesAsync(cancellationToken);

        var dto = new SessionExerciseDto(
            sessionExercise.Id,
            exercise.Id,
            exercise.Name,
            exercise.Category,
            exercise.MuscleGroup,
            exercise.TrackingType,
            exercise.DefaultRestSec,
            sessionExercise.SortOrder,
            sessionExercise.AddedOnTheFly,
            sessionExercise.Notes,
            sessionExercise.Sets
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
                .ToList()
        );

        return Ok(dto);
    }

    [HttpDelete("{id:guid}/exercises/{sessionExerciseId:guid}")]
    public async Task<IActionResult> RemoveExercise(
        Guid id,
        Guid sessionExerciseId,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var sessionExercise = await db.SessionExercises
            .Include(se => se.Session)
            .FirstOrDefaultAsync(
                se => se.Id == sessionExerciseId && se.SessionId == id && se.Session.UserId == userId,
                cancellationToken);

        if (sessionExercise is null)
        {
            return NotFound();
        }

        if (sessionExercise.Session.Status != "in_progress")
        {
            return Conflict(new { error = "Cannot modify exercises of a session that is not in progress." });
        }

        db.SessionExercises.Remove(sessionExercise);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/exercises/{sessionExerciseId:guid}/sets")]
    public async Task<ActionResult<ExerciseSetDto>> AddSet(
        Guid id,
        Guid sessionExerciseId,
        [FromBody] AddSetRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var sessionExercise = await db.SessionExercises
            .Include(se => se.Session)
            .Include(se => se.Sets)
            .FirstOrDefaultAsync(
                se => se.Id == sessionExerciseId && se.SessionId == id && se.Session.UserId == userId,
                cancellationToken);

        if (sessionExercise is null)
        {
            return NotFound();
        }

        if (sessionExercise.Session.Status != "in_progress")
        {
            return Conflict(new { error = "Cannot add sets to a session that is not in progress." });
        }

        var lastSet = sessionExercise.Sets.OrderByDescending(st => st.SetNumber).FirstOrDefault();
        var nextSetNumber = (lastSet?.SetNumber ?? 0) + 1;

        var newSet = new ExerciseSet
        {
            Id = Guid.NewGuid(),
            SessionExerciseId = sessionExercise.Id,
            SetNumber = nextSetNumber,
            Reps = request?.Reps ?? lastSet?.Reps,
            Weight = request?.Weight ?? lastSet?.Weight,
            DurationSeconds = request?.DurationSeconds ?? lastSet?.DurationSeconds,
            IsWarmup = request?.IsWarmup ?? false,
            IsCompleted = false
        };

        db.ExerciseSets.Add(newSet);
        await db.SaveChangesAsync(cancellationToken);

        return Ok(new ExerciseSetDto(
            newSet.Id,
            newSet.SetNumber,
            newSet.Reps,
            newSet.Weight,
            newSet.DurationSeconds,
            newSet.Rpe,
            newSet.IsWarmup,
            newSet.IsCompleted,
            newSet.CompletedAt));
    }

    [HttpPatch("{id:guid}/sets/{setId:guid}")]
    public Task<ActionResult<ExerciseSetDto>> PatchSet(
        Guid id,
        Guid setId,
        [FromBody] UpdateSetRequest request,
        CancellationToken cancellationToken) =>
        UpdateSetInternalAsync(id, setId, request, replaceAllFields: false, cancellationToken);

    [HttpPut("{id:guid}/sets/{setId:guid}")]
    public Task<ActionResult<ExerciseSetDto>> PutSet(
        Guid id,
        Guid setId,
        [FromBody] UpdateSetRequest request,
        CancellationToken cancellationToken) =>
        UpdateSetInternalAsync(id, setId, request, replaceAllFields: true, cancellationToken);

    [HttpDelete("{id:guid}/sets/{setId:guid}")]
    public async Task<IActionResult> DeleteSet(
        Guid id,
        Guid setId,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var set = await db.ExerciseSets
            .Include(st => st.SessionExercise)
            .ThenInclude(se => se.Session)
            .Include(st => st.SessionExercise)
            .ThenInclude(se => se.Sets)
            .FirstOrDefaultAsync(
                st => st.Id == setId &&
                      st.SessionExercise.SessionId == id &&
                      st.SessionExercise.Session.UserId == userId,
                cancellationToken);

        if (set is null)
        {
            return NotFound();
        }

        if (set.SessionExercise.Session.Status != "in_progress")
        {
            return Conflict(new { error = "Cannot delete sets of a session that is not in progress." });
        }

        var siblingSets = set.SessionExercise.Sets
            .Where(st => st.Id != setId)
            .OrderBy(st => st.SetNumber)
            .ToList();

        db.ExerciseSets.Remove(set);

        for (var i = 0; i < siblingSets.Count; i++)
        {
            siblingSets[i].SetNumber = i + 1;
        }

        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/finish")]
    public async Task<ActionResult<WorkoutSessionDetailDto>> Finish(
        Guid id,
        [FromBody] FinishSessionRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var session = await LoadSessionDetailQuery(userId)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (session is null)
        {
            return NotFound();
        }

        if (session.Status != "in_progress")
        {
            return Conflict(new { error = "Only an in-progress session can be finished." });
        }

        var now = DateTimeOffset.UtcNow;
        session.Status = "completed";
        session.CompletedAt = now;
        session.DurationSeconds = request?.DurationSeconds is >= 0
            ? request.DurationSeconds.Value
            : Math.Max(0, (int)Math.Round((now - session.StartedAt).TotalSeconds));

        if (!string.IsNullOrWhiteSpace(request?.Title))
        {
            var trimmed = request.Title.Trim();
            session.Title = trimmed.Length > 150 ? trimmed[..150] : trimmed;
        }

        if (request?.Notes is not null)
        {
            session.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        }

        await db.SaveChangesAsync(cancellationToken);
        return Ok(session.ToDetailDto());
    }

    [HttpPost("{id:guid}/discard")]
    public async Task<IActionResult> Discard(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var session = await db.WorkoutSessions
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, cancellationToken);

        if (session is null)
        {
            return NotFound();
        }

        if (session.Status != "in_progress")
        {
            return Conflict(new { error = "Only an in-progress session can be discarded." });
        }

        session.Status = "discarded";
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<ActionResult<ExerciseSetDto>> UpdateSetInternalAsync(
        Guid sessionId,
        Guid setId,
        UpdateSetRequest request,
        bool replaceAllFields,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var set = await db.ExerciseSets
            .Include(st => st.SessionExercise)
            .ThenInclude(se => se.Session)
            .FirstOrDefaultAsync(
                st => st.Id == setId &&
                      st.SessionExercise.SessionId == sessionId &&
                      st.SessionExercise.Session.UserId == userId,
                cancellationToken);

        if (set is null)
        {
            return NotFound();
        }

        if (set.SessionExercise.Session.Status != "in_progress")
        {
            return Conflict(new { error = "Cannot update sets of a session that is not in progress." });
        }

        if (request.Reps is < 0 or > 10000 ||
            request.Weight is < 0 or > 9999.99m ||
            request.DurationSeconds is < 0 or > 86400 ||
            request.Rpe is < 1 or > 10)
        {
            return BadRequest(new { error = "Set field values are out of allowed range." });
        }

        if (replaceAllFields)
        {
            set.Reps = request.Reps;
            set.Weight = request.Weight;
            set.DurationSeconds = request.DurationSeconds;
            set.Rpe = request.Rpe;
        }
        else
        {
            if (request.Reps.HasValue) set.Reps = request.Reps.Value;
            if (request.Weight.HasValue) set.Weight = request.Weight.Value;
            if (request.DurationSeconds.HasValue) set.DurationSeconds = request.DurationSeconds.Value;
            if (request.Rpe.HasValue) set.Rpe = request.Rpe.Value;
        }

        if (request.IsWarmup.HasValue)
        {
            set.IsWarmup = request.IsWarmup.Value;
        }

        if (request.IsCompleted.HasValue)
        {
            set.IsCompleted = request.IsCompleted.Value;
            set.CompletedAt = request.IsCompleted.Value ? DateTimeOffset.UtcNow : null;
        }

        await db.SaveChangesAsync(cancellationToken);

        return Ok(new ExerciseSetDto(
            set.Id,
            set.SetNumber,
            set.Reps,
            set.Weight,
            set.DurationSeconds,
            set.Rpe,
            set.IsWarmup,
            set.IsCompleted,
            set.CompletedAt));
    }

    private IQueryable<WorkoutSession> LoadSessionDetailQuery(Guid userId) =>
        db.WorkoutSessions
            .Include(s => s.SessionExercises)
            .ThenInclude(se => se.Exercise)
            .Include(s => s.SessionExercises)
            .ThenInclude(se => se.Sets)
            .Where(s => s.UserId == userId);
}
