using income_verifier.Repositories.Interfaces;
using income_verifier.Services;

namespace income_verifier_xUnit_tests.Fakes;

public class TestRevenueService(
    IContractRepository cr,
    IPaymentRepository pr
) : RevenueService(cr, pr, null!, null!)
{
    protected override Task<decimal> GetExchangeRateAsync(string currencyCode)
    {
        return Task.FromResult(currencyCode.ToUpper() switch
        {
            "EUR" => 4.0m, 
            "USD" => 5.0m, 
            _ => 1.0m
        });
    }
}
