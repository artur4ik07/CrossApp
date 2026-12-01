using System.Net;
using System.Net.Http.Json;
using Web.Contracts;

namespace Web.Services;

public sealed class OrdersApiClient(HttpClient http)
{
    public async Task<List<OrderModel>> ListAsync(CancellationToken ct = default)
    {
        var paged = await http.GetFromJsonAsync<PagedOrdersModel>("api/orders?page=1&pageSize=100", ct);
        return paged?.Items ?? [];
    }

    public async Task<OrderModel?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderModel>(ct);
    }

    public Task<ApiResult> CreateAsync(OrderModel model, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/orders", model, ct);

    public Task<ApiResult> UpdateAsync(OrderModel model, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/orders/{Uri.EscapeDataString(model.Id)}", model, ct);

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, OrderModel model, CancellationToken ct)
    {
        try
        {
            var payload = new
            {
                customerId = model.CustomerId,
                status = model.Status,
                lines = model.Lines.Select(l => new
                {
                    productId = l.ProductId,
                    productName = l.ProductName,
                    price = l.Price,
                    quantity = l.Quantity
                }).ToList()
            };

            using var request = new HttpRequestMessage(method, url)
            {
                Content = JsonContent.Create(payload)
            };

            using var response = await http.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Запис не знайдено — можливо, його вже видалили.");

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "Конфлікт бізнес-правил на сервері.");
            }

            if (response.StatusCode != HttpStatusCode.BadRequest)
                return new ApiResult(false, $"Сервер повернув помилку {(int)response.StatusCode}.");

            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
            return new ApiResult(
                false,
                problem?.Title ?? "Дані не пройшли перевірку на сервері.",
                problem?.Errors);
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "API недоступний. Перевірте, чи запущено проєкт src/Api.");
        }
    }
}
