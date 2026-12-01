namespace Contracts;

public sealed record SaveOrderLineRequest(
    string ProductId,
    string ProductName,
    decimal Price,
    int Quantity);

public sealed record SaveOrderRequest(
    string CustomerId,
    string? Status,
    List<SaveOrderLineRequest> Lines);

public sealed record OrderLineResponseDto(
    string ProductId,
    string ProductName,
    decimal Price,
    int Quantity,
    decimal LineTotal);

public sealed record OrderResponseDto(
    string Id,
    string CustomerId,
    string Status,
    decimal Total,
    List<OrderLineResponseDto> Lines);

public sealed record OrderTotalResponseDto(
    string Id,
    decimal Total,
    string Status);

public sealed record PagedOrdersResponse(
    IReadOnlyList<OrderResponseDto> Items,
    int Total,
    int Page,
    int PageSize);

public sealed record ValidationProblemResponse(
    string? Title,
    string? Detail,
    Dictionary<string, string[]>? Errors);
