using System.Net;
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

        var url = $"api/v1/orders?{string.Join("&", queryParams)}";
        return await http.GetFromJsonAsync<PagedOrdersResponse>(url, ct)
               ?? new PagedOrdersResponse([], 0, page, pageSize);
    }

    public async Task<OrderResponseDto?> FindAsync(string id, CancellationToken ct = default)
    {
        using var response = await http.GetAsync($"api/v1/orders/{Uri.EscapeDataString(id)}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrderResponseDto>(ct);
    }

    public Task<ApiResult> CreateAsync(SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Post, "api/v1/orders", request, ct);

    public Task<ApiResult> UpdateAsync(string id, SaveOrderRequest request, CancellationToken ct = default) =>
        SendAsync(HttpMethod.Put, $"api/v1/orders/{Uri.EscapeDataString(id)}", request, ct);

    public async Task<ApiResult> DeleteAsync(string id, CancellationToken ct = default)
    {
        try
        {
            using var response = await http.DeleteAsync($"api/v1/orders/{Uri.EscapeDataString(id)}", ct);
            if (response.IsSuccessStatusCode)
                return new ApiResult(true);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return new ApiResult(false, "Р—Р°РјРѕРІР»РµРЅРЅСЏ РІР¶Рµ Р±СѓР»Рѕ РІРёРґР°Р»РµРЅРѕ Р°Р±Рѕ РЅРµ С–СЃРЅСѓС”.");

            return new ApiResult(false, $"РЎРµСЂРІРµСЂ РїРѕРІРµСЂРЅСѓРІ РїРѕРјРёР»РєСѓ {(int)response.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "API РЅРµРґРѕСЃС‚СѓРїРЅРёР№. РџРµСЂРµРІС–СЂС‚Рµ, С‡Рё Р·Р°РїСѓС‰РµРЅРѕ РїСЂРѕС”РєС‚ src/Api.");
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
                return new ApiResult(false, "Р—Р°РїРёСЃ РЅРµ Р·РЅР°Р№РґРµРЅРѕ вЂ” РјРѕР¶Р»РёРІРѕ, Р№РѕРіРѕ РІР¶Рµ РІРёРґР°Р»РёР»Рё.");

            if (response.StatusCode == HttpStatusCode.Conflict)
            {
                var conflict = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
                return new ApiResult(false, conflict?.Detail ?? conflict?.Title ?? "РљРѕРЅС„Р»С–РєС‚ Р±С–Р·РЅРµСЃ-РїСЂР°РІРёР» РЅР° СЃРµСЂРІРµСЂС–.");
            }

            if (response.StatusCode != HttpStatusCode.BadRequest)
                return new ApiResult(false, $"РЎРµСЂРІРµСЂ РїРѕРІРµСЂРЅСѓРІ РїРѕРјРёР»РєСѓ {(int)response.StatusCode}.");

            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemResponse>(ct);
            return new ApiResult(
                false,
                problem?.Title ?? "Р”Р°РЅС– РЅРµ РїСЂРѕР№С€Р»Рё РїРµСЂРµРІС–СЂРєСѓ РЅР° СЃРµСЂРІРµСЂС–.",
                problem?.Errors);
        }
        catch (HttpRequestException)
        {
            return new ApiResult(false, "API РЅРµРґРѕСЃС‚СѓРїРЅРёР№. РџРµСЂРµРІС–СЂС‚Рµ, С‡Рё Р·Р°РїСѓС‰РµРЅРѕ РїСЂРѕС”РєС‚ src/Api.");
        }
    }
}

