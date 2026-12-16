namespace unplayd.Caching;

public enum CacheKind
{
    // Lookup tables
    ImageType,
    GameStatus,
    GameType,
    Genre,
    Company,
    Platform,
    ReleaseDateRegion,
    ReleaseDateStatus,

    // Core
    Game,

    // Rows that belong to a game
    AlternativeName,
    Artwork,
    Cover,
    Screenshot,
    InvolvedCompany,
    ReleaseDate,
}

/// <summary>One unit of work: fetch one IGDB entity and store it.</summary>
public sealed record CacheItem(CacheKind Kind, int IgdbId)
{
    /// <summary>How many times processing failed or was deferred.</summary>
    public int Attempts { get; init; }
}

/// <summary>
/// FIFO queue of pending cache items. An item that is already queued is not
/// queued twice (same kind and IGDB id). Items are taken in batches of one
/// kind, so many ids can share one IGDB request.
/// </summary>
public sealed class CacheQueue
{
    private readonly object _lock = new();
    private readonly List<CacheItem> _items = [];
    private readonly HashSet<(CacheKind, int)> _queued = [];

    public int Count
    {
        get { lock (_lock) return _items.Count; }
    }

    /// <summary>Returns false when an equal item is already waiting.</summary>
    public bool Enqueue(CacheItem item)
    {
        lock (_lock)
        {
            if (!_queued.Add((item.Kind, item.IgdbId)))
                return false;
            _items.Add(item);
            return true;
        }
    }

    /// <summary>
    /// Removes and returns up to <paramref name="max"/> items that have the
    /// same kind as the oldest item. Items of other kinds keep their place.
    /// Returns an empty list when the queue is empty.
    /// </summary>
    public List<CacheItem> DequeueBatch(int max)
    {
        lock (_lock)
        {
            var batch = new List<CacheItem>();
            if (_items.Count == 0)
                return batch;

            var kind = _items[0].Kind;
            var rest = new List<CacheItem>(_items.Count);
            foreach (var item in _items)
            {
                if (item.Kind == kind && batch.Count < max)
                {
                    batch.Add(item);
                    _queued.Remove((item.Kind, item.IgdbId));
                }
                else
                {
                    rest.Add(item);
                }
            }
            _items.Clear();
            _items.AddRange(rest);
            return batch;
        }
    }
}
