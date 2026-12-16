using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Data;
using ZoesPetShop.Models;

namespace ZoesPetShop.Services
{
    public class CartService
    {
        private readonly ApplicationDbContext _context;

        public CartService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<CartViewModel> GetCartAsync(string userId)
        {
            var items = await _context.CartItems
                .Include(c => c.Product)
                .Where(c => c.UserId == userId && c.Product != null)
                .OrderBy(c => c.Id)
                .AsNoTracking()
                .ToListAsync();

            return new CartViewModel
            {
                Items = items.Select(i => new CartLineViewModel
                {
                    ProductId = i.ProductId,
                    ProductName = i.Product!.Name,
                    ImageUrl = i.Product.ImageUrl,
                    UnitPrice = i.Product.Price,
                    Quantity = i.Quantity,
                    AvailableStock = i.Product.Stock
                }).ToList()
            };
        }

        public async Task<CartViewModel> GetGuestCartViewModelAsync(Dictionary<int, int> guestCart)
        {
            if (guestCart.Count == 0)
            {
                return new CartViewModel();
            }

            var productIds = guestCart.Keys.ToList();
            var products = await _context.Products
                .Where(p => productIds.Contains(p.Id))
                .AsNoTracking()
                .ToDictionaryAsync(p => p.Id);

            var vm = new CartViewModel();
            foreach (var (productId, qty) in guestCart)
            {
                if (qty <= 0 || !products.TryGetValue(productId, out var product))
                {
                    continue;
                }

                vm.Items.Add(new CartLineViewModel
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    ImageUrl = product.ImageUrl,
                    UnitPrice = product.Price,
                    Quantity = qty,
                    AvailableStock = product.Stock
                });
            }

            return vm;
        }

        public async Task<(bool Success, string? Error)> AddItemAsync(
            string userId, int productId, int quantity)
        {
            if (quantity < 1)
            {
                return (false, "Quantity must be at least 1.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                return (false, "Product not found.");
            }

            if (product.Stock <= 0)
            {
                return (false, $"\"{product.Name}\" is currently out of stock.");
            }

            var existing = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

            int newQuantity = (existing?.Quantity ?? 0) + quantity;

            if (newQuantity > product.Stock)
            {
                return (false, $"Cannot add more than available stock ({product.Stock} units) for \"{product.Name}\".");
            }

            if (existing == null)
            {
                _context.CartItems.Add(new CartItem
                {
                    UserId = userId,
                    ProductId = productId,
                    Quantity = quantity
                });
            }
            else
            {
                existing.Quantity = newQuantity;
            }

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<(bool Success, string? Error)> UpdateQuantityAsync(
            string userId, int productId, int quantity)
        {
            var existing = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

            if (existing == null)
            {
                return (false, "Item not found in cart.");
            }

            if (quantity <= 0)
            {
                _context.CartItems.Remove(existing);
                await _context.SaveChangesAsync();
                return (true, null);
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                _context.CartItems.Remove(existing);
                await _context.SaveChangesAsync();
                return (false, "Product no longer exists.");
            }

            if (quantity > product.Stock)
            {
                return (false, $"Only {product.Stock} units available in stock for \"{product.Name}\".");
            }

            existing.Quantity = quantity;
            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task RemoveItemAsync(string userId, int productId)
        {
            var existing = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

            if (existing != null)
            {
                _context.CartItems.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }

        public async Task ClearCartAsync(string userId)
        {
            var items = await _context.CartItems
                .Where(c => c.UserId == userId)
                .ToListAsync();

            if (items.Count > 0)
            {
                _context.CartItems.RemoveRange(items);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<(bool Success, string? Error)> ValidateStockForQuantityAsync(
            int productId, int desiredQuantity)
        {
            if (desiredQuantity < 1)
            {
                return (false, "Quantity must be at least 1.");
            }

            var product = await _context.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product == null)
            {
                return (false, "Product not found.");
            }

            if (product.Stock <= 0)
            {
                return (false, $"\"{product.Name}\" is currently out of stock.");
            }

            if (desiredQuantity > product.Stock)
            {
                return (false, $"Only {product.Stock} units available in stock for \"{product.Name}\".");
            }

            return (true, null);
        }

        public async Task MergeGuestCartAsync(string userId, Dictionary<int, int> guestCart)
        {
            foreach (var (productId, qty) in guestCart)
            {
                if (qty <= 0) continue;

                var product = await _context.Products
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == productId);

                if (product == null || product.Stock <= 0) continue;

                var existing = await _context.CartItems
                    .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

                int mergedQty = Math.Min((existing?.Quantity ?? 0) + qty, product.Stock);

                if (existing == null)
                {
                    _context.CartItems.Add(new CartItem
                    {
                        UserId = userId,
                        ProductId = productId,
                        Quantity = mergedQty
                    });
                }
                else
                {
                    existing.Quantity = mergedQty;
                }
            }

            await _context.SaveChangesAsync();
        }
    }
}