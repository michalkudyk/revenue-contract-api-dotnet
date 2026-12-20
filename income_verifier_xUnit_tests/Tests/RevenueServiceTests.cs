using System.Net;
using System.Text;
using income_verifier.Models;
using income_verifier.Services;
using income_verifier.Services.Interfaces;
using income_verifier_xUnit_tests.Fakes;
using Microsoft.Extensions.Caching.Memory;

namespace income_verifier_xUnit_tests.Tests;

public class RevenueServiceTests
{
    private readonly FakeContractRepository _contractRepo;
    private readonly FakePaymentRepository _paymentRepo;
    private readonly IRevenueService _service;

    public RevenueServiceTests()
    {
        _contractRepo = new FakeContractRepository();
        _paymentRepo = new FakePaymentRepository();
        _service = new TestRevenueService(_contractRepo, _paymentRepo);
    }

    [Fact]
    public async Task GetCurrentRevenueAsync_ReturnsSumOfSignedContractPayments()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 1000, EndDate = DateTime.Today.AddDays(1) },
            new Contract { Id = 2, SoftwareId = 1, IsSigned = false, Price = 500, EndDate = DateTime.Today.AddDays(1) }
        ]);
        _paymentRepo.SeedPayments([
            new Payment { Id = 1, ContractId = 1, Amount = 600, PaymentDate = DateTime.Today },
            new Payment { Id = 2, ContractId = 2, Amount = 400, PaymentDate = DateTime.Today }
        ]);

        // Act
        var result = await _service.GetCurrentRevenueAsync();

        // Assert
        Assert.Equal(600, result);
    }

    [Fact]
    public async Task GetExpectedRevenueAsync_ReturnsSumOfSignedAndActiveContracts()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 1000, EndDate = DateTime.Today.AddDays(-2) },
            new Contract { Id = 2, SoftwareId = 1, IsSigned = false, Price = 800, EndDate = DateTime.Today.AddDays(3) },
            new Contract { Id = 3, SoftwareId = 2, IsSigned = false, Price = 1500, EndDate = DateTime.Today.AddDays(-5) }
        ]);

        // Act
        var result = await _service.GetExpectedRevenueAsync();

        // Assert
        Assert.Equal(1000 + 800, result);
    }

    [Fact]
    public async Task GetCurrentRevenueInCurrencyAsync_ReturnsRevenueDividedByRate()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 1000, EndDate = DateTime.Today.AddDays(2) }
        ]);
        _paymentRepo.SeedPayments([
            new Payment { Id = 1, ContractId = 1, Amount = 800, PaymentDate = DateTime.Today }
        ]);

        // Act
        var result = await _service.GetCurrentRevenueInCurrencyAsync("EUR");

        // Assert
        Assert.Equal(200, result); // 800 PLN / 4.0 = 200 EUR
    }

    [Fact]
    public async Task GetExpectedRevenueInCurrencyAsync_ReturnsExpectedRevenueDividedByRate()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 600, EndDate = DateTime.Today.AddDays(1) },
            new Contract { Id = 2, SoftwareId = 1, IsSigned = false, Price = 800, EndDate = DateTime.Today.AddDays(1) }
        ]);

        // Act
        var result = await _service.GetExpectedRevenueInCurrencyAsync("USD");

        // Assert
        Assert.Equal(280, result); // (600+800) / 5.0 = 280
    }

    [Fact]
    public async Task GetCurrentRevenueAsync_ReturnsZero_WhenNoSignedContracts()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = false, Price = 700, EndDate = DateTime.Today.AddDays(2) }
        ]);
        _paymentRepo.SeedPayments([
            new Payment { Id = 1, ContractId = 1, Amount = 700, PaymentDate = DateTime.Today }
        ]);

        // Act
        var result = await _service.GetCurrentRevenueAsync();

        // Assert
        Assert.Equal(0, result);
    }
    
    [Fact]
    public async Task GetCurrentRevenueAsync_WithProductId_ReturnsRevenueForThatProduct()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 1000, EndDate = DateTime.Today.AddDays(1) },
            new Contract { Id = 2, SoftwareId = 2, IsSigned = true, Price = 800, EndDate = DateTime.Today.AddDays(1) }
        ]);
        _paymentRepo.SeedPayments([
            new Payment { Id = 1, ContractId = 1, Amount = 700, PaymentDate = DateTime.Today },
            new Payment { Id = 2, ContractId = 2, Amount = 600, PaymentDate = DateTime.Today }
        ]);

        // Act
        var result = await _service.GetCurrentRevenueAsync(2);

        // Assert
        Assert.Equal(600, result);
    }

    [Fact]
    public async Task GetCurrentRevenueInCurrencyAsync_CachesNbpRateAcrossCaseInsensitiveCalls()
    {
        // Arrange
        _contractRepo.SeedContracts([
            new Contract { Id = 1, SoftwareId = 1, IsSigned = true, Price = 1000, EndDate = DateTime.Today.AddDays(1) }
        ]);
        _paymentRepo.SeedPayments([
            new Payment { Id = 1, ContractId = 1, Amount = 800, PaymentDate = DateTime.Today }
        ]);

        var handler = new CountingHttpMessageHandler(
            """{"rates":[{"mid":4.0}]}""");
        var httpClientFactory = new StubHttpClientFactory(handler);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new RevenueService(_contractRepo, _paymentRepo, httpClientFactory, cache);

        // Act
        var first = await service.GetCurrentRevenueInCurrencyAsync("eur");
        var second = await service.GetCurrentRevenueInCurrencyAsync("EUR");

        // Assert
        Assert.Equal(200m, first);
        Assert.Equal(200m, second);
        Assert.Equal(1, handler.CallCount);
    }

    private sealed class CountingHttpMessageHandler(string jsonResponse) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(jsonResponse, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
