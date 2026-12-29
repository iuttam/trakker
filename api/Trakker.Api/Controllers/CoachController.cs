using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Trakker.Api.Auth;
using Trakker.Api.Coach;
using Trakker.Api.Contracts;

namespace Trakker.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/coach")]
public class CoachController(ICoachService coach) : ControllerBase
{
    [HttpPost("chat")]
    public Task<ActionResult<CoachChatResponse>> Chat(
        [FromBody] CoachChatRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Message))
        {
            return Task.FromResult<ActionResult<CoachChatResponse>>(
                BadRequest(new { error = "Message is required." }));
        }

        return ExecuteCoachAsync(
            () => coach.ChatAsync(User.GetUserId(), request, cancellationToken));
    }

    [HttpGet("recommendation")]
    public Task<ActionResult<CoachRecommendationResponse>> GetRecommendation(
        [FromQuery] bool refresh = false,
        CancellationToken cancellationToken = default)
    {
        return ExecuteCoachAsync(
            () => coach.GetRecommendationAsync(User.GetUserId(), refresh, cancellationToken));
    }

    private async Task<ActionResult<T>> ExecuteCoachAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return Ok(await action());
        }
        catch (GeminiRateLimitException)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests,
                new { error = "Coach is cooling down due to free-tier rate limits. Please try again in a minute." });
        }
        catch (GeminiConfigurationException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }
}
