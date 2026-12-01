using Contracts;
using Core.Domain;
using FluentValidation;

namespace Api.Validation;

public sealed class SaveOrderRequestValidator : AbstractValidator<SaveOrderRequest>
{
    public SaveOrderRequestValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotEmpty().WithMessage("Ідентифікатор клієнта обов'язковий.")
            .MaximumLength(50).WithMessage("Ідентифікатор клієнта не може перевищувати 50 символів.");

        RuleFor(x => x.Status)
            .Must(s => string.IsNullOrWhiteSpace(s) || Enum.TryParse<OrderStatus>(s, ignoreCase: true, out _))
            .WithMessage("Неприпустимий статус замовлення. Дозволені значення: Draft, Confirmed, Cancelled.");

        RuleFor(x => x.Lines)
            .NotNull().WithMessage("Список позицій замовлення обов'язковий.")
            .NotEmpty().WithMessage("Замовлення повинно містити хоча б один рядок товару.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.ProductId)
                .NotEmpty().WithMessage("Код товару обов'язковий.")
                .MaximumLength(32).WithMessage("Код товару не може перевищувати 32 символи.");

            line.RuleFor(l => l.ProductName)
                .NotEmpty().WithMessage("Назва товару обов'язкова.")
                .MaximumLength(200).WithMessage("Назва товару не може перевищувати 200 символів.");

            line.RuleFor(l => l.Price)
                .GreaterThanOrEqualTo(0m).WithMessage("Ціна не може бути від'ємною.");

            line.RuleFor(l => l.Quantity)
                .GreaterThan(0).WithMessage("Кількість має бути більшою за нуль.");
        });
    }
}
