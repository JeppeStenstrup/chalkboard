using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using Chalkboard.Core.Admin;

namespace Chalkboard.Data.Admin;

/// <summary>
/// Bounded, non-blocking in-memory queue for first-party usage telemetry events
/// plus a daily-rotating CSPRNG visitor hash generator (never persists raw IPs).
/// </summary>
public sealed class UsageEventQueue
{
    private readonly Channel<UsageEventInput> _channel = Channel.CreateBounded<UsageEventInput>(
        new BoundedChannelOptions(4096)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

    private readonly object _saltLock = new();
    private string _saltDayUtc = string.Empty;
    private byte[] _dailySalt = [];

    public ChannelReader<UsageEventInput> Reader => _channel.Reader;

    public void Enqueue(UsageEventInput item)
    {
        _channel.Writer.TryWrite(item);
    }

    public string ComputeVisitorHash(string? clientIp, string? userAgent)
    {
        var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
        byte[] salt;
        lock (_saltLock)
        {
            if (!string.Equals(_saltDayUtc, today, StringComparison.Ordinal))
            {
                _saltDayUtc = today;
                _dailySalt = RandomNumberGenerator.GetBytes(32);
            }
            salt = _dailySalt;
        }

        var raw = $"{clientIp ?? "unknown"}|{userAgent ?? "unknown"}|{today}";
        var payload = Encoding.UTF8.GetBytes(raw);
        var combined = new byte[salt.Length + payload.Length];
        Buffer.BlockCopy(salt, 0, combined, 0, salt.Length);
        Buffer.BlockCopy(payload, 0, combined, salt.Length, payload.Length);

        var hash = SHA256.HashData(combined);
        return Convert.ToHexStringLower(hash.AsSpan(0, 8));
    }
}
