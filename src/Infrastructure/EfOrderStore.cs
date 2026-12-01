using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class EfOrderStore(AppDbContext db) : IOrderStore
{
    private static Order ToDomain(OrderRow row)
    {
        var order = Order.Create(row.Id, row.CustomerId);
        foreach (var line in row.Lines)
            order.AddLine(line.ProductId, line.ProductName, line.Price, line.Quantity);

        if (Enum.TryParse<OrderStatus>(row.Status, ignoreCase: true, out var status))
        {
            if (status == OrderStatus.Confirmed)
                order.Confirm();
            else if (status == OrderStatus.Cancelled)
                order.Cancel();
        }

        return order;
    }

    private static OrderRow ToRow(Order order) => new()
    {
        Id = order.Id,
        CustomerId = order.CustomerId,
        Status = order.Status.ToString(),
        Lines = order.Lines.Select(l => new OrderLineRow
        {
            OrderId = order.Id,
            ProductId = l.ProductId,
            ProductName = l.ProductName,
            Price = l.Price,
            Quantity = l.Quantity
        }).ToList()
    };

    public IReadOnlyList<Order> List() =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .OrderBy(o => o.Id)
            .AsEnumerable()
            .Select(ToDomain)
            .ToList();

    public Order? GetById(string id) =>
        db.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .SingleOrDefault(o => o.Id == id) is { } row
                ? ToDomain(row)
                : null;

    public void Add(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);
        db.Orders.Add(ToRow(item));
        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            throw new DomainException($"Не вдалося зберегти замовлення '{item.Id}': запис із таким ключем уже існує або порушено обмеження БД.", ex);
        }
    }

    public void Update(Order item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var existing = db.Orders.Include(o => o.Lines).Single(o => o.Id == item.Id);

        existing.CustomerId = item.CustomerId;
        existing.Status = item.Status.ToString();

        db.OrderLines.RemoveRange(existing.Lines);
        existing.Lines = item.Lines.Select(l => new OrderLineRow
        {
            OrderId = item.Id,
            ProductId = l.ProductId,
            ProductName = l.ProductName,
            Price = l.Price,
            Quantity = l.Quantity
        }).ToList();

        db.SaveChanges();
    }

    public bool Remove(string id)
    {
        var row = db.Orders.SingleOrDefault(o => o.Id == id);
        if (row is null)
            return false;

        db.Orders.Remove(row);
        db.SaveChanges();
        return true;
    }
}
