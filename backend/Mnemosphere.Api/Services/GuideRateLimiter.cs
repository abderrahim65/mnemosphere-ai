using System.Collections.Concurrent;

namespace Mnemosphere.Api.Services;

public sealed class GuideRateLimiter
{
    private readonly ConcurrentDictionary<Guid, Queue<DateTimeOffset>> _buckets = new();

    public bool TryAcquire(Guid userId, int limitPerMinute)
    {
        var now = DateTimeOffset.UtcNow;
        var windowStart = now.AddMinutes(-1);
        var queue = _buckets.GetOrAdd(userId, _ => new Queue<DateTimeOffset>());

        lock (queue)
        {
            while (queue.Count > 0 && queue.Peek() < windowStart)
                queue.Dequeue();

            if (queue.Count >= limitPerMinute)
                return false;

            queue.Enqueue(now);
            return true;
        }
    }
}
