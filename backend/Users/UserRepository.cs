using Npgsql;
using NpgsqlTypes;
using unplayd.Games;

namespace unplayd.Users;

public sealed record UserIcon(int Id, string Url, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt);

/// <summary>Public profile fields only. The password hash is never selected.</summary>
public sealed record UserProfile(int Id, string Username, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, UserIcon? Icon);

public sealed record UserReviewGame(int Id, string Name, string? Slug, GameListCover? Cover);

public sealed record UserReview(
    int Id, int Rating, string Text, DateTimeOffset CreatedAt, DateTimeOffset? UpdatedAt, UserReviewGame Game);

public sealed record UserReviewPage(int Total, IReadOnlyList<UserReview> Items);

/// <summary>
/// SQL for user accounts. Statements are written out in full, parameterised
/// and prepared; no SQL text is built at run time.
/// </summary>
public sealed class UserRepository(NpgsqlDataSource dataSource)
{
    // Does nothing when the username is taken (unique index on lower(username),
    // so case is ignored), so a
    // duplicate shows up as "no row returned" and not as an exception.
    private const string InsertUserSql = """
        insert into user_account (username, password)
        values (@username, @password)
        on conflict (lower(username)) do nothing
        returning id
        """;

    private const string FindByUsernameSql = "select id, username, password from user_account where lower(username) = lower(@username)";

    // Only public columns; password is left out on purpose.
    private const string ProfileSql = """
        select u.id, u.username, u.created_at, u.updated_at,
               i.id, i.url, i.created_at, i.updated_at
        from user_account u
        left join user_icon i on i.id = u.icon
        where u.id = @user
        """;

    private const string ReviewCountSql = "select count(*) from review where posted_by = @user";

    // Newest first; id breaks ties so pages do not overlap. A review's game
    // always exists (foreign key), so the join loses no rows.
    private const string ReviewsSql = """
        select r.id, r.rating, r.review_text, r.created_at, r.updated_at,
               g.id, g.name, g.slug, cv.image_id, cv.url
        from review r
        join game g on g.id = r.game
        left join lateral (
            select c.image_id, c.url from cover c where c.game = g.id order by c.id limit 1
        ) cv on true
        where r.posted_by = @user
        order by r.created_at desc, r.id desc
        limit @limit offset @offset
        """;

    // The user row is locked until the transaction ends, so two uploads by one
    // user run one after the other and each removes the picture before it.
    private const string LockUserSql = "select icon from user_account where id = @user for update";

    private const string InsertIconSql = "insert into user_icon (url) values (@url) returning id";

    private const string SetIconSql = "update user_account set icon = @icon, updated_at = now() where id = @user";

    private const string DeleteIconSql = "delete from user_icon where id = @icon returning url";

    /// <summary>
    /// Gives the user a new picture row and removes their old one. Returns
    /// false when the user does not exist. <paramref name="oldUrl"/> is the URL
    /// of the removed picture (null when there was none).
    /// </summary>
    public async Task<(bool Found, string? OldUrl)> ReplaceIconAsync(int userId, string url, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        int? oldIcon;
        await using (var lockCmd = new NpgsqlCommand(LockUserSql, conn, tx))
        {
            lockCmd.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Integer) { Value = userId });
            await lockCmd.PrepareAsync(ct);
            await using var r = await lockCmd.ExecuteReaderAsync(ct);
            if (!await r.ReadAsync(ct))
                return (false, null);
            oldIcon = r.IsDBNull(0) ? null : r.GetInt32(0);
        }

        int newIcon;
        await using (var insert = new NpgsqlCommand(InsertIconSql, conn, tx))
        {
            insert.Parameters.Add(new NpgsqlParameter("url", NpgsqlDbType.Varchar) { Value = url });
            await insert.PrepareAsync(ct);
            newIcon = (int)(await insert.ExecuteScalarAsync(ct))!;
        }

        await using (var set = new NpgsqlCommand(SetIconSql, conn, tx))
        {
            set.Parameters.Add(new NpgsqlParameter("icon", NpgsqlDbType.Integer) { Value = newIcon });
            set.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Integer) { Value = userId });
            await set.PrepareAsync(ct);
            await set.ExecuteNonQueryAsync(ct);
        }

        string? oldUrl = null;
        if (oldIcon is { } old)
        {
            await using var delete = new NpgsqlCommand(DeleteIconSql, conn, tx);
            delete.Parameters.Add(new NpgsqlParameter("icon", NpgsqlDbType.Integer) { Value = old });
            await delete.PrepareAsync(ct);
            oldUrl = await delete.ExecuteScalarAsync(ct) as string;
        }

        await tx.CommitAsync(ct);
        return (true, oldUrl);
    }

    /// <summary>Returns the public profile, or null when there is no such user.</summary>
    public async Task<UserProfile?> GetProfileAsync(int userId, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(ProfileSql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Integer) { Value = userId });
        await cmd.PrepareAsync(ct);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct))
            return null;
        var icon = r.IsDBNull(4)
            ? null
            : new UserIcon(r.GetInt32(4), r.GetString(5), r.GetFieldValue<DateTimeOffset>(6),
                r.IsDBNull(7) ? null : r.GetFieldValue<DateTimeOffset>(7));
        return new UserProfile(
            r.GetInt32(0), r.GetString(1), r.GetFieldValue<DateTimeOffset>(2),
            r.IsDBNull(3) ? null : r.GetFieldValue<DateTimeOffset>(3), icon);
    }

    /// <summary>One page of the user's reviews, newest first, each with its game.</summary>
    public async Task<UserReviewPage> GetReviewsAsync(int userId, int limit, int offset, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        int total;
        await using (var count = new NpgsqlCommand(ReviewCountSql, conn))
        {
            count.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Integer) { Value = userId });
            await count.PrepareAsync(ct);
            total = (int)(long)(await count.ExecuteScalarAsync(ct))!;
        }

        var items = new List<UserReview>();
        await using var list = new NpgsqlCommand(ReviewsSql, conn);
        list.Parameters.Add(new NpgsqlParameter("user", NpgsqlDbType.Integer) { Value = userId });
        list.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });
        list.Parameters.Add(new NpgsqlParameter("offset", NpgsqlDbType.Integer) { Value = offset });
        await list.PrepareAsync(ct);
        await using var r = await list.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var cover = r.IsDBNull(8) && r.IsDBNull(9) ? null : new GameListCover(r.Str(8), r.Str(9));
            items.Add(new UserReview(
                r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetFieldValue<DateTimeOffset>(3),
                r.IsDBNull(4) ? null : r.GetFieldValue<DateTimeOffset>(4),
                new UserReviewGame(r.GetInt32(5), r.GetString(6), r.Str(7), cover)));
        }
        return new UserReviewPage(total, items);
    }

    /// <summary>Returns the id, stored username and password hash, or null when there is no such user.</summary>
    public async Task<(int Id, string Username, string PasswordHash)?> FindByUsernameAsync(string username, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(FindByUsernameSql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });
        await cmd.PrepareAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? (reader.GetInt32(0), reader.GetString(1), reader.GetString(2)) : null;
    }

    /// <summary>Returns the new user id, or null when the username already exists.</summary>
    public async Task<int?> CreateAsync(string username, string passwordHash, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(InsertUserSql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("username", NpgsqlDbType.Varchar) { Value = username });
        cmd.Parameters.Add(new NpgsqlParameter("password", NpgsqlDbType.Varchar) { Value = passwordHash });
        await cmd.PrepareAsync(ct);
        return await cmd.ExecuteScalarAsync(ct) as int?;
    }
}
