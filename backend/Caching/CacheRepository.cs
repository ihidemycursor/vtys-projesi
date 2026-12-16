using Npgsql;
using NpgsqlTypes;

namespace unplayd.Caching;

/// <summary>
/// Runs the cache SQL. Every statement (see <see cref="CacheSql"/> and
/// <see cref="CacheTargets"/>) is written out in full, parameterised and prepared
/// (<see cref="NpgsqlCommand.PrepareAsync"/>); no SQL text is built at run time.
/// A batch prepares each statement once and runs every row in a single transaction.
/// </summary>
public sealed class CacheRepository(IServiceProvider services)
{
    // Resolved on first use, so the app can start before the connection string exists.
    private NpgsqlDataSource DataSource => services.GetRequiredService<NpgsqlDataSource>();

    /// <summary>
    /// Upserts rows (keyed on id) and replaces the junction rows of every
    /// stored owner, all in one transaction.
    /// </summary>
    public async Task UpsertAsync(Target target, IReadOnlyList<ParsedRow> rows, CancellationToken ct)
    {
        if (rows.Count == 0)
            return;

        await using var conn = await DataSource.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var cmd = new NpgsqlCommand(target.UpsertSql, conn, tx))
        {
            foreach (var column in target.Columns)
                cmd.Parameters.Add(new NpgsqlParameter(column.Name, column.Type));
            await cmd.PrepareAsync(ct);

            foreach (var row in rows)
            {
                for (var i = 0; i < row.Values.Length; i++)
                    cmd.Parameters[i].Value = row.Values[i] ?? DBNull.Value;
                await cmd.ExecuteNonQueryAsync(ct);
            }
        }

        foreach (var spec in target.Junctions)
        {
            await using (var delete = new NpgsqlCommand(spec.DeleteSql, conn, tx))
            {
                delete.Parameters.Add(new NpgsqlParameter("ids", NpgsqlDbType.Array | NpgsqlDbType.Integer)
                {
                    Value = rows.Select(r => r.Id).ToArray(),
                });
                await delete.PrepareAsync(ct);
                await delete.ExecuteNonQueryAsync(ct);
            }

            await using var insert = new NpgsqlCommand(spec.InsertSql, conn, tx);
            var owner = new NpgsqlParameter("owner", NpgsqlDbType.Integer);
            var other = new NpgsqlParameter("other", NpgsqlDbType.Integer);
            insert.Parameters.Add(owner);
            insert.Parameters.Add(other);
            await insert.PrepareAsync(ct);

            foreach (var row in rows)
            {
                foreach (var junction in row.Junctions.Where(j => j.Spec == spec))
                {
                    owner.Value = row.Id;
                    other.Value = junction.OtherId;
                    await insert.ExecuteNonQueryAsync(ct);
                }
            }
        }

        await tx.CommitAsync(ct);
    }

    /// <summary>Which of the given ids already exist in the target's table.</summary>
    public async Task<HashSet<int>> ExistingIdsAsync(Target target, IReadOnlyCollection<int> ids, CancellationToken ct)
    {
        var found = new HashSet<int>();
        if (ids.Count == 0)
            return found;

        await using var conn = await DataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(target.ExistingIdsSql, conn);
        cmd.Parameters.Add(new NpgsqlParameter("ids", NpgsqlDbType.Array | NpgsqlDbType.Integer)
        {
            Value = ids.ToArray(),
        });
        await cmd.PrepareAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            found.Add(reader.GetInt32(0));
        return found;
    }

    /// <summary>The most recent cached_at of any game, or null when none is cached.</summary>
    public async Task<DateTimeOffset?> NewestGameCachedAtAsync(CancellationToken ct)
    {
        await using var conn = await DataSource.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(CacheSql.NewestGameCachedAt, conn);
        await cmd.PrepareAsync(ct);
        return await cmd.ExecuteScalarAsync(ct) is DateTime dt ? new DateTimeOffset(dt) : null;
    }
}
