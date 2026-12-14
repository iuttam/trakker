using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Trakker.Api.Auth;
using Trakker.Api.Contracts;
using Trakker.Api.Data;
using Trakker.Api.Domain.Entities;
using Trakker.Api.Services;

namespace Trakker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/routines")]
public class RoutinesController(TrakkerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RoutineDto>>> List(
        [FromQuery] bool includeArchived = false,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserId();

        var query = db.Routines
            .AsNoTracking()
            .Include(r => r.RoutineExercises)
            .ThenInclude(re => re.Exercise)
            .Where(r => r.UserId == userId);

        if (!includeArchived)
        {
            query = query.Where(r => !r.IsArchived);
        }

        var routines = await query
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync(cancellationToken);

        return Ok(routines.Select(r => r.ToDto()).ToList());
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<RoutineDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var routine = await db.Routines
            .AsNoTracking()
            .Include(r => r.RoutineExercises)
            .ThenInclude(re => re.Exercise)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (routine is null)
        {
            return NotFound();
        }

        return Ok(routine.ToDto());
    }

    [HttpPost]
    public async Task<ActionResult<RoutineDto>> Create(
        [FromBody] UpsertRoutineRequest request,
        CancellationToken cancellationToken)
    {
        var validationError = await ValidateRoutineRequestAsync(request, User.GetUserId(), cancellationToken);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var userId = User.GetUserId();
        var now = DateTimeOffset.UtcNow;

        var routine = new Routine
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = request.Name.Trim(),
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            IsArchived = false,
            CreatedAt = now,
            UpdatedAt = now
        };

        for (var i = 0; i < request.Exercises.Count; i++)
        {
            var item = request.Exercises[i];
            routine.RoutineExercises.Add(new RoutineExercise
            {
                Id = Guid.NewGuid(),
                RoutineId = routine.Id,
                ExerciseId = item.ExerciseId,
                SortOrder = i,
                TargetSets = item.TargetSets,
                TargetReps = item.TargetReps,
                TargetWeight = item.TargetWeight,
                TargetSec = item.TargetSec,
                Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim()
            });
        }

        db.Routines.Add(routine);
        await db.SaveChangesAsync(cancellationToken);

        var created = await db.Routines
            .AsNoTracking()
            .Include(r => r.RoutineExercises)
            .ThenInclude(re => re.Exercise)
            .FirstAsync(r => r.Id == routine.Id, cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created.ToDto());
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<RoutineDto>> Update(
        Guid id,
        [FromBody] UpsertRoutineRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var routine = await db.Routines
            .Include(r => r.RoutineExercises)
            .FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (routine is null)
        {
            return NotFound();
        }

        var validationError = await ValidateRoutineRequestAsync(request, userId, cancellationToken);
        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        routine.Name = request.Name.Trim();
        routine.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        routine.UpdatedAt = DateTimeOffset.UtcNow;

        db.RoutineExercises.RemoveRange(routine.RoutineExercises);
        routine.RoutineExercises.Clear();

        for (var i = 0; i < request.Exercises.Count; i++)
        {
            var item = request.Exercises[i];
            db.RoutineExercises.Add(new RoutineExercise
            {
                Id = Guid.NewGuid(),
                RoutineId = routine.Id,
                ExerciseId = item.ExerciseId,
                SortOrder = i,
                TargetSets = item.TargetSets,
                TargetReps = item.TargetReps,
                TargetWeight = item.TargetWeight,
                TargetSec = item.TargetSec,
                Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim()
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        var updated = await db.Routines
            .AsNoTracking()
            .Include(r => r.RoutineExercises)
            .ThenInclude(re => re.Exercise)
            .FirstAsync(r => r.Id == routine.Id, cancellationToken);

        return Ok(updated.ToDto());
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] bool hard = false,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserId();
        var routine = await db.Routines.FirstOrDefaultAsync(r => r.Id == id && r.UserId == userId, cancellationToken);

        if (routine is null)
        {
            return NotFound();
        }

        if (hard)
        {
            db.Routines.Remove(routine);
        }
        else
        {
            routine.IsArchived = true;
            routine.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private async Task<string?> ValidateRoutineRequestAsync(
        UpsertRoutineRequest request,
        Guid userId,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
        {
            return "Routine name is required (max 120 characters).";
        }

        if (request.Exercises is null || request.Exercises.Count == 0)
        {
            return "Routine must include at least one exercise.";
        }

        foreach (var ex in request.Exercises)
        {
            if (ex.TargetSets is < 1 or > 30)
            {
                return "Each exercise must have between 1 and 30 target sets.";
            }

            if (ex.TargetReps is < 0 or > 1000)
            {
                return "TargetReps must be between 0 and 1000.";
            }

            if (ex.TargetWeight is < 0 or > 9999.99m)
            {
                return "TargetWeight must be between 0 and 9999.99.";
            }

            if (ex.TargetSec is < 0 or > 86400)
            {
                return "TargetSec must be between 0 and 86400.";
            }
        }

        var requestedIds = request.Exercises.Select(e => e.ExerciseId).Distinct().ToList();
        var accessibleCount = await db.Exercises
            .CountAsync(e => requestedIds.Contains(e.Id) && (e.CreatedBy == null || e.CreatedBy == userId), cancellationToken);

        if (accessibleCount != requestedIds.Count)
        {
            return "One or more selected exercises do not exist or are not accessible.";
        }

        return null;
    }
}
