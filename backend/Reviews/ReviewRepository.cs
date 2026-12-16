using Npgsql;
using NpgsqlTypes;

namespace unplayd.Reviews;

public enum ReviewOutcome
{
    Created,
    GameNotFound,
    AlreadyReviewed,
}

public sealed record ReviewListItem(
    int Id,
    int Rating,
    string Text,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    int AuthorId,
    string AuthorUsername,
    string? AuthorIconUrl);

public sealed record ReviewPage(int Total, IReadOnlyList<ReviewListItem> Items);

public sealed record CreateReviewResult(ReviewOutcome Outcome, int Id = 0, DateTimeOffset CreatedAt = default);

/// <summary>
/// SQL for reviews. Statements are written out in full, parameterised and
/// prepared; no SQL text is built at run time.
/// </summary>
public sealed class ReviewRepository(NpgsqlDataSource dataSource)
{
    // Takes a lock on the (game, user) pair until the transaction ends. Two
    // requests for the same pair run one after the other, so the "already
    // reviewed" check below cannot be passed by both. No schema rule is needed,
    // so the one-review limit can be changed later without a migration.
    private const string LockSql = "select pg_advisory_xact_lock(@game, @posted_by)";

    private const string ChecksSql = """
        select
            exists (select 1 from game where id = @game),
            exists (select 1 from review where game = @game and posted_by = @posted_by)
        """;

    private const string InsertReviewSql = """
        insert into review (game, posted_by, rating, review_text)
        values (@game, @posted_by, @rating, @review_text)
        returning id, created_at
        """;

    // Only the author's own review matches, so a delete of someone else's review
    // changes nothing.
    private const string DeleteReviewSql = """
        delete from review
        where id = @id and posted_by = @posted_by
        returning id
        """;

    private const string CountForGameSql = """
        select
            exists (select 1 from game where id = @game),
            (select count(*) from review where game = @game)
        """;

    // Newest first; id breaks ties so pages do not overlap. The password hash is
    // never selected. The picture is a left join: a user may have none.
    private const string ListForGameSql = """
        select r.id, r.rating, r.review_text, r.created_at, r.updated_at, u.id, u.username, ui.url
        from review r
        join user_account u on u.id = r.posted_by
        left join user_icon ui on ui.id = u.icon
        where r.game = @game
        order by r.created_at desc, r.id desc
        limit @limit offset @offset
        """;

    /// <summary>Returns a page of the game's reviews, or null when the game does not exist.</summary>
    public async Task<ReviewPage?> ListForGameAsync(int gameId, int limit, int offset, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);

        int total;
        await using (var count = new NpgsqlCommand(CountForGameSql, conn))
        {
            count.Parameters.Add(new NpgsqlParameter("game", NpgsqlDbType.Integer) { Value = gameId });
            await count.PrepareAsync(ct);
            await using var reader = await count.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            if (!reader.GetBoolean(0))
                return null;
            total = (int)reader.GetInt64(1);
        }

        var items = new List<ReviewListItem>();
        await using (var list = new NpgsqlCommand(ListForGameSql, conn))
        {
            list.Parameters.Add(new NpgsqlParameter("game", NpgsqlDbType.Integer) { Value = gameId });
            list.Parameters.Add(new NpgsqlParameter("limit", NpgsqlDbType.Integer) { Value = limit });
            list.Parameters.Add(new NpgsqlParameter("offset", NpgsqlDbType.Integer) { Value = offset });
            await list.PrepareAsync(ct);
            await using var reader = await list.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                items.Add(new ReviewListItem(
                    reader.GetInt32(0),
                    reader.GetInt32(1),
                    reader.GetString(2),
                    reader.GetFieldValue<DateTimeOffset>(3),
                    reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
                    reader.GetInt32(5),
                    reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7)));
            }
        }
        return new ReviewPage(total, items);
    }

    public async Task<CreateReviewResult> CreateAsync(
        int gameId, int userId, int rating, string text, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var lockCmd = new NpgsqlCommand(LockSql, conn, tx))
        {
            AddIds(lockCmd, gameId, userId);
            await lockCmd.PrepareAsync(ct);
            await lockCmd.ExecuteNonQueryAsync(ct);
        }

        bool gameExists, alreadyReviewed;
        await using (var checks = new NpgsqlCommand(ChecksSql, conn, tx))
        {
            AddIds(checks, gameId, userId);
            await checks.PrepareAsync(ct);
            await using var reader = await checks.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            gameExists = reader.GetBoolean(0);
            alreadyReviewed = reader.GetBoolean(1);
        }

        if (!gameExists)
            return new CreateReviewResult(ReviewOutcome.GameNotFound);
        if (alreadyReviewed)
            return new CreateReviewResult(ReviewOutcome.AlreadyReviewed);

        await using var insert = new NpgsqlCommand(InsertReviewSql, conn, tx);
        AddIds(insert, gameId, userId);
        insert.Parameters.Add(new NpgsqlParameter("rating", NpgsqlDbType.Integer) { Value = rating });
        insert.Parameters.Add(new NpgsqlParameter("review_text", NpgsqlDbType.Text) { Value = text });
        await insert.PrepareAsync(ct);

        CreateReviewResult result;
        await using (var reader = await insert.ExecuteReaderAsync(ct))
        {
            await reader.ReadAsync(ct);
            result = new CreateReviewResult(
                ReviewOutcome.Created, reader.GetInt32(0), reader.GetFieldValue<DateTimeOffset>(1));
        }

        await tx.CommitAsync(ct);
        return result;
    }

    /// <summary>Deletes the user's own review. Returns false when there is no such review of theirs.</summary>
    public async Task<bool> DeleteAsync(int reviewId, int userId, CancellationToken ct)
    {
        await using var conn = await dataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(DeleteReviewSql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("id", NpgsqlDbType.Integer) { Value = reviewId });
        cmd.Parameters.Add(new NpgsqlParameter("posted_by", NpgsqlDbType.Integer) { Value = userId });
        await cmd.PrepareAsync(ct);
        return await cmd.ExecuteScalarAsync(ct) is not null;
    }

    private static void AddIds(NpgsqlCommand cmd, int gameId, int userId)
    {
        cmd.Parameters.Add(new NpgsqlParameter("game", NpgsqlDbType.Integer) { Value = gameId });
        cmd.Parameters.Add(new NpgsqlParameter("posted_by", NpgsqlDbType.Integer) { Value = userId });
    }
}
