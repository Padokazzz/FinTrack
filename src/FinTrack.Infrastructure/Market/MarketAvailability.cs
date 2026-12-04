using System.Collections.Concurrent;

namespace FinTrack.Infrastructure.Market;

public class MarketAvailability
{
    private readonly ConcurrentDictionary<string, byte> unavailable = new();

    public bool IsUnavailable(string source) => unavailable.ContainsKey(source);
    public void MarkFailure(string source) => unavailable.TryAdd(source, 0);
    public void MarkSuccess(string source) => unavailable.TryRemove(source, out _);
}
