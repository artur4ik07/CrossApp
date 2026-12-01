using System.ComponentModel.DataAnnotations;

namespace Web.Contracts;

public sealed class OrderLineModel
{
    [Required(ErrorMessage = "Код товару обов'язковий.")]
    [StringLength(32, ErrorMessage = "Максимум 32 символи.")]
    public string ProductId { get; set; } = "";

    [Required(ErrorMessage = "Назва товару обов'язкова.")]
    [StringLength(200, ErrorMessage = "Максимум 200 символів.")]
    public string ProductName { get; set; } = "";

    [Range(0, 10000000, ErrorMessage = "Ціна не може бути від'ємною.")]
    public decimal Price { get; set; }

    [Range(1, 100000, ErrorMessage = "Кількість має бути більшою за нуль.")]
    public int Quantity { get; set; } = 1;

    public decimal LineTotal { get; set; }
}

public sealed class OrderModel
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Ідентифікатор клієнта обов'язковий.")]
    [StringLength(50, ErrorMessage = "Максимум 50 символів.")]
    public string CustomerId { get; set; } = "";

    public string Status { get; set; } = "Draft";

    public decimal Total { get; set; }

    public List<OrderLineModel> Lines { get; set; } = [new OrderLineModel()];
}

public sealed record PagedOrdersModel(List<OrderModel> Items, int Total, int Page, int PageSize);

public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null);

public sealed record ValidationProblemResponse(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
