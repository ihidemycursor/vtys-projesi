using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using unplayd.Reviews;

namespace unplayd.Controllers;

public sealed record CreateReviewRequest(int? GameId, string? Text, int? Rating);

[ApiController]
[Route("api/reviews")]
public class ReviewsController(ReviewRepository reviews) : ControllerBase
{
    private const int MaxTextLength = 5000;
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>
    /// The reviews of a game, newest first, one page at a time. Public: no
    /// session is needed.
    /// </summary>
    [HttpGet("~/api/games/{gameId:int}/reviews")]
    public async Task<IActionResult> ListForGame(
        int gameId, [FromQuery] int limit = DefaultPageSize, [FromQuery] int offset = 0, CancellationToken ct = default)
    {
        if (limit is < 1 or > MaxPageSize)
            return BadRequest($"limit must be 1 to {MaxPageSize}.");
        if (offset < 0)
            return BadRequest("offset must not be negative.");

        var page = await reviews.ListForGameAsync(gameId, limit, offset, ct);
        if (page is null)
            return NotFound("There is no such game.");

        return Ok(new
        {
            gameId,
            total = page.Total,
            limit,
            offset,
            reviews = page.Items.Select(r => new
            {
                id = r.Id,
                rating = r.Rating,
                text = r.Text,
                createdAt = r.CreatedAt,
                updatedAt = r.UpdatedAt,
                author = new
                {
                    id = r.AuthorId,
                    username = r.AuthorUsername,
                    icon = r.AuthorIconUrl is null ? null : new { url = r.AuthorIconUrl },
                },
            }),
        });
    }

    /// <summary>
    /// Writes a review for a game. The author is the signed-in user; the
    /// request cannot name another user. A user can review a game once (409 otherwise).
    /// </summary>
    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateReviewRequest request, CancellationToken ct)
    {
        var text = request.Text?.Trim();

        if (request.GameId is not > 0)
            return BadRequest("gameId must be a positive number.");
        if (request.Rating is not (>= 1 and <= 10))
            return BadRequest("rating must be between 1 and 10.");
        if (string.IsNullOrEmpty(text) || text.Length > MaxTextLength)
            return BadRequest($"text must be 1 to {MaxTextLength} characters.");

        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        var result = await reviews.CreateAsync(
            request.GameId.Value, userId, request.Rating.Value, text, ct);

        return result.Outcome switch
        {
            ReviewOutcome.GameNotFound => NotFound("There is no such game."),
            ReviewOutcome.AlreadyReviewed => Conflict("You have already reviewed this game."),
            _ => StatusCode(StatusCodes.Status201Created, new
            {
                id = result.Id,
                gameId = request.GameId,
                postedBy = userId,
                rating = request.Rating,
                text,
                createdAt = result.CreatedAt,
            }),
        };
    }

    /// <summary>
    /// Deletes one of the signed-in user's own reviews. A review that does not
    /// exist and a review of someone else give the same answer (404).
    /// </summary>
    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return await reviews.DeleteAsync(id, userId, ct)
            ? NoContent()
            : NotFound("There is no such review of yours.");
    }
}
