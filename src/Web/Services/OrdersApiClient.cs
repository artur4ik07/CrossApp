using System.Net;
using System.Net.Http.Json;
using Contracts;
using Web.Models;

namespace Web.Services;

public sealed class OrdersApiClient(HttpClient http)
{
    public async Task<PagedOrdersResponse> ListAsync(
        string? search = null,
        string sortBy = "id",
        string sortDir = "asc",
        int page = 1,
        int pageSize = 100,
        CancellationToken ct = default)
    {
        var queryParams = new List<string>
        {
            $"page={page}",
            $"pageSize={pageSize}",
            $"sortBy={Uri.EscapeDataString(sortBy)}",
            $"sortDir={Uri.EscapeDataString(sortDir)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
            queryParams.Add($"search={Uri.EscapeDataString(search.Trim())}");

        var url = $"api/orders?{string.Join("&", queryParams)}";
        return await http.GetFromJsonAsync<PagedOrdersResponse>(url, ct)
               ?? new PagedOrdersResponse([], 0, page, pageSize);
    }

    public async Task<OrderResponseDto?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderResponseDto>(ct);
    }

    public Task<ApiResult> CreateAsync(SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/orders", request, ct);

    public Task<ApiResult> UpdateAsync(string id, SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/orders/{Uri.EscapeDataString(id)}", request, ct);

    public async Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.DeleteAsync($"api/orders/{Uri.EscapeDataString(id)}", ct);
            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Замовлення вже було видалено або не існує.");

            return new ApiResult(false, $"Сервер повернув помилку {(int)response.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "API недоступний. Перевірте, чи запущено проєкт src/Api.");
        }
    }

    private async Task<ApiResult> SendAsync(HttpMethod method, string url, SaveOrderRequest payload, CancellationToken ct)
    {
        try
        {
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
