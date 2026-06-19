using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace SadcOrderManagement.Infrastructure.FX;

public class MockedFxProvider : IFxProvider
{
    private static readonly Dictionary<string, decimal> _mockRates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ZAR"] = 1.0000m,
        ["NAD"] = 1.0000m,
        ["LSL"] = 1.0000m,
        ["SZL"] = 1.0000m,
        ["BWP"] = 1.3500m,
        ["ZWL"] = 0.0500m,
        ["USD"] = 18.500m,
        ["MZN"] = 0.2900m,
        ["ZMW"] = 0.7800m,
        ["TZS"] = 0.0072m,
        ["AOA"] = 0.0450m,
        ["MWK"] = 0.0105m,
        ["MGA"] = 0.0041m,
        ["SCR"] = 1.3400m,
        ["MUR"] = 0.4100m,
        ["CDF"] = 0.0065m,
        ["KMF"] = 0.0400m,
    };

    private readonly IMemoryCache _cache;
    private readonly ILogger<MockedFxProvider> _logger;
    private static readonly TimeSpan _cacheDuration = TimeSpan.FromMinutes(15);

    public MockedFxProvider(IMemoryCache cache, ILogger<MockedFxProvider> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public Task<decimal> GetRateToZarAsync(string fromCurrency, CancellationToken ct = default)
    {
        var cacheKey = $"fx_rate_{fromCurrency.ToUpperInvariant()}_ZAR";

        var rate = _cache.GetOrCreate(cacheKey, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _cacheDuration;
            if (_mockRates.TryGetValue(fromCurrency, out var r))
            {
                _logger.LogDebug("FX rate {From}->ZAR = {Rate} (mocked, cached {Duration})", fromCurrency, r, _cacheDuration);
                return r;
            }
            _logger.LogWarning("No mock FX rate for {Currency}, defaulting to 1.0", fromCurrency);
            return 1.0m;
        });

        return Task.FromResult(rate);
    }
}
