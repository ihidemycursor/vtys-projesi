using System.Text.Json;

namespace unplayd.Caching;

/// <summary>
/// Background service. Every second it takes one batch off the
/// <see cref="CacheQueue"/> (up to 500 items of one kind), fetches the whole
/// batch from IGDB in one request and stores it in one transaction. One
/// request per second stays well under the IGDB limit of 4 per second.
///
/// After launch, once configuration exists, it seeds the queue when the newest
/// cached game is older than 24 hours (or there is none), or when the
/// environment variable SL_FORCE_SEED is 1. Seeding asks IGDB for the top
/// games in pages of 500, one request (one tick) per page, before the queue
/// is worked on.
/// </summary>
public sealed class CacheWorker(
    CacheQueue queue,
    IgdbClient igdb,
    CacheRepository repository,
    IConfiguration config,
    ILogger<CacheWorker> logger) : BackgroundService
{
    private const int MaxAttempts = 3;

    /// <summary>IGDB returns at most 500 rows per request.</summary>
    private const int BatchSize = 500;

    /// <summary>How many top games seeding queues in total.</summary>
    private const int SeedCount = 5000;

    /// <summary>Seeding runs one IGDB request per page, so a page is as large as IGDB allows.</summary>
    private const int SeedPageSize = BatchSize;

    private static readonly TimeSpan MaxCacheAge = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        var warned = false;

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            if (!igdb.IsConfigured || string.IsNullOrWhiteSpace(config.GetConnectionString("Default")))
            {
                if (!warned)
                {
                    logger.LogWarning(
                        "Cache is idle: set IGDB_CLIENT_ID, IGDB_CLIENT_SECRET and ConnectionStrings__Default.");
                    warned = true;
                }
                continue;
            }
            warned = false;

            try
            {
                if (!_seedDone)
                {
                    // One seed page uses this tick's request budget.
                    await SeedStepAsync(stoppingToken);
                    continue;
                }

                var batch = queue.DequeueBatch(BatchSize);
                if (batch.Count == 0)
                    continue;

                try
                {
                    await ProcessAsync(batch, stoppingToken);
                }
                catch (IgdbRateLimitedException)
                {
                    logger.LogWarning("IGDB rate limit hit; requeueing {Count} items.", batch.Count);
                    foreach (var item in batch)
                        queue.Enqueue(item);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    Retry(batch, ex);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Cache seeding failed; will try again.");
            }
        }
    }

    // Seeding progress. _seedOffset is null until the freshness check has run;
    // after that it is the offset of the next page to fetch.
    private int? _seedOffset;
    private bool _seedDone;
    private int _seedQueued;

    /// <summary>
    /// Runs one step of seeding: the freshness check (once, no IGDB request),
    /// then one page of top games per call until SeedCount games are queued or
    /// IGDB has no more. A failed page is tried again on the next tick.
    /// </summary>
    private async Task SeedStepAsync(CancellationToken ct)
    {
        if (_seedOffset is null)
        {
            if (config["SL_FORCE_SEED"] == "1")
            {
                logger.LogInformation("SL_FORCE_SEED is 1; seeding regardless of cache age.");
            }
            else
            {
                var newest = await repository.NewestGameCachedAtAsync(ct);
                if (newest is { } at && DateTimeOffset.UtcNow - at <= MaxCacheAge)
                {
                    logger.LogInformation("Cache is fresh (newest game cached {At:u}); not seeding.", at);
                    _seedDone = true;
                    return;
                }
            }
            _seedOffset = 0;
        }

        var offset = _seedOffset.Value;
        var limit = Math.Min(SeedPageSize, SeedCount - offset);

        // Most rated games stand in for "top games on the site". IGDB has no
        // second sort key, so games with equal counts may move between pages.
        var result = await igdb.QueryAsync(
            "games",
            $"fields id; where total_rating_count > 0; sort total_rating_count desc; limit {limit}; offset {offset};",
            ct);

        var returned = 0;
        foreach (var g in result.EnumerateArray())
        {
            returned++;
            if (J.Int(g, "id") is int id && queue.Enqueue(new CacheItem(CacheKind.Game, id)))
                _seedQueued++;
        }

        _seedOffset = offset + limit;
        logger.LogInformation("Seed page at offset {Offset}: {Returned} games.", offset, returned);

        if (returned < limit || _seedOffset >= SeedCount)
        {
            _seedDone = true;
            logger.LogInformation("Seeding finished: {Count} games queued.", _seedQueued);
        }
    }

    private void Retry(List<CacheItem> batch, Exception ex)
    {
        var requeued = 0;
        foreach (var item in batch)
        {
            if (item.Attempts + 1 >= MaxAttempts)
            {
                logger.LogError("Giving up on {Kind} {Id} after {Attempts} attempts.",
                    item.Kind, item.IgdbId, MaxAttempts);
                continue;
            }
            queue.Enqueue(item with { Attempts = item.Attempts + 1 });
            requeued++;
        }
        logger.LogWarning(ex, "Batch of {Kind} failed; requeued {Count} of {Total} items.",
            batch[0].Kind, requeued, batch.Count);
    }

    /// <summary>
    /// Fetches one batch of a single kind and stores it. Rows whose foreign
    /// keys (or junction targets) are not cached yet are put back behind the
    /// missing entries, so the references resolve on the next pass.
    /// </summary>
    private async Task ProcessAsync(List<CacheItem> batch, CancellationToken ct)
    {
        var target = CacheTargets.For(batch[0].Kind);
        var attempts = batch.ToDictionary(i => i.IgdbId, i => i.Attempts);

        var result = await igdb.QueryAsync(
            target.Endpoint,
            $"fields {target.Fields}; where id = ({string.Join(',', attempts.Keys)}); limit {BatchSize};",
            ct);

        var rows = new List<ParsedRow>();
        foreach (var e in result.EnumerateArray())
        {
            if (J.Int(e, "id") is int id && attempts.ContainsKey(id) && target.Parse(e) is { } row)
                rows.Add(row);
        }
        LogMissing(target.Endpoint, attempts.Keys, rows.Select(r => r.Id));

        // One existence query per referenced kind.
        var wanted = rows
            .SelectMany(r => r.Refs.Select(x => (Kind: x.Kind, Id: x.Id))
                .Concat(r.Junctions.Select(j => (Kind: j.OtherKind, Id: j.OtherId))))
            .Distinct()
            .ToList();
        var existing = new Dictionary<CacheKind, HashSet<int>>();
        foreach (var group in wanted.GroupBy(w => w.Kind))
            existing[group.Key] = await repository.ExistingIdsAsync(
                CacheTargets.For(group.Key), group.Select(g => g.Id).ToList(), ct);

        bool Missing(CacheKind kind, int id) => !existing[kind].Contains(id);

        var ready = new List<ParsedRow>();
        var deferred = new List<ParsedRow>();
        foreach (var row in rows)
        {
            var missingRefs = row.Refs.Where(r => Missing(r.Kind, r.Id)).ToList();
            var missingJunctions = row.Junctions.Where(j => Missing(j.OtherKind, j.OtherId)).ToList();

            if (missingRefs.Count == 0 && missingJunctions.Count == 0)
            {
                ready.Add(row);
            }
            else if (attempts[row.Id] + 1 < MaxAttempts)
            {
                foreach (var r in missingRefs) queue.Enqueue(new CacheItem(r.Kind, r.Id));
                foreach (var j in missingJunctions) queue.Enqueue(new CacheItem(j.OtherKind, j.OtherId));
                deferred.Add(row);
            }
            else
            {
                // Out of attempts: store the row without what could not be resolved.
                foreach (var r in missingRefs) row.Values[r.Column] = null;
                foreach (var j in missingJunctions) row.Junctions.Remove(j);
                ready.Add(row);
            }
        }

        // Deferred rows go behind the entries queued above.
        foreach (var row in deferred)
            queue.Enqueue(new CacheItem(target.Kind, row.Id) { Attempts = attempts[row.Id] + 1 });

        await repository.UpsertAsync(target, ready, ct);

        foreach (var child in ready.SelectMany(r => r.Children))
            queue.Enqueue(child);

        logger.LogInformation("Cached {Count} {Endpoint}; {Deferred} wait for referenced rows.",
            ready.Count, target.Endpoint, deferred.Count);
    }

    private void LogMissing(string endpoint, IEnumerable<int> requested, IEnumerable<int> returned)
    {
        var missing = requested.Except(returned).ToList();
        if (missing.Count > 0)
            logger.LogWarning("IGDB returned nothing usable for {Endpoint} ids: {Ids}.",
                endpoint, string.Join(',', missing.Take(20)) + (missing.Count > 20 ? ",..." : ""));
    }
}
