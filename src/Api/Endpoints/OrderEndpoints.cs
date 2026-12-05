using Api.Validation;
using Contracts;
using Core.Abstractions;
using Core.Domain;

namespace Api.Endpoints;

public static class OrderEndpoints
{
    public static IEndpointRouteBuilder MapOrders(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/orders").WithTags("Orders");

        group.MapGet("/", (
            IOrderStore store,
            int page = 1,
            int pageSize = 20,
            string? search = null,
            string? sortBy = "id",
            string? sortDir = "asc") =>
        {
            var safePage = page < 1 ? 1 : page;
            var safePageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

            IEnumerable<Order> query = store.List();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(o =>
                    o.Id.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    o.CustomerId.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    o.Status.ToString().Contains(term, StringComparison.OrdinalIgnoreCase) ||
                    o.Lines.Any(l => l.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase)));
            }

            var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
            query = (sortBy?.Trim().ToLowerInvariant()) switch
            {
                "customerid" => desc ? query.OrderByDescending(o => o.CustomerId) : query.OrderBy(o => o.CustomerId),
                "status" => desc ? query.OrderByDescending(o => o.Status.ToString()) : query.OrderBy(o => o.Status.ToString()),
                "total" => desc ? query.OrderByDescending(o => o.Total) : query.OrderBy(o => o.Total),
                _ => desc ? query.OrderByDescending(o => o.Id) : query.OrderBy(o => o.Id)
            };

            var filtered = query.ToList();
            var items = filtered
                .Skip((safePage - 1) * safePageSize)
                .Take(safePageSize)
                .Select(ToResponseDto)
                .ToList();

            return Results.Ok(new PagedOrdersResponse(items, filtered.Count, safePage, safePageSize));
        });

        group.MapGet("/{id}", (string id, IOrderStore store) =>
            store.GetById(id) is { } order
                ? Results.Ok(ToResponseDto(order))
                : NotFoundProblem(id));

        group.MapGet("/{id}/total", (string id, IOrderStore store) =>
            store.GetById(id) is { } order
                ? Results.Ok(new OrderTotalResponseDto(order.Id, order.Total, order.Status.ToString()))
                : NotFoundProblem(id));

        group.MapPost("/", (SaveOrderRequest request, IOrderStore store) =>
        {
            var id = Guid.NewGuid().ToString("N")[..8];
            var order = Order.Create(id, request.CustomerId);

            foreach (var line in request.Lines)
                order.AddLine(line.ProductId, line.ProductName, line.Price, line.Quantity);

            ApplyStatus(order, request.Status);
            store.Add(order);

            return Results.Created($"/api/v1/orders/{order.Id}", ToResponseDto(order));
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>();

        group.MapPut("/{id}", (string id, SaveOrderRequest request, IOrderStore store) =>
        {
            var existing = store.GetById(id);
            if (existing is null)
                return NotFoundProblem(id);

            if (existing.Status is OrderStatus.Confirmed or OrderStatus.Cancelled)
                throw new InvalidOperationException($"Замовлення {id} у статусі {existing.Status} не можна змінювати.");

            var updated = Order.Create(id, request.CustomerId);
            foreach (var line in request.Lines)
                updated.AddLine(line.ProductId, line.ProductName, line.Price, line.Quantity);

            ApplyStatus(updated, request.Status);
            store.Update(updated);

            return Results.Ok(ToResponseDto(updated));
        })
        .AddEndpointFilter<ValidationFilter<SaveOrderRequest>>();

        group.MapDelete("/{id}", (string id, IOrderStore store) =>
            store.Remove(id)
                ? Results.NoContent()
                : NotFoundProblem(id));

        return app;
    }

    private static IResult NotFoundProblem(string id) =>
        Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            title: "Order not found",
            detail: $"Р—Р°РјРѕРІР»РµРЅРЅСЏ Р· С–РґРµРЅС‚РёС„С–РєР°С‚РѕСЂРѕРј '{id}' РЅРµ Р·РЅР°Р№РґРµРЅРѕ.");

    private static void ApplyStatus(Order order, string? statusText)
    {
        if (string.IsNullOrWhiteSpace(statusText))
            return;

        if (Enum.TryParse<OrderStatus>(statusText.Trim(), ignoreCase: true, out var target))
        {
            if (target == OrderStatus.Confirmed)
                order.Confirm();
            else if (target == OrderStatus.Cancelled)
                order.Cancel();
        }
    }

    private static OrderResponseDto ToResponseDto(Order order) =>
        new(
            order.Id,
            order.CustomerId,
            order.Status.ToString(),
            order.Total,
            order.Lines.Select(l => new OrderLineResponseDto(
                l.ProductId,
                l.ProductName,
                l.Price,
                l.Quantity,
                l.Price * l.Quantity)).ToList());
}

