using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace TEAMLY.Web.Services;

// One active code and one attempt counter per account, shared across login tabs.
public sealed class FirstLoginCodes(IMemoryCache cache)
{
    private readonly object gate = new();
    private sealed record Entry(string Code, DateTimeOffset Issued, int Attempts, string Delivery);
    private static string Key(string id) => $"first-login-code:{id}";

    public (string? Code, string Delivery) Issue(string id)
    {
        lock (gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (cache.TryGetValue<Entry>(Key(id), out var old) && old!.Issued.AddMinutes(1) > now)
                return (null, old.Delivery);
            var code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            cache.Set(Key(id), new Entry(code, now, 0, "sending"), now.AddMinutes(10));
            return (code, "sending");
        }
    }

    public void RecordDelivery(string id, string code, bool sent)
    {
        lock (gate)
        {
            if (cache.TryGetValue<Entry>(Key(id), out var item) && item?.Code == code)
                cache.Set(Key(id), item with { Delivery = sent ? "recent" : "failed" }, item.Issued.AddMinutes(10));
        }
    }
    public bool Consume(string id, string code)
    {
        lock (gate)
        {
            if (!cache.TryGetValue<Entry>(Key(id), out var item) || item is null || item.Attempts >= 5)
                return false;
            if (item.Code == code)
            {
                cache.Remove(Key(id));
                return true;
            }
            cache.Set(Key(id), item with { Attempts = item.Attempts + 1 }, item.Issued.AddMinutes(10));
            return false;
        }
    }
}
