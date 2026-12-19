using System.Threading.RateLimiting;
using Microsoft.Extensions.Configuration;

namespace StudentID.Infrastructure.Services;

public sealed class VerificationRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> _limiter;
    private readonly int _windowSeconds;

    public VerificationRateLimiter(IConfiguration configuration)
    {
        var permitLimit = configuration.GetValue("RateLimiting:VerifyPermitLimit", 30);
        _windowSeconds = configuration.GetValue("RateLimiting:VerifyWindowSeconds", 60);

        _limiter = PartitionedRateLimiter.Create<string, string>(userId =>
            RateLimitPartition.GetFixedWindowLimiter(
                userId,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(_windowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true
                }));
    }

    public async ValueTask<(bool Allowed, int? RetryAfterSeconds)> TryAcquireAsync(
        string actorUserId,
        CancellationToken cancellationToken = default)
    {
        using var lease = await _limiter.AcquireAsync(actorUserId, permitCount: 1, cancellationToken);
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
