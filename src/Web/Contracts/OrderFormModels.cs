using System.ComponentModel.DataAnnotations;
using Contracts;

namespace Web.Models;

public sealed class OrderLineFormModel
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
}

public sealed class OrderFormModel
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Ідентифікатор клієнта обов'язковий.")]
    [StringLength(50, ErrorMessage = "Максимум 50 символів.")]
    public string CustomerId { get; set; } = "";

    public string Status { get; set; } = "Draft";

    public List<OrderLineFormModel> Lines { get; set; } = [new OrderLineFormModel()];

    public SaveOrderRequest ToRequest() =>
        new(
            CustomerId,
            Status,
            Lines.Select(l => new SaveOrderLineRequest(l.ProductId, l.ProductName, l.Price, l.Quantity)).ToList());

    public static OrderFormModel FromDto(OrderResponseDto dto) =>
        new()
        {
            Id = dto.Id,
            CustomerId = dto.CustomerId,
            Status = dto.Status,
            Lines = dto.Lines.Select(l => new OrderLineFormModel
            {
                ProductId = l.ProductId,
                ProductName = l.ProductName,
                Price = l.Price,
                Quantity = l.Quantity
            }).ToList()
        };
}

public sealed record ApiResult(bool Ok, string? Message = null, Dictionary<string, string[]>? Errors = null);
