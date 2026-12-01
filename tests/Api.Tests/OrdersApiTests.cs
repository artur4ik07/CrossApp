using System.Net;
using System.Net.Http.Json;
using Contracts;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Api.Tests;

public sealed class CustomApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly string _tempDbPath = Path.Combine(Path.GetTempPath(), $"crossapp-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:AppDb"] = $"Data Source={_tempDbPath}"
            });
        });
    }

    public new void Dispose()
    {
        base.Dispose();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            var file = _tempDbPath + suffix;
            if (File.Exists(file))
                File.Delete(file);
        }
    }
}

public sealed class OrdersApiTests(CustomApiFactory factory)
    : IClassFixture<CustomApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task PostAndGetByLocation_Returns201And200()
    {
        var request = new SaveOrderRequest(
            "C-900",
            "Draft",
            [new SaveOrderLineRequest("P-10", "РўРµСЃС‚РѕРІРёР№ С‚РѕРІР°СЂ", 125.50m, 2)]);

        var postResponse = await _client.PostAsJsonAsync("/api/v1/orders", request);

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);
        Assert.NotNull(postResponse.Headers.Location);

        var getResponse = await _client.GetAsync(postResponse.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var order = await getResponse.Content.ReadFromJsonAsync<OrderResponseDto>();
        Assert.NotNull(order);
        Assert.Equal("C-900", order.CustomerId);
        Assert.Equal(251.00m, order.Total);
    }

    [Fact]
    public async Task PostInvalidOrder_Returns400ValidationProblem()
    {
        var invalidRequest = new SaveOrderRequest("", "InvalidStatus", []);

        var response = await _client.PostAsJsonAsync("/api/v1/orders", invalidRequest);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetOrders_WithPaginationSearchAndSort_ReturnsSortedPagedResult()
    {
        var response = await _client.GetAsync("/api/v1/orders?page=1&pageSize=5&search=Confirmed&sortBy=total&sortDir=desc");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paged = await response.Content.ReadFromJsonAsync<PagedOrdersResponse>();
        Assert.NotNull(paged);
        Assert.True(paged.Items.Count <= 5);
        Assert.All(paged.Items, item => Assert.Equal("Confirmed", item.Status));

        for (int i = 1; i < paged.Items.Count; i++)
            Assert.True(paged.Items[i - 1].Total >= paged.Items[i].Total);
    }
}

