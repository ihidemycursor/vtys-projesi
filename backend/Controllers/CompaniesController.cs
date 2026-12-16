using Microsoft.AspNetCore.Mvc;
using unplayd.Companies;

namespace unplayd.Controllers;

[ApiController]
[Route("api/companies")]
public class CompaniesController(CompanyRepository companies) : ControllerBase
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

    /// <summary>
    /// A cached company and a page of the games it worked on (newest release
    /// first, with its roles in each). Public. <c>limit</c> and <c>offset</c>
    /// page the games. A company that is not in the database is 404; unlike
    /// games it is not queued for caching.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(
        int id, [FromQuery] int limit = DefaultPageSize, [FromQuery] int offset = 0, CancellationToken ct = default)
    {
        if (id <= 0)
            return BadRequest("Company ids are positive.");
        if (limit is < 1 or > MaxPageSize)
            return BadRequest($"limit must be 1 to {MaxPageSize}.");
        if (offset < 0)
            return BadRequest("offset must not be negative.");

        var company = await companies.GetAsync(id, ct);
        if (company is null)
            return NotFound("There is no such company.");

        var games = await companies.GamesAsync(id, limit, offset, ct);
        return Ok(new
        {
            company.Id,
            company.Name,
            company.Slug,
            company.Country,
            company.Description,
            company.StartDate,
            company.Url,
            company.CreatedAt,
            company.UpdatedAt,
            company.CachedAt,
            games = new { total = games.Total, limit, offset, items = games.Items },
        });
    }
}
