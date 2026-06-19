namespace SadcOrderManagement.Infrastructure.FX;

public interface IFxProvider
{
    Task<decimal> GetRateToZarAsync(string fromCurrency, CancellationToken ct = default);
}
