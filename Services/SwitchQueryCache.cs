using System.Collections.Concurrent;

namespace HuaweiSwitchManager.Services;

/// <summary>
/// Small per-session cache for read-only switch commands.
/// Prevents the same panel/command from repeatedly hitting the switch while the data is still fresh.
/// </summary>
public sealed class SwitchQueryCache
{
    private sealed record CacheEntry(string Value, DateTime ExpiresAt);

    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.OrdinalIgnoreCase);

    public async Task<string> GetOrCreateAsync(
        string key,
        TimeSpan ttl,
        Func<Task<string>> factory,
        bool forceRefresh = false)
    {
        if (!forceRefresh && _cache.TryGetValue(key, out var existing) && existing.ExpiresAt > DateTime.Now)
            return existing.Value;

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            if (!forceRefresh && _cache.TryGetValue(key, out existing) && existing.ExpiresAt > DateTime.Now)
                return existing.Value;

            var value = await factory();
            _cache[key] = new CacheEntry(value, DateTime.Now.Add(ttl));
            return value;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Invalidate(string key) => _cache.TryRemove(key, out _);
    public void Clear() => _cache.Clear();
}
