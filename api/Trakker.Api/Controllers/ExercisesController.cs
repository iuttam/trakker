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
[Route("api/exercises")]
public class ExercisesController(TrakkerDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ExerciseDto>>> List(
        [FromQuery] string? category,
        [FromQuery] string? trackingType,
        [FromQuery] string? q,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var query = db.Exercises
            .AsNoTracking()
            .Where(e => e.CreatedBy == null || e.CreatedBy == userId);

        if (!string.IsNullOrWhiteSpace(category))
        {
            var normalizedCategory = category.Trim().ToLowerInvariant();
            query = query.Where(e => e.Category.ToLower() == normalizedCategory);
        }

        if (!string.IsNullOrWhiteSpace(trackingType))
        {
            var normalizedTracking = trackingType.Trim().ToLowerInvariant();
            query = query.Where(e => e.TrackingType.ToLower() == normalizedTracking);
        }

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLowerInvariant();
            query = query.Where(e =>
                e.Name.ToLower().Contains(term) ||
                (e.MuscleGroup != null && e.MuscleGroup.ToLower().Contains(term)));
        }

        var exercises = await query
            .OrderBy(e => e.Name)
            .Select(e => e.ToDto())
            .ToListAsync(cancellationToken);

        return Ok(exercises);
    }

    [HttpPost]
    public async Task<ActionResult<ExerciseDto>> Create(
        [FromBody] CreateExerciseRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120)
        {
            return BadRequest(new { error = "Exercise name is required (max 120 characters)." });
        }

        var category = request.Category?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!DomainConstants.ExerciseCategories.Contains(category))
        {
            return BadRequest(new { error = "Category must be one of: strength, core, cardio, mobility." });
        }

        var trackingType = string.IsNullOrWhiteSpace(request.TrackingType)
            ? "weight_reps"
            : request.TrackingType.Trim().ToLowerInvariant();

        if (!DomainConstants.TrackingTypes.Contains(trackingType))
        {
            return BadRequest(new { error = "TrackingType must be one of: weight_reps, bodyweight_reps, duration, distance_duration." });
        }

        if (request.DefaultRestSec is < 0 or > 3600)
        {
            return BadRequest(new { error = "DefaultRestSec must be between 0 and 3600." });
        }

        var userId = User.GetUserId();
        var exercise = new Exercise
        {
            Id = Guid.NewGuid(),
            CreatedBy = userId,
            Name = request.Name.Trim(),
            Category = category,
            MuscleGroup = string.IsNullOrWhiteSpace(request.MuscleGroup) ? null : request.MuscleGroup.Trim().ToLowerInvariant(),
            TrackingType = trackingType,
            DefaultRestSec = request.DefaultRestSec ?? 90,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Exercises.Add(exercise);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(List), new { id = exercise.Id }, exercise.ToDto());
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var exercise = await db.Exercises.FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (exercise is null)
        {
            return NotFound();
        }

        if (exercise.CreatedBy != userId)
        {
            return Forbid();
        }

        var isReferenced = await db.RoutineExercises.AnyAsync(re => re.ExerciseId == id, cancellationToken)
            || await db.SessionExercises.AnyAsync(se => se.ExerciseId == id, cancellationToken);

        if (isReferenced)
        {
            return Conflict(new { error = "Exercise is referenced by an existing routine or workout session." });
        }

        db.Exercises.Remove(exercise);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
