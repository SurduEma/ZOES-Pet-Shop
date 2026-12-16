using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Data;
using ZoesPetShop.Models;

namespace ZoesPetShop.Services
{
    public class OrderService
    {
        private readonly ApplicationDbContext _context;

        public OrderService(ApplicationDbContext context)
        {
            _context = context;
        }

        public static (decimal Subtotal, decimal DeliveryCost, decimal Total) CalculateTotals(
            IEnumerable<(decimal UnitPrice, int Quantity)> items,
            decimal deliveryCost)
        {
            decimal subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
            decimal total = subtotal + deliveryCost;
            return (subtotal, deliveryCost, total);
        }

        public async Task<(bool Success, Order? Order, string? Error)> CreateOrderFromCartAsync(
            string userId,
            int addressId,
            string deliveryCode)
        {
            var delivery = DeliveryOptions.GetByCode(deliveryCode);
            if (delivery == null)
            {
                return (false, null, "Invalid delivery method selected.");
            }

            var address = await _context.Addresses
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);

            if (address == null)
            {
                return (false, null, "Selected delivery address was not found.");
            }

            var cartItems = await _context.CartItems
                .Include(c => c.Product)
                .Where(c => c.UserId == userId && c.Product != null)
                .ToListAsync();

            if (cartItems.Count == 0)
            {
                return (false, null, "Your shopping cart is empty.");
            }

            foreach (var item in cartItems)
            {
                if (item.Product!.Stock < item.Quantity)
                {
                    return (false, null,
                        $"Insufficient stock for \"{item.Product.Name}\". Available: {item.Product.Stock}.");
                }
            }

            var (subtotal, deliveryCost, total) = CalculateTotals(
                cartItems.Select(i => (i.Product!.Price, i.Quantity)),
                delivery.Cost);

            var order = new Order
            {
                OrderNumber = $"ZOE-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                Status = OrderStatus.New,
                ShippingFullName = address.FullName,
                ShippingPhone = address.Phone,
                ShippingStreet = address.Street,
                ShippingCity = address.City,
                ShippingPostalCode = address.PostalCode,
                DeliveryMethod = delivery.Name,
                DeliveryCost = deliveryCost,
                Subtotal = subtotal,
                Total = total,
                StockDeducted = false,
                Items = cartItems.Select(i => new OrderItem
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product!.Name,
                    UnitPrice = i.Product.Price,
                    Quantity = i.Quantity
                }).ToList()
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            return (true, order, null);
        }

        public async Task<(bool Success, string? Error)> ConfirmPaymentAsync(
            int orderId,
            string? paymentIntentId = null)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return (false, "Order not found.");
            }

            // Webhook duplicat: comanda e deja platita si stocul a fost scazut
            if (order.Status == OrderStatus.Paid && order.StockDeducted)
            {
                return (true, null);
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                return (false, "Cannot confirm payment for a cancelled order.");
            }

            // Scadere atomica de stoc (cerinta A7: previne overselling la concurenta)
            foreach (var item in order.Items)
            {
                int rowsAffected = await _context.Database.ExecuteSqlInterpolatedAsync(
                    $"UPDATE Products SET Stock = Stock - {item.Quantity} WHERE Id = {item.ProductId} AND Stock >= {item.Quantity}");

                if (rowsAffected == 0)
                {
                    await transaction.RollbackAsync();

                    // Reincarcam si marcam comanda ca anulata din lipsa de stoc
                    order.Status = OrderStatus.Cancelled;
                    order.StockDeducted = false;
                    await _context.SaveChangesAsync();

                    return (false, $"Insufficient stock to fulfill \"{item.ProductName}\".");
                }
            }

            order.Status = OrderStatus.Paid;
            order.StockDeducted = true;
            if (!string.IsNullOrWhiteSpace(paymentIntentId))
            {
                order.StripePaymentIntentId = paymentIntentId;
            }

            // Golim cosul utilizatorului dupa confirmarea platii
            var userCart = await _context.CartItems
                .Where(c => c.UserId == order.UserId)
                .ToListAsync();

            if (userCart.Count > 0)
            {
                _context.CartItems.RemoveRange(userCart);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (true, null);
        }

        public async Task<bool> MarkPaymentFailedAsync(int orderId)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null)
            {
                return false;
            }

            // Nu suprascriem o comanda deja platita / expediata / livrata
            if (order.Status == OrderStatus.New || order.Status == OrderStatus.Unpaid)
            {
                order.Status = OrderStatus.Unpaid;
                await _context.SaveChangesAsync();
                return true;
            }

            return false;
        }

        public async Task<(bool Success, string? Error)> CancelOrderAsync(int orderId)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null)
            {
                return (false, "Order not found.");
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                return (true, null);
            }

            if (order.Status == OrderStatus.Delivered)
            {
                return (false, "Delivered orders cannot be cancelled.");
            }

            // Restauram stocul daca fusese deja scazut (cerinta A7)
            if (order.StockDeducted)
            {
                foreach (var item in order.Items)
                {
                    await _context.Database.ExecuteSqlInterpolatedAsync(
                        $"UPDATE Products SET Stock = Stock + {item.Quantity} WHERE Id = {item.ProductId}");
                }

                order.StockDeducted = false;
            }

            order.Status = OrderStatus.Cancelled;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (true, null);
        }
    }
}