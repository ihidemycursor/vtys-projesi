using System.Text.Json;
using NpgsqlTypes;

namespace unplayd.Caching;

public sealed record Column(string Name, NpgsqlDbType Type);

/// <summary>
/// A many-to-many table filled from an array on the owner row. Its rows are
/// replaced as a whole each time the owner is cached. Parameters: @ids (delete),
/// @owner and @other (insert).
/// </summary>
public sealed record JunctionSpec(string DeleteSql, string InsertSql);

/// <summary>A foreign key of a row: the referenced kind and id, and which value holds it.</summary>
public sealed record Ref(CacheKind Kind, int Id, int Column);

public sealed record JunctionRow(JunctionSpec Spec, CacheKind OtherKind, int OtherId);

/// <summary>One IGDB entity turned into database values. Values[0] is the id.</summary>
public sealed class ParsedRow(object?[] values)
{
    public object?[] Values { get; } = values;
    public int Id => (int)Values[0]!;

    /// <summary>Foreign keys that must exist before the row can be stored.</summary>
    public List<Ref> Refs { get; } = [];

    /// <summary>Junction rows; each needs its other side to exist too.</summary>
    public List<JunctionRow> Junctions { get; } = [];

    /// <summary>Rows that belong to this one; queued once this row is stored.</summary>
    public List<CacheItem> Children { get; } = [];

    public ParsedRow Reference(CacheKind kind, int column)
    {
        if (Values[column] is int id)
            Refs.Add(new Ref(kind, id, column));
        return this;
    }
}

/// <summary>
/// Describes how one table is cached. The column list order is the order of
/// the values a parser returns and of the parameters of <see cref="UpsertSql"/>;
/// the first column is always <c>id</c>. The SQL comes from <see cref="CacheSql"/>.
/// </summary>
public sealed record Target(
    CacheKind Kind,
    string Table,
    string Endpoint,
    string Fields,
    Column[] Columns,
    Func<JsonElement, ParsedRow?> Parse,
    JunctionSpec[] Junctions,
    string UpsertSql,
    string ExistingIdsSql);

public static class CacheTargets
{
    private static readonly JunctionSpec GameGenre =
        new(CacheSql.DeleteGameGenres, CacheSql.InsertGameGenre);

    private static readonly JunctionSpec GamePlatform =
        new(CacheSql.DeleteGamePlatforms, CacheSql.InsertGamePlatform);

    private static Column Id => new("id", NpgsqlDbType.Integer);
    private static Column Int(string n) => new(n, NpgsqlDbType.Integer);
    private static Column Text(string n) => new(n, NpgsqlDbType.Text);
    private static Column Bool(string n) => new(n, NpgsqlDbType.Boolean);
    private static Column Time(string n) => new(n, NpgsqlDbType.TimestampTz);

    public static IReadOnlyList<Target> All { get; } =
    [
        // ---- Lookup tables ----
        new(CacheKind.ImageType, "image_type", "image_types",
            "created_at,name,updated_at",
            [Id, Time("created_at"), Text("name"), Time("updated_at")],
            e => Row(e, J.Time(e, "created_at"), J.Str(e, "name"), J.Time(e, "updated_at")), [],
            CacheSql.UpsertImageType, CacheSql.ExistingIdsImageType),

        new(CacheKind.GameStatus, "game_status", "game_statuses",
            "created_at,status,updated_at",
            [Id, Time("created_at"), Text("status"), Time("updated_at")],
            e => J.Str(e, "status") is null ? null
                : Row(e, J.Time(e, "created_at"), J.Str(e, "status"), J.Time(e, "updated_at")), [],
            CacheSql.UpsertGameStatus, CacheSql.ExistingIdsGameStatus),

        new(CacheKind.GameType, "game_type", "game_types",
            "created_at,type,updated_at",
            [Id, Time("created_at"), Text("type"), Time("updated_at")],
            e => J.Str(e, "type") is null ? null
                : Row(e, J.Time(e, "created_at"), J.Str(e, "type"), J.Time(e, "updated_at")), [],
            CacheSql.UpsertGameType, CacheSql.ExistingIdsGameType),

        new(CacheKind.Genre, "genre", "genres",
            "created_at,name,slug,updated_at,url",
            [Id, Time("created_at"), Text("name"), Text("slug"), Time("updated_at"), Text("url")],
            e => J.Str(e, "name") is null ? null
                : Row(e, J.Time(e, "created_at"), J.Str(e, "name"), J.Str(e, "slug"),
                    J.Time(e, "updated_at"), J.Str(e, "url")), [],
            CacheSql.UpsertGenre, CacheSql.ExistingIdsGenre),

        new(CacheKind.Company, "company", "companies",
            "country,created_at,description,name,slug,start_date,updated_at,url",
            [Id, Int("country"), Time("created_at"), Text("description"), Text("name"), Text("slug"),
             Time("start_date"), Time("updated_at"), Text("url")],
            e => J.Str(e, "name") is null ? null
                : Row(e, J.Int(e, "country"), J.Time(e, "created_at"), J.Str(e, "description"),
                    J.Str(e, "name"), J.Str(e, "slug"), J.Time(e, "start_date"),
                    J.Time(e, "updated_at"), J.Str(e, "url")), [],
            CacheSql.UpsertCompany, CacheSql.ExistingIdsCompany),

        new(CacheKind.Platform, "platform", "platforms",
            "abbreviation,alternative_name,created_at,generation,name,slug,summary,updated_at,url",
            [Id, Text("abbreviation"), Text("alternative_name"), Time("created_at"), Int("generation"),
             Text("name"), Text("slug"), Text("summary"), Time("updated_at"), Text("url")],
            e => J.Str(e, "name") is null ? null
                : Row(e, J.Str(e, "abbreviation"), J.Str(e, "alternative_name"), J.Time(e, "created_at"),
                    J.Int(e, "generation"), J.Str(e, "name"), J.Str(e, "slug"), J.Str(e, "summary"),
                    J.Time(e, "updated_at"), J.Str(e, "url")), [],
            CacheSql.UpsertPlatform, CacheSql.ExistingIdsPlatform),

        new(CacheKind.ReleaseDateRegion, "release_date_region", "release_date_regions",
            "created_at,region,updated_at",
            [Id, Text("region"), Time("created_at"), Time("updated_at")],
            e => J.Str(e, "region") is null ? null
                : Row(e, J.Str(e, "region"), J.Time(e, "created_at"), J.Time(e, "updated_at")), [],
            CacheSql.UpsertReleaseDateRegion, CacheSql.ExistingIdsReleaseDateRegion),

        new(CacheKind.ReleaseDateStatus, "release_date_status", "release_date_statuses",
            "created_at,description,name,updated_at",
            [Id, Text("name"), Text("description"), Time("created_at"), Time("updated_at")],
            e => J.Str(e, "name") is null ? null
                : Row(e, J.Str(e, "name"), J.Str(e, "description"), J.Time(e, "created_at"),
                    J.Time(e, "updated_at")), [],
            CacheSql.UpsertReleaseDateStatus, CacheSql.ExistingIdsReleaseDateStatus),

        // ---- Game ----
        new(CacheKind.Game, "game", "games",
            "name,created_at,first_release_date,slug,storyline,summary,updated_at,url,game_status,game_type," +
            "genres,platforms,alternative_names,artworks,cover,screenshots,involved_companies,release_dates",
            [Id, Text("name"), Time("created_at"), Time("first_release_date"), Text("slug"), Text("storyline"),
             Text("summary"), Time("updated_at"), Text("url"), Int("game_status"), Int("game_type")],
            ParseGame, [GameGenre, GamePlatform],
            CacheSql.UpsertGame, CacheSql.ExistingIdsGame),

        // ---- Rows that belong to a game ----
        new(CacheKind.AlternativeName, "alternative_name", "alternative_names",
            "game,name,comment",
            [Id, Int("game"), Text("name"), Text("comment")],
            e => J.Str(e, "name") is null ? null
                : Row(e, J.Int(e, "game"), J.Str(e, "name"), J.Str(e, "comment"))
                    .Reference(CacheKind.Game, 1), [],
            CacheSql.UpsertAlternativeName, CacheSql.ExistingIdsAlternativeName),

        new(CacheKind.Artwork, "artwork", "artworks",
            "game,height,width,image_id,image_type,url",
            ImageColumns(withType: true),
            e => Row(e, J.Int(e, "game"), J.Int(e, "height"), J.Int(e, "width"), J.Str(e, "image_id"),
                    J.Int(e, "image_type"), J.Str(e, "url"))
                .Reference(CacheKind.Game, 1).Reference(CacheKind.ImageType, 5), [],
            CacheSql.UpsertArtwork, CacheSql.ExistingIdsArtwork),

        new(CacheKind.Cover, "cover", "covers",
            "game,height,width,image_id,image_type,url",
            ImageColumns(withType: true),
            e => Row(e, J.Int(e, "game"), J.Int(e, "height"), J.Int(e, "width"), J.Str(e, "image_id"),
                    J.Int(e, "image_type"), J.Str(e, "url"))
                .Reference(CacheKind.Game, 1).Reference(CacheKind.ImageType, 5), [],
            CacheSql.UpsertCover, CacheSql.ExistingIdsCover),

        new(CacheKind.Screenshot, "screenshot", "screenshots",
            "game,height,width,image_id,url",
            ImageColumns(withType: false),
            e => Row(e, J.Int(e, "game"), J.Int(e, "height"), J.Int(e, "width"), J.Str(e, "image_id"),
                    J.Str(e, "url"))
                .Reference(CacheKind.Game, 1), [],
            CacheSql.UpsertScreenshot, CacheSql.ExistingIdsScreenshot),

        new(CacheKind.InvolvedCompany, "involved_company", "involved_companies",
            "company,game,developer,porting,publisher,supporting,created_at,updated_at",
            [Id, Int("company"), Int("game"), Bool("developer"), Bool("porting"), Bool("publisher"),
             Bool("supporting"), Time("created_at"), Time("updated_at")],
            e => Row(e, J.Int(e, "company"), J.Int(e, "game"), J.Bool(e, "developer"), J.Bool(e, "porting"),
                    J.Bool(e, "publisher"), J.Bool(e, "supporting"), J.Time(e, "created_at"),
                    J.Time(e, "updated_at"))
                .Reference(CacheKind.Company, 1).Reference(CacheKind.Game, 2), [],
            CacheSql.UpsertInvolvedCompany, CacheSql.ExistingIdsInvolvedCompany),

        new(CacheKind.ReleaseDate, "release_date", "release_dates",
            "created_at,date,game,platform,release_region,status,updated_at",
            [Id, Time("created_at"), Time("date"), Int("game"), Int("platform"), Int("release_region"),
             Int("status"), Time("updated_at")],
            // `date` is not null in the schema; IGDB leaves it out for "TBD" releases.
            e => J.Time(e, "date") is null ? null
                : Row(e, J.Time(e, "created_at"), J.Time(e, "date"), J.Int(e, "game"), J.Int(e, "platform"),
                        J.Int(e, "release_region"), J.Int(e, "status"), J.Time(e, "updated_at"))
                    .Reference(CacheKind.Game, 3).Reference(CacheKind.Platform, 4)
                    .Reference(CacheKind.ReleaseDateRegion, 5).Reference(CacheKind.ReleaseDateStatus, 6), [],
            CacheSql.UpsertReleaseDate, CacheSql.ExistingIdsReleaseDate),
    ];

    private static readonly Dictionary<CacheKind, Target> ByKind = All.ToDictionary(t => t.Kind);

    public static Target For(CacheKind kind) => ByKind[kind];

    private static Column[] ImageColumns(bool withType) =>
        withType
            ? [Id, Int("game"), Int("height"), Int("width"), Text("image_id"), Int("image_type"), Text("url")]
            : [Id, Int("game"), Int("height"), Int("width"), Text("image_id"), Text("url")];

    /// <summary>Starts a row from the entity id followed by the given values.</summary>
    private static ParsedRow Row(JsonElement e, params object?[] values)
    {
        var all = new object?[values.Length + 1];
        all[0] = J.Int(e, "id");
        Array.Copy(values, 0, all, 1, values.Length);
        return new ParsedRow(all);
    }

    private static ParsedRow? ParseGame(JsonElement e)
    {
        if (J.Str(e, "name") is null)
            return null;

        var row = Row(e, J.Str(e, "name"), J.Time(e, "created_at"), J.Time(e, "first_release_date"),
            J.Str(e, "slug"), J.Str(e, "storyline"), J.Str(e, "summary"), J.Time(e, "updated_at"),
            J.Str(e, "url"), J.Int(e, "game_status"), J.Int(e, "game_type"));
        row.Reference(CacheKind.GameStatus, 9).Reference(CacheKind.GameType, 10);

        foreach (var id in J.Ints(e, "genres"))
            row.Junctions.Add(new JunctionRow(GameGenre, CacheKind.Genre, id));
        foreach (var id in J.Ints(e, "platforms"))
            row.Junctions.Add(new JunctionRow(GamePlatform, CacheKind.Platform, id));

        AddChildren(row, CacheKind.AlternativeName, J.Ints(e, "alternative_names"));
        AddChildren(row, CacheKind.Artwork, J.Ints(e, "artworks"));
        if (J.Int(e, "cover") is int cover)
            row.Children.Add(new CacheItem(CacheKind.Cover, cover));
        AddChildren(row, CacheKind.Screenshot, J.Ints(e, "screenshots"));
        AddChildren(row, CacheKind.InvolvedCompany, J.Ints(e, "involved_companies"));
        AddChildren(row, CacheKind.ReleaseDate, J.Ints(e, "release_dates"));
        return row;
    }

    private static void AddChildren(ParsedRow row, CacheKind kind, IEnumerable<int> ids)
    {
        foreach (var id in ids)
            row.Children.Add(new CacheItem(kind, id));
    }
}

/// <summary>JSON readers that return null for a missing or mistyped field.</summary>
public static class J
{
    public static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static int? Int(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;

    public static bool? Bool(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? v.GetBoolean()
            : null;

    /// <summary>IGDB sends datetimes as Unix seconds.</summary>
    public static DateTimeOffset? Time(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number
            ? DateTimeOffset.FromUnixTimeSeconds(v.GetInt64())
            : null;

    public static IEnumerable<int> Ints(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var item in v.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Number)
                yield return item.GetInt32();
    }
}
