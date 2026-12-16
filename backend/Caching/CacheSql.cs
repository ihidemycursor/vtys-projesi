namespace unplayd.Caching;

/// <summary>
/// The SQL of the cache, written out in full. Every statement takes its values
/// as parameters (<c>@name</c>); the parameter order of an upsert is the column
/// order of the matching <see cref="Target"/>. An upsert is keyed on the IGDB
/// id and refreshes <c>cached_at</c>.
/// </summary>
public static class CacheSql
{
    public const string NewestGameCachedAt = "select max(cached_at) from game";

    // Junction tables: the rows of a game are deleted and inserted again each
    // time the game is cached. Delete takes @ids; insert takes @owner and @other.
    public const string DeleteGameGenres = "delete from game_genre where game = any(@ids)";

    public const string InsertGameGenre = """
        insert into game_genre (game, genre, cached_at)
        values (@owner, @other, now())
        on conflict (game, genre) do nothing
        """;

    public const string DeleteGamePlatforms = "delete from game_platform where game = any(@ids)";

    public const string InsertGamePlatform = """
        insert into game_platform (game, platform, cached_at)
        values (@owner, @other, now())
        on conflict (game, platform) do nothing
        """;

    public const string UpsertImageType = """
        insert into image_type (
                id,
                created_at,
                name,
                updated_at,
                cached_at)
        values (
                @id,
                @created_at,
                @name,
                @updated_at,
                now())
        on conflict (id) do update set
            created_at = excluded.created_at,
            name = excluded.name,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsImageType = "select id from image_type where id = any(@ids)";

    public const string UpsertGameStatus = """
        insert into game_status (
                id,
                created_at,
                status,
                updated_at,
                cached_at)
        values (
                @id,
                @created_at,
                @status,
                @updated_at,
                now())
        on conflict (id) do update set
            created_at = excluded.created_at,
            status = excluded.status,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsGameStatus = "select id from game_status where id = any(@ids)";

    public const string UpsertGameType = """
        insert into game_type (
                id,
                created_at,
                type,
                updated_at,
                cached_at)
        values (
                @id,
                @created_at,
                @type,
                @updated_at,
                now())
        on conflict (id) do update set
            created_at = excluded.created_at,
            type = excluded.type,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsGameType = "select id from game_type where id = any(@ids)";

    public const string UpsertGenre = """
        insert into genre (
                id,
                created_at,
                name,
                slug,
                updated_at,
                url,
                cached_at)
        values (
                @id,
                @created_at,
                @name,
                @slug,
                @updated_at,
                @url,
                now())
        on conflict (id) do update set
            created_at = excluded.created_at,
            name = excluded.name,
            slug = excluded.slug,
            updated_at = excluded.updated_at,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsGenre = "select id from genre where id = any(@ids)";

    public const string UpsertCompany = """
        insert into company (
                id,
                country,
                created_at,
                description,
                name,
                slug,
                start_date,
                updated_at,
                url,
                cached_at)
        values (
                @id,
                @country,
                @created_at,
                @description,
                @name,
                @slug,
                @start_date,
                @updated_at,
                @url,
                now())
        on conflict (id) do update set
            country = excluded.country,
            created_at = excluded.created_at,
            description = excluded.description,
            name = excluded.name,
            slug = excluded.slug,
            start_date = excluded.start_date,
            updated_at = excluded.updated_at,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsCompany = "select id from company where id = any(@ids)";

    public const string UpsertPlatform = """
        insert into platform (
                id,
                abbreviation,
                alternative_name,
                created_at,
                generation,
                name,
                slug,
                summary,
                updated_at,
                url,
                cached_at)
        values (
                @id,
                @abbreviation,
                @alternative_name,
                @created_at,
                @generation,
                @name,
                @slug,
                @summary,
                @updated_at,
                @url,
                now())
        on conflict (id) do update set
            abbreviation = excluded.abbreviation,
            alternative_name = excluded.alternative_name,
            created_at = excluded.created_at,
            generation = excluded.generation,
            name = excluded.name,
            slug = excluded.slug,
            summary = excluded.summary,
            updated_at = excluded.updated_at,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsPlatform = "select id from platform where id = any(@ids)";

    public const string UpsertReleaseDateRegion = """
        insert into release_date_region (
                id,
                region,
                created_at,
                updated_at,
                cached_at)
        values (
                @id,
                @region,
                @created_at,
                @updated_at,
                now())
        on conflict (id) do update set
            region = excluded.region,
            created_at = excluded.created_at,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsReleaseDateRegion = "select id from release_date_region where id = any(@ids)";

    public const string UpsertReleaseDateStatus = """
        insert into release_date_status (
                id,
                name,
                description,
                created_at,
                updated_at,
                cached_at)
        values (
                @id,
                @name,
                @description,
                @created_at,
                @updated_at,
                now())
        on conflict (id) do update set
            name = excluded.name,
            description = excluded.description,
            created_at = excluded.created_at,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsReleaseDateStatus = "select id from release_date_status where id = any(@ids)";

    public const string UpsertGame = """
        insert into game (
                id,
                name,
                created_at,
                first_release_date,
                slug,
                storyline,
                summary,
                updated_at,
                url,
                game_status,
                game_type,
                cached_at)
        values (
                @id,
                @name,
                @created_at,
                @first_release_date,
                @slug,
                @storyline,
                @summary,
                @updated_at,
                @url,
                @game_status,
                @game_type,
                now())
        on conflict (id) do update set
            name = excluded.name,
            created_at = excluded.created_at,
            first_release_date = excluded.first_release_date,
            slug = excluded.slug,
            storyline = excluded.storyline,
            summary = excluded.summary,
            updated_at = excluded.updated_at,
            url = excluded.url,
            game_status = excluded.game_status,
            game_type = excluded.game_type,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsGame = "select id from game where id = any(@ids)";

    public const string UpsertAlternativeName = """
        insert into alternative_name (
                id,
                game,
                name,
                comment,
                cached_at)
        values (
                @id,
                @game,
                @name,
                @comment,
                now())
        on conflict (id) do update set
            game = excluded.game,
            name = excluded.name,
            comment = excluded.comment,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsAlternativeName = "select id from alternative_name where id = any(@ids)";

    public const string UpsertArtwork = """
        insert into artwork (
                id,
                game,
                height,
                width,
                image_id,
                image_type,
                url,
                cached_at)
        values (
                @id,
                @game,
                @height,
                @width,
                @image_id,
                @image_type,
                @url,
                now())
        on conflict (id) do update set
            game = excluded.game,
            height = excluded.height,
            width = excluded.width,
            image_id = excluded.image_id,
            image_type = excluded.image_type,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsArtwork = "select id from artwork where id = any(@ids)";

    public const string UpsertCover = """
        insert into cover (
                id,
                game,
                height,
                width,
                image_id,
                image_type,
                url,
                cached_at)
        values (
                @id,
                @game,
                @height,
                @width,
                @image_id,
                @image_type,
                @url,
                now())
        on conflict (id) do update set
            game = excluded.game,
            height = excluded.height,
            width = excluded.width,
            image_id = excluded.image_id,
            image_type = excluded.image_type,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsCover = "select id from cover where id = any(@ids)";

    public const string UpsertScreenshot = """
        insert into screenshot (
                id,
                game,
                height,
                width,
                image_id,
                url,
                cached_at)
        values (
                @id,
                @game,
                @height,
                @width,
                @image_id,
                @url,
                now())
        on conflict (id) do update set
            game = excluded.game,
            height = excluded.height,
            width = excluded.width,
            image_id = excluded.image_id,
            url = excluded.url,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsScreenshot = "select id from screenshot where id = any(@ids)";

    public const string UpsertInvolvedCompany = """
        insert into involved_company (
                id,
                company,
                game,
                developer,
                porting,
                publisher,
                supporting,
                created_at,
                updated_at,
                cached_at)
        values (
                @id,
                @company,
                @game,
                @developer,
                @porting,
                @publisher,
                @supporting,
                @created_at,
                @updated_at,
                now())
        on conflict (id) do update set
            company = excluded.company,
            game = excluded.game,
            developer = excluded.developer,
            porting = excluded.porting,
            publisher = excluded.publisher,
            supporting = excluded.supporting,
            created_at = excluded.created_at,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsInvolvedCompany = "select id from involved_company where id = any(@ids)";

    public const string UpsertReleaseDate = """
        insert into release_date (
                id,
                created_at,
                date,
                game,
                platform,
                release_region,
                status,
                updated_at,
                cached_at)
        values (
                @id,
                @created_at,
                @date,
                @game,
                @platform,
                @release_region,
                @status,
                @updated_at,
                now())
        on conflict (id) do update set
            created_at = excluded.created_at,
            date = excluded.date,
            game = excluded.game,
            platform = excluded.platform,
            release_region = excluded.release_region,
            status = excluded.status,
            updated_at = excluded.updated_at,
            cached_at = excluded.cached_at
        """;

    public const string ExistingIdsReleaseDate = "select id from release_date where id = any(@ids)";
}
