using System.Net;
using FinTrack.Infrastructure.Market;
using Microsoft.Extensions.Configuration;

namespace FinTrack.Tests.Market;

public class MarketProviderTests
{
    [Fact]
    public async Task BrapiReadsProviderTimestampAndPassesTokenInHeader()
    {
        var now = DateTimeOffset.Parse("2026-12-03T16:00:00Z");
        var handler = new StubHandler(request =>
        {
            Assert.Equal("https://brapi.dev/api/quote/PETR4", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"results":[{"symbol":"PETR4","currency":"BRL","regularMarketPrice":32.12,
                    "regularMarketTime":"2026-12-03T15:55:00Z","regularMarketVolume":12345,
                    "shortName":"Petrobras","marketCap":1000000000,"logourl":"https://icons.brapi.dev/icons/PETR4.svg"}]}
                    """)
            };
        });
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://brapi.dev/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:BrapiEnabled"] = "true",
            ["Market:BrapiToken"] = "test-token",
            ["Market:BrapiSymbols"] = "petr4",
            ["Market:BrapiClasses"] = "PETR4=stock"
        }).Build();

        var quote = Assert.Single(await new BrapiMarketProvider(client, new StubClock(now), settings)
            .ReadAsync(CancellationToken.None));

        Assert.Equal(32.12m, quote.Value);
        Assert.Equal(now.AddMinutes(-5), quote.ObservedAt);
        Assert.Equal(now, quote.FetchedAt);
        Assert.Equal("Petrobras", quote.Name);
        Assert.Equal("stock", quote.Category);
        Assert.Equal(1000000000m, quote.MarketCap);
        Assert.Equal("https://icons.brapi.dev/icons/PETR4.svg", quote.LogoUrl);
    }

    [Fact]
    public async Task BrapiRateLimitResponseDoesNotCreateAnObservation()
    {
        using var client = new HttpClient(new StubHandler(_ => new(HttpStatusCode.TooManyRequests)))
            { BaseAddress = new Uri("https://brapi.dev/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:BrapiEnabled"] = "true",
            ["Market:BrapiToken"] = "test-token",
            ["Market:BrapiSymbols"] = "PETR4"
        }).Build();
        var provider = new BrapiMarketProvider(client, TimeProvider.System, settings);

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => provider.ReadAsync(CancellationToken.None));
        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
    }

    [Fact]
    public async Task CoinCapUsesCanonicalSlugAndValuesPositionsInUsd()
    {
        var now = DateTimeOffset.Parse("2026-12-03T16:00:00Z");
        var timestamp = now.AddMinutes(-1).ToUnixTimeMilliseconds();
        using var client = new HttpClient(new StubHandler(request =>
        {
            Assert.Equal("https://rest.coincap.io/v3/assets/bitcoin", request.RequestUri?.AbsoluteUri);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent($$$"""
                    {"timestamp":{{{timestamp}}},"data":{"id":"bitcoin","symbol":"BTC",
                    "priceUsd":"100000.125","volumeUsd24Hr":"12345"}}
                    """)
            };
        })) { BaseAddress = new Uri("https://rest.coincap.io/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:CoinCapEnabled"] = "true",
            ["Market:CoinCapToken"] = "test-token",
            ["Market:CoinCapSymbols"] = "BTC"
        }).Build();

        var quote = Assert.Single(await new CoinCapMarketProvider(client, new StubClock(now), settings)
            .ReadAsync(CancellationToken.None));

        Assert.Equal("USD", quote.Unit);
        Assert.Equal(100000.125m, quote.Value);
        Assert.Equal(now.AddMinutes(-1), quote.ObservedAt);
    }

    [Fact]
    public async Task CoinCapQuotesOnlyForcesTwelveHoursAndSkipsExternalHistory()
    {
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:CoinCapEnabled"] = "true",
            ["Market:CoinCapToken"] = "test-token",
            ["Market:CoinCapQuotesOnly"] = "true",
            ["Market:CoinCapIntervalMinutes"] = "30"
        }).Build();
        var clock = new StubClock(DateTimeOffset.Parse("2026-12-03T16:00:00Z"));
        using var client = new HttpClient(new StubHandler(_ => throw new InvalidOperationException("Unexpected history call")));
        var quotes = new CoinCapMarketProvider(client, clock, settings);
        var history = new ProviderHistory(_ => throw new InvalidOperationException("Unexpected history client"), settings, clock);

        Assert.Equal(TimeSpan.FromHours(12), quotes.Interval);
        Assert.Null(await history.ReadAsync("CoinCap", "bitcoin", 7, CancellationToken.None));
    }

    [Fact]
    public async Task CoinCapHistoryDeduplicatesAndCachesProviderPoints()
    {
        var now = DateTimeOffset.Parse("2026-12-03T16:00:00Z");
        var times = new[] { now.AddHours(-1), now.AddHours(-2) };
        var calls = 0;
        using var client = new HttpClient(new StubHandler(request =>
        {
            calls++;
            Assert.StartsWith("/v3/assets/bitcoin/history?interval=m15&start=", request.RequestUri?.PathAndQuery);
            Assert.Equal("test-token", request.Headers.Authorization?.Parameter);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(System.Text.Json.JsonSerializer.Serialize(new
                {
                    data = new[]
                    {
                        new { time = times[0].ToUnixTimeMilliseconds(), priceUsd = "10.125" },
                        new { time = times[1].ToUnixTimeMilliseconds(), priceUsd = "9.50" },
                        new { time = times[1].ToUnixTimeMilliseconds(), priceUsd = "9.50" },
                        new { time = now.AddMinutes(1).ToUnixTimeMilliseconds(), priceUsd = "11" }
                    }
                }))
            };
        })) { BaseAddress = new Uri("https://rest.coincap.io/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:CoinCapEnabled"] = "true",
            ["Market:CoinCapToken"] = "test-token"
        }).Build();

        var provider = new ProviderHistory(_ => client, settings, new StubClock(now));
        var history = Assert.IsType<ProviderPriceHistory>(await provider.ReadAsync("CoinCap", "bitcoin", 1, default));
        Assert.Equal("USD", history.Unit);
        Assert.Equal(new[] { 9.50m, 10.125m }, history.Points.Select(x => x.Value));
        Assert.All(history.Points, point => Assert.Null(point.Volume));
        Assert.Same(history, await provider.ReadAsync("CoinCap", "bitcoin", 1, default));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task BrapiMaximumUsesProviderHistoryAndPreservesVolume()
    {
        var now = DateTimeOffset.Parse("2026-12-03T16:00:00Z");
        var date = now.AddYears(-4).ToUnixTimeSeconds();
        using var client = new HttpClient(new StubHandler(request =>
        {
            Assert.Equal("/api/quote/PETR4?range=max&interval=1d", request.RequestUri?.PathAndQuery);
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent($$$"""
                    {"results":[{"symbol":"PETR4","currency":"BRL","historicalDataPrice":[
                    {"date":{{{date}}},"close":32.126,"volume":12345}]}]}
                    """)
            };
        })) { BaseAddress = new Uri("https://brapi.dev/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:BrapiEnabled"] = "true"
        }).Build();
        var provider = new ProviderHistory(_ => client, settings, new StubClock(now));
        var history = Assert.IsType<ProviderPriceHistory>(await provider.ReadAsync("brapi", "PETR4", null, default));
        var point = Assert.Single(history.Points);
        Assert.Equal(12345m, point.Volume);
        Assert.Equal(32.126m, point.Value);
        Assert.Equal(now.AddYears(-4), point.ObservedAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BcbMaximumPagesDailySeriesAndDeduplicatesObservations(bool failLastPage)
    {
        var now = DateTimeOffset.Parse("2009-06-10T16:00:00Z");
        var queries = new List<string>();
        using var client = new HttpClient(new StubHandler(request =>
        {
            queries.Add(request.RequestUri!.Query);
            if (failLastPage && queries.Count == 2) return new(HttpStatusCode.ServiceUnavailable);

            var content = queries.Count == 1
                ? """[{"data":"05/03/1999","valor":"45.0"},{"data":"05/03/1999","valor":"45.0"}]"""
                : """[{"data":"10/06/2009","valor":"9.25"}]""";
            return new(HttpStatusCode.OK) { Content = new StringContent(content) };
        })) { BaseAddress = new Uri("https://api.bcb.gov.br/") };
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Market:BcbEnabled"] = "true"
        }).Build();

        var provider = new ProviderHistory(_ => client, settings, new StubClock(now));
        var history = Assert.IsType<ProviderPriceHistory>(await provider.ReadAsync("BCB SGS", "SELIC-META", null, default));
        Assert.Equal(2, queries.Count);
        Assert.Contains("dataInicial=05/03/1999&dataFinal=05/03/2008", Uri.UnescapeDataString(queries[0]));
        Assert.Contains("dataInicial=06/03/2008&dataFinal=10/06/2009", Uri.UnescapeDataString(queries[1]));
        Assert.Equal(failLastPage, history.CoverageLimited);
        Assert.Equal(failLastPage ? new[] { 45m } : new[] { 45m, 9.25m }, history.Points.Select(point => point.Value));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(handler(request));
    }

    private sealed class StubClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
