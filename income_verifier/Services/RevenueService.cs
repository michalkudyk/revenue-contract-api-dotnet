using System.Text.Json;
using income_verifier.Middlewares;
using income_verifier.Models;
using income_verifier.Repositories.Interfaces;
using income_verifier.Services.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace income_verifier.Services;

public class RevenueService(
    IContractRepository contractRepository,
    IPaymentRepository paymentRepository,
    IHttpClientFactory httpClientFactory,
    IMemoryCache memoryCache
) : IRevenueService
{
    public async Task<decimal> GetCurrentRevenueAsync(int? productId = null)
    {
        var contracts = await contractRepository.GetAllAsync();
        if (productId.HasValue)
            contracts = contracts.Where(c => c.SoftwareId == productId.Value).ToList();

        var signedContracts = contracts
            .Where(c => c.IsSigned)
            .Select(c => c.Id)
            .ToList();

        decimal sum = 0;
        foreach (var contractId in signedContracts)
        {
            var contractPayments = await paymentRepository.GetByContractIdAsync(contractId);
            sum += contractPayments.Sum(p => p.Amount);
        }

        return sum;
    }

    public async Task<decimal> GetExpectedRevenueAsync(int? productId = null)
    {
        var contracts = await contractRepository.GetAllAsync();
        if (productId.HasValue)
            contracts = contracts.Where(c => c.SoftwareId == productId.Value).ToList();

        var validContracts = contracts
            .Where(c => c.IsSigned || c.EndDate >= DateTime.Today)
            .ToList();

        return validContracts.Sum(c => c.Price);
    }

    public async Task<decimal> GetCurrentRevenueInCurrencyAsync(string currencyCode, int? productId = null)
    {
        var revenuePLN = await GetCurrentRevenueAsync(productId);
        var rate = await GetExchangeRateAsync(currencyCode);
        return Math.Round(revenuePLN / rate, 2);
    }

    public async Task<decimal> GetExpectedRevenueInCurrencyAsync(string currencyCode, int? productId = null)
    {
        var revenuePLN = await GetExpectedRevenueAsync(productId);
        var rate = await GetExchangeRateAsync(currencyCode);
        return Math.Round(revenuePLN / rate, 2);
    }

    protected virtual async Task<decimal> GetExchangeRateAsync(string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(currencyCode))
            throw new ArgumentException("Currency code is required.");

        var normalizedCode = currencyCode.Trim().ToUpperInvariant();
        if (normalizedCode == "PLN")
            return 1m;

        var cacheKey = $"nbp_rate_{normalizedCode}";
        if (memoryCache.TryGetValue(cacheKey, out decimal cachedRate))
            return cachedRate;

        var httpClient = httpClientFactory.CreateClient();
        var url = $"https://api.nbp.pl/api/exchangerates/rates/a/{normalizedCode.ToLowerInvariant()}?format=json";
        var response = await httpClient.GetAsync(url);

        if (!response.IsSuccessStatusCode)
            throw new ArgumentException($"Could not retrieve rate for {normalizedCode} from NBP.");

        var content = await response.Content.ReadAsStringAsync();

        var nbpRate = JsonSerializer.Deserialize<NbpRateResponse>(content, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        var rate = nbpRate?.Rates.FirstOrDefault()?.Mid ?? throw new NotFoundException("No rate found!");

        memoryCache.Set(cacheKey, rate, TimeSpan.FromMinutes(10));
        return rate;
    }
}