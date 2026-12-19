using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;

namespace StudentID.Infrastructure.Identity;

public sealed class LoginRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;
    private readonly int _windowSeconds;

    public LoginRateLimiter(IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:LoginPermitLimit", 5);
        _windowSeconds = configuration.GetValue("RateLimiting:LoginWindowSeconds", 60);

        _limiter = PartitionedRateLimiter.Create<string, string>(partitionKey =>
            RateLimitPartition.GetFixedWindowLimiter(
                partitionKey,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(_windowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
    }

    public async ValueTask<(bool Allowed, int? RetryAfterSeconds)> TryAcquireAsync(
        string remoteIp,
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        var key = $"{remoteIp}:{normalizedEmail}";
        using var lease = await _limiter.AcquireAsync(key, permitCount: 1, cancellationToken);
        if (lease.IsAcquired)
        {
            return (true, null);
        }

        if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            return (false, Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)));
        }

        return (false, _windowSeconds);
    }

    public void Dispose() => _limiter.Dispose();
}
