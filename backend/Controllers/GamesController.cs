using Microsoft.AspNetCore.Mvc;
using unplayd.Caching;
using unplayd.Games;

namespace unplayd.Controllers;

[ApiController]
[Route("api/games")]
public class GamesController(GameRepository games, CacheQueue queue) : ControllerBase
{
    /// <summary>Pending cache items above which unknown games are no longer queued.</summary>
    private const int MaxQueuedForLookups = 1000;

    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;
    private const int MaxSearchLength = 100;

    /// <summary>
    /// A page of cached games with basic info (id, name, slug, first release
    /// date, cover), for lists such as the homepage. Public.
    /// Query: <c>limit</c> (1-100, default 20), <c>offset</c>, <c>sort</c>
    /// (<c>release</c> default, <c>name</c>, <c>rating</c> = average user review),
    /// <c>order</c> (<c>asc</c>/<c>desc</c>; default is desc for release and
    /// rating, asc for name), <c>q</c> (name contains, ignoring case),
    /// <c>genre</c> and <c>platform</c> (IGDB ids).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int limit = DefaultPageSize,
        [FromQuery] int offset = 0,
        [FromQuery] string sort = "release",
        [FromQuery] string? order = null,
        [FromQuery] string? q = null,
        [FromQuery] int? genre = null,
        [FromQuery] int? platform = null,
        CancellationToken ct = default)
    {
        if (limit is < 1 or > MaxPageSize)
            return BadRequest($"limit must be 1 to {MaxPageSize}.");
        if (offset < 0)
            return BadRequest("offset must not be negative.");

        sort = sort.ToLowerInvariant();
        if (sort is not ("release" or "name" or "rating"))
            return BadRequest("sort must be release, name or rating.");

        bool descending;
        switch (order?.ToLowerInvariant())
        {
            case null or "": descending = sort != "name"; break;
            case "asc": descending = false; break;
            case "desc": descending = true; break;
            default: return BadRequest("order must be asc or desc.");
        }

        var search = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        if (search is not null && search.Length > MaxSearchLength)
            return BadRequest($"q must be at most {MaxSearchLength} characters.");
        if (genre is <= 0 || platform is <= 0)
            return BadRequest("genre and platform are positive ids.");

        var page = await games.ListAsync(
            new GameListQuery(sort, descending, search, genre, platform, limit, offset), ct);

        return Ok(new
        {
            total = page.Total,
            limit,
            offset,
            games = page.Items,
        });
    }

    /// <summary>
    /// The genres and platforms (id and name) that games use, for building the
    /// <c>genre</c> and <c>platform</c> filters of the list. Public.
    /// </summary>
    [HttpGet("filters")]
    public async Task<IActionResult> Filters(CancellationToken ct) =>
        Ok(await games.GetFiltersAsync(ct));

    /// <summary>
    /// The same details as <c>GET /api/games/{id}</c>, found by slug. Only
    /// cached games can be found: a slug does not give an IGDB id, so an
    /// unknown slug is a plain 404 and nothing is queued.
    /// </summary>
    [HttpGet("by-slug/{slug}")]
    public async Task<IActionResult> GetBySlug(string slug, CancellationToken ct)
    {
        var id = await games.GetIdBySlugAsync(slug, ct);
        if (id is null)
            return NotFound();

        var game = await games.GetAsync(id.Value, ct);
        return game is null ? NotFound() : Ok(game);
    }

    /// <summary>
    /// A game with its cached details: status, type, genres, platforms,
    /// alternative names, cover, artworks, screenshots, involved companies and
    /// release dates. Reviews are not included (see the reviews endpoint).
    /// A game that is not cached is queued for caching and answered with 202.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id, CancellationToken ct)
    {
        if (id <= 0)
            return BadRequest("Game ids are positive.");

        var game = await games.GetAsync(id, ct);
        if (game is not null)
            return Ok(game);

        // Not cached yet. Queue it (the queue ignores a game that is already
        // waiting); the cache worker fetches it and its related rows.
        if (queue.Count >= MaxQueuedForLookups)
        {
            Response.Headers.RetryAfter = "60";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "The cache is busy. Try again later.");
        }

        queue.Enqueue(new CacheItem(CacheKind.Game, id));
        Response.Headers.RetryAfter = "10";
        return Accepted(new { gameId = id, status = "queued", message = "The game is being cached. Try again soon." });
    }
}
