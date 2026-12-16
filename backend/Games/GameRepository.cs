using Npgsql;
using NpgsqlTypes;

namespace unplayd.Games;

public sealed record NamedRef(int Id, string? Name);

public sealed record GenreInfo(int Id, string Name, string? Slug, string? Url);

public sealed record PlatformInfo(
    int Id, string Name, string? Abbreviation, string? AlternativeName, int? Generation,
    string? Slug, string? Summary, string? Url);

public sealed record AlternativeNameInfo(int Id, string Name, string? Comment);

public sealed record ImageInfo(int Id, string? ImageId, string? Url, int? Width, int? Height, NamedRef? ImageType);

public sealed record CompanyInfo(
    int Id, string Name, string? Slug, int? Country, string? Description, DateTimeOffset? StartDate, string? Url);

public sealed record InvolvedCompanyInfo(
    int Id, bool? Developer, bool? Porting, bool? Publisher, bool? Supporting, CompanyInfo? Company);

public sealed record ReleaseDateInfo(int Id, DateTimeOffset Date, NamedRef? Platform, NamedRef? Region, NamedRef? Status);

public sealed record GameDetails(
    int Id,
    string Name,
    string? Slug,
    string? Summary,
    string? Storyline,
    string? Url,
    DateTimeOffset? CreatedAt,
    DateTimeOffset? UpdatedAt,
    DateTimeOffset? FirstReleaseDate,
    DateTimeOffset CachedAt,
    NamedRef? Status,
    NamedRef? Type,
    IReadOnlyList<GenreInfo> Genres,
    IReadOnlyList<PlatformInfo> Platforms,
    IReadOnlyList<AlternativeNameInfo> AlternativeNames,
    ImageInfo? Cover,
    IReadOnlyList<ImageInfo> Artworks,
    IReadOnlyList<ImageInfo> Screenshots,
    IReadOnlyList<InvolvedCompanyInfo> InvolvedCompanies,
    IReadOnlyList<ReleaseDateInfo> ReleaseDates);

/// <summary>What a list request asks for. Sort is "release", "name" or "rating".</summary>
public sealed record GameListQuery(
    string Sort, bool Descending, string? Search, int? GenreId, int? PlatformId, int Limit, int Offset);

public sealed record GameListItem(
    int Id, string Name, string? Slug, DateTimeOffset? FirstReleaseDate, GameListCover? Cover);

public sealed record GameListCover(string? ImageId, string? Url);

public sealed record GameListPage(int Total, IReadOnlyList<GameListItem> Items);

/// <summary>Readers for nullable columns.</summary>
internal static class ReaderExtensions
{
    public static string? Str(this NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetString(i);
    public static int? Int(this NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetInt32(i);
    public static bool? Bool(this NpgsqlDataReader r, int i) => r.IsDBNull(i) ? null : r.GetBoolean(i);

    public static DateTimeOffset? Time(this NpgsqlDataReader r, int i) =>
        r.IsDBNull(i) ? null : r.GetFieldValue<DateTimeOffset>(i);

    /// <summary>An id and name pair from a left join; null when the join found nothing.</summary>
    public static NamedRef? Ref(this NpgsqlDataReader r, int idColumn, int nameColumn) =>
        r.IsDBNull(idColumn) ? null : new NamedRef(r.GetInt32(idColumn), r.Str(nameColumn));
}

/// <summary>
/// SQL for reading a game and everything cached around it (reviews excluded).
/// Statements are written out in full, parameterised and prepared; every one
/// takes the game id as @game.
/// </summary>
public sealed record FilterOption(int Id, string Name);

public sealed record GameFilters(IReadOnlyList<FilterOption> Genres, IReadOnlyList<FilterOption> Platforms);

public sealed class GameRepository(NpgsqlDataSource dataSource)
{
    private const string GameSql = """
        select g.id, g.name, g.slug, g.summary, g.storyline, g.url,
               g.created_at, g.updated_at, g.first_release_date, g.cached_at,
               gs.id, gs.status, gt.id, gt.type
        from game g
        left join game_status gs on gs.id = g.game_status
        left join game_type gt on gt.id = g.game_type
        where g.id = @game
        """;

    // Only genres and platforms that at least one cached game uses, so every option gives results.
    private const string FilterGenresSql = """
        select ge.id, ge.name
        from genre ge
        where exists (select 1 from game_genre gg where gg.genre = ge.id)
        order by ge.name, ge.id
        """;

    private const string FilterPlatformsSql = """
        select p.id, p.name
        from platform p
        where exists (select 1 from game_platform gp where gp.platform = p.id)
        order by p.name, p.id
        """;

    private const string IdBySlugSql = "select id from game where slug = @slug";

    private const string GenresSql = """
        select ge.id, ge.name, ge.slug, ge.url
        from game_genre gg
        join genre ge on ge.id = gg.genre
        where gg.game = @game
        order by ge.name, ge.id
        """;

    private const string PlatformsSql = """
        select p.id, p.name, p.abbreviation, p.alternative_name, p.generation, p.slug, p.summary, p.url
        from game_platform gp
        join platform p on p.id = gp.platform
        where gp.game = @game
        order by p.name, p.id
        """;

    private const string AlternativeNamesSql = """
        select id, name, comment
        from alternative_name
        where game = @game
        order by id
        """;

    private const string CoverSql = """
        select c.id, c.image_id, c.url, c.width, c.height, it.id, it.name
        from cover c
        left join image_type it on it.id = c.image_type
        where c.game = @game
        order by c.id
        """;

    private const string ArtworksSql = """
        select a.id, a.image_id, a.url, a.width, a.height, it.id, it.name
        from artwork a
        left join image_type it on it.id = a.image_type
        where a.game = @game
        order by a.id
        """;

    private const string ScreenshotsSql = """
        select id, image_id, url, width, height
        from screenshot
        where game = @game
        order by id
        """;

    private const string InvolvedCompaniesSql = """
        select ic.id, ic.developer, ic.porting, ic.publisher, ic.supporting,
               c.id, c.name, c.slug, c.country, c.description, c.start_date, c.url
        from involved_company ic
        left join company c on c.id = ic.company
        where ic.game = @game
        order by ic.id
        """;

    private const string ReleaseDatesSql = """
        select rd.id, rd.date, p.id, p.name, rg.id, rg.region, st.id, st.name
        from release_date rd
        left join platform p on p.id = rd.platform
        left join release_date_region rg on rg.id = rd.release_region
        left join release_date_status st on st.id = rd.status
        where rd.game = @game
        order by rd.date, rd.id
        """;

    // The filters are optional: a null parameter switches its line off. The text
    // search uses position() and not LIKE, so % and _ in the search text are
    // plain characters.
    private const string ListCountSql = """
        select count(*)
        from game g
        where (@q::text is null or position(lower(@q::text) in lower(g.name)) > 0)
          and (@genre::integer is null
               or exists (select 1 from game_genre gg where gg.game = g.id and gg.genre = @genre::integer))
          and (@platform::integer is null
               or exists (select 1 from game_platform gp where gp.game = g.id and gp.platform = @platform::integer))
        """;

    // One statement for every sort: @sort picks which CASE expression has a
    // value, the others are null and do not affect the order. Games without a
    // release date (or without reviews, for "rating") always come last. The
    // average rating is the mean of our own reviews, computed only when asked.
    private const string ListSql = """
        select g.id, g.name, g.slug, g.first_release_date, cv.image_id, cv.url
        from game g
        left join lateral (
            select c.image_id, c.url from cover c where c.game = g.id order by c.id limit 1
        ) cv on true
        where (@q::text is null or position(lower(@q::text) in lower(g.name)) > 0)
          and (@genre::integer is null
               or exists (select 1 from game_genre gg where gg.game = g.id and gg.genre = @genre::integer))
          and (@platform::integer is null
               or exists (select 1 from game_platform gp where gp.game = g.id and gp.platform = @platform::integer))
        order by
            case when @sort = 'release' and @descending then g.first_release_date end desc nulls last,
            case when @sort = 'release' and not @descending then g.first_release_date end asc nulls last,
            case when @sort = 'name' and @descending then lower(g.name) end desc,
            case when @sort = 'name' and not @descending then lower(g.name) end asc,
            case when @sort = 'rating' and @descending
                 then (select avg(r.rating) from review r where r.game = g.id) end desc nulls last,
            case when @sort = 'rating' and not @descending
                 then (select avg(r.rating) from review r where r.game = g.id) end asc nulls last,
            g.id
        limit @limit offset @offset
        """;

    /// <summary>One page of cached games with basic info, and the total number that match.</summary>
    public async Task<GameListPage> ListAsync(GameListQuery query, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        int total;
        await using (var count = new NpgsqlCommand(ListCountSql, conn))
        {
            AddFilters(count, query);
            await count.PrepareAsync(ct);
            total = (int)(long)(await count.ExecuteScalarAsync(ct))!;
        }

        var items = new List<GameListItem>();
        await using (var list = new NpgsqlCommand(ListSql, conn))
        {
            AddFilters(list, query);
            list.Parameters.Add(new NpgsqlParameter("sort", NpgsqlDbType.Text) { Value = query.Sort });
            list.Parameters.Add(new NpgsqlParameter("descending", NpgsqlDbType.Boolean) { Value = query.Descending });
            list.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = query.Limit });
            list.Parameters.Add(new NpgsqlParameter("offset", NpgsqlDbType.Integer) { Value = query.Offset });
            await list.PrepareAsync(ct);
            await using var reader = await list.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                var cover = reader.IsDBNull(4) && reader.IsDBNull(5)
                    ? null
                    : new GameListCover(reader.Str(4), reader.Str(5));
                items.Add(new GameListItem(reader.GetInt32(0), reader.GetString(1), reader.Str(2), reader.Time(3), cover));
            }
        }
        return new GameListPage(total, items);
    }

    private static void AddFilters(NpgsqlCommand cmd, GameListQuery query)
    {
        cmd.Parameters.Add(new NpgsqlParameter("q", NpgsqlDbType.Text) { Value = (object?)query.Search ?? DBNull.Value });
        cmd.Parameters.Add(new NpgsqlParameter("genre", NpgsqlDbType.Integer) { Value = (object?)query.GenreId ?? DBNull.Value });
        cmd.Parameters.Add(new NpgsqlParameter("platform", NpgsqlDbType.Integer) { Value = (object?)query.PlatformId ?? DBNull.Value });
    }

    /// <summary>Returns the game with its cached details, or null when the game is not cached.</summary>
    public async Task<GameDetails?> GetAsync(int gameId, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        var head = await QueryAsync(conn, GameSql, gameId, r => (
            Id: r.GetInt32(0), Name: r.GetString(1), Slug: r.Str(2), Summary: r.Str(3), Storyline: r.Str(4),
            Url: r.Str(5), CreatedAt: r.Time(6), UpdatedAt: r.Time(7), FirstReleaseDate: r.Time(8),
            CachedAt: r.GetFieldValue<DateTimeOffset>(9),
            Status: r.Ref(10, 11), Type: r.Ref(12, 13)), ct);
        if (head.Count == 0)
            return null;
        var g = head[0];

        var genres = await QueryAsync(conn, GenresSql, gameId,
            r => new GenreInfo(r.GetInt32(0), r.GetString(1), r.Str(2), r.Str(3)), ct);
        var platforms = await QueryAsync(conn, PlatformsSql, gameId,
            r => new PlatformInfo(r.GetInt32(0), r.GetString(1), r.Str(2), r.Str(3), r.Int(4), r.Str(5), r.Str(6), r.Str(7)), ct);
        var alternativeNames = await QueryAsync(conn, AlternativeNamesSql, gameId,
            r => new AlternativeNameInfo(r.GetInt32(0), r.GetString(1), r.Str(2)), ct);
        var covers = await QueryAsync(conn, CoverSql, gameId, Image, ct);
        var artworks = await QueryAsync(conn, ArtworksSql, gameId, Image, ct);
        var screenshots = await QueryAsync(conn, ScreenshotsSql, gameId,
            r => new ImageInfo(r.GetInt32(0), r.Str(1), r.Str(2), r.Int(3), r.Int(4), null), ct);
        var involved = await QueryAsync(conn, InvolvedCompaniesSql, gameId, r => new InvolvedCompanyInfo(
            r.GetInt32(0), r.Bool(1), r.Bool(2), r.Bool(3), r.Bool(4),
            r.IsDBNull(5)
                ? null
                : new CompanyInfo(r.GetInt32(5), r.GetString(6), r.Str(7), r.Int(8), r.Str(9), r.Time(10), r.Str(11))), ct);
        var releaseDates = await QueryAsync(conn, ReleaseDatesSql, gameId, r => new ReleaseDateInfo(
            r.GetInt32(0), r.GetFieldValue<DateTimeOffset>(1), r.Ref(2, 3), r.Ref(4, 5), r.Ref(6, 7)), ct);

        return new GameDetails(
            g.Id, g.Name, g.Slug, g.Summary, g.Storyline, g.Url, g.CreatedAt, g.UpdatedAt, g.FirstReleaseDate,
            g.CachedAt, g.Status, g.Type, genres, platforms, alternativeNames, covers.FirstOrDefault(),
            artworks, screenshots, involved, releaseDates);
    }

    /// <summary>The genres and platforms that can be used as list filters.</summary>
    public async Task<GameFilters> GetFiltersAsync(CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        return new GameFilters(
            await ReadOptionsAsync(conn, FilterGenresSql, ct),
            await ReadOptionsAsync(conn, FilterPlatformsSql, ct));
    }

    private static async Task<List<FilterOption>> ReadOptionsAsync(NpgsqlConnection conn, string sql, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        await cmd.PrepareAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var options = new List<FilterOption>();
        while (await reader.ReadAsync(ct))
            options.Add(new FilterOption(reader.GetInt32(0), reader.GetString(1)));
        return options;
    }

    /// <summary>The id of the cached game with this slug, or null. Slugs are unique.</summary>
    public async Task<int?> GetIdBySlugAsync(string slug, CancellationToken ct)
    {
        await using var cmd = dataSource.CreateCommand(IdBySlugSql);
        cmd.Parameters.Add(new NpgsqlParameter("slug", NpgsqlDbType.Text) { Value = slug });
        return await cmd.ExecuteScalarAsync(ct) as int?;
    }

    private static ImageInfo Image(NpgsqlDataReader r) =>
        new(r.GetInt32(0), r.Str(1), r.Str(2), r.Int(3), r.Int(4), r.Ref(5, 6));

    private static async Task<List<T>> QueryAsync<T>(
        NpgsqlConnection conn, string sql, int gameId, Func<NpgsqlDataReader, T> map, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("game", NpgsqlDbType.Integer) { Value = gameId });
        await cmd.PrepareAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct))
            rows.Add(map(reader));
        return rows;
    }
}
