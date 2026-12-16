using Npgsql;
using NpgsqlTypes;
using unplayd.Games;

namespace unplayd.Companies;

public sealed record CompanyRoles(bool Developer, bool Porting, bool Publisher, bool Supporting);

/// <summary>A game a company worked on, with the company's roles in it.</summary>
public sealed record CompanyGame(
    int Id, string Name, string? Slug, DateTimeOffset? FirstReleaseDate, GameListCover? Cover, CompanyRoles Roles);

public sealed record CompanyGamePage(int Total, IReadOnlyList<CompanyGame> Items);

public sealed record CompanyDetails(
    int Id,
    string Name,
    string? Slug,
    int? Country,
    string? Description,
    DateTimeOffset? StartDate,
    string? Url,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset CachedAt);

/// <summary>
/// SQL for reading companies. Statements are written out in full, parameterised
/// and prepared; every one takes the company id as @company.
/// </summary>
public sealed class CompanyRepository(NpgsqlDataSource dataSource)
{
    private const string CompanySql = """
        select id, name, slug, country, description, start_date, url, created_at, updated_at, cached_at
        from company
        where id = @company
        """;

    // A company can have several involved_company rows for one game; they count
    // as one game, and the roles of all its rows are combined.
    private const string GameCountSql = """
        select count(distinct ic.game)
        from involved_company ic
        join game g on g.id = ic.game
        where ic.company = @company
        """;

    private const string GamesSql = """
        select g.id, g.name, g.slug, g.first_release_date, cv.image_id, cv.url,
               coalesce(bool_or(ic.developer), false),
               coalesce(bool_or(ic.porting), false),
               coalesce(bool_or(ic.publisher), false),
               coalesce(bool_or(ic.supporting), false)
        from involved_company ic
        join game g on g.id = ic.game
        left join lateral (
            select c.image_id, c.url from cover c where c.game = g.id order by c.id limit 1
        ) cv on true
        where ic.company = @company
        group by g.id, cv.image_id, cv.url
        order by g.first_release_date desc nulls last, g.id
        limit @limit offset @offset
        """;

    /// <summary>Returns the company, or null when it is not cached.</summary>
    public async Task<CompanyDetails?> GetAsync(int companyId, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(CompanySql, conn);
        AddCompany(cmd, companyId);
        await cmd.PrepareAsync(ct);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct))
            return null;
        return new CompanyDetails(
            r.GetInt32(0), r.GetString(1), r.Str(2), r.Int(3), r.Str(4), r.Time(5), r.Str(6),
            r.Time(7), r.Time(8), r.GetFieldValue<DateTimeOffset>(9));
    }

    /// <summary>One page of the games the company worked on, newest release first.</summary>
    public async Task<CompanyGamePage> GamesAsync(int companyId, int limit, int offset, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        int total;
        await using (var count = new NpgsqlCommand(GameCountSql, conn))
        {
            AddCompany(count, companyId);
            await count.PrepareAsync(ct);
            total = (int)(long)(await count.ExecuteScalarAsync(ct))!;
        }

        var items = new List<CompanyGame>();
        await using (var list = new NpgsqlCommand(GamesSql, conn))
        {
            AddCompany(list, companyId);
            list.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });
            list.Parameters.Add(new NpgsqlParameter("offset", NpgsqlDbType.Integer) { Value = offset });
            await list.PrepareAsync(ct);
            await using var r = await list.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                var cover = r.IsDBNull(4) && r.IsDBNull(5) ? null : new GameListCover(r.Str(4), r.Str(5));
                items.Add(new CompanyGame(
                    r.GetInt32(0), r.GetString(1), r.Str(2), r.Time(3), cover,
                    new CompanyRoles(r.GetBoolean(6), r.GetBoolean(7), r.GetBoolean(8), r.GetBoolean(9))));
            }
        }
        return new CompanyGamePage(total, items);
    }

    private static void AddCompany(NpgsqlCommand cmd, int companyId) =>
        cmd.Parameters.Add(new NpgsqlParameter("company", NpgsqlDbType.Integer) { Value = companyId });
}
