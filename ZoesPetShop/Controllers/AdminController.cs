using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Data;
using ZoesPetShop.Models;
using ZoesPetShop.Services;

namespace ZoesPetShop.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
        private const long MaxImageBytes = 5 * 1024 * 1024; // 5 MB

        private readonly ApplicationDbContext _context;
        private readonly OrderService _orderService;
        private readonly IWebHostEnvironment _environment;

        public AdminController(
            ApplicationDbContext context,
            OrderService orderService,
            IWebHostEnvironment environment)
        {
            _context = context;
            _orderService = orderService;
            _environment = environment;
        }

        // ==================== DASHBOARD ====================

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var paidStatuses = new[] { OrderStatus.Paid, OrderStatus.Shipped, OrderStatus.Delivered };

            var ordersForRevenue = await _context.Orders
                .Where(o => paidStatuses.Contains(o.Status))
                .Select(o => o.Total)
                .ToListAsync();

            var vm = new AdminDashboardViewModel
            {
                TotalProducts = await _context.Products.CountAsync(),
                LowStockProducts = await _context.Products.CountAsync(p => p.Stock <= 5),
                TotalCategories = await _context.Categories.CountAsync(),
                TotalOrders = await _context.Orders.CountAsync(),
                PaidOrdersToShip = await _context.Orders.CountAsync(o => o.Status == OrderStatus.Paid),
                TotalRevenue = ordersForRevenue.Sum(),
                RecentOrders = await _context.Orders
                    .Include(o => o.Items)
                    .OrderByDescending(o => o.CreatedAt)
                    .Take(10)
                    .AsNoTracking()
                    .ToListAsync()
            };

            return View(vm);
        }

        // ==================== PRODUCTS CRUD ====================

        [HttpGet]
        public async Task<IActionResult> Products(string? search = null, int? categoryId = null)
        {
            var query = _context.Products
                .Include(p => p.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p => p.Name.ToLower().Contains(term));
            }

            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            var products = await query
                .OrderByDescending(p => p.Id)
                .AsNoTracking()
                .ToListAsync();

            ViewBag.Categories = await _context.Categories.OrderBy(c => c.Name).AsNoTracking().ToListAsync();
            ViewBag.Search = search ?? "";
            ViewBag.CategoryId = categoryId;

            return View(products);
        }

        [HttpGet]
        public async Task<IActionResult> CreateProduct()
        {
            var vm = new ProductFormViewModel
            {
                Stock = 10,
                Categories = await GetCategorySelectListAsync()
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateProduct(ProductFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategorySelectListAsync();
                return View(vm);
            }

            string imageUrl = string.IsNullOrWhiteSpace(vm.ImageUrl)
                ? "/images/logo.png"
                : vm.ImageUrl.Trim();

            if (vm.ImageFile != null && vm.ImageFile.Length > 0)
            {
                var (ok, savedPath, error) = await SaveUploadedImageAsync(vm.ImageFile);
                if (!ok)
                {
                    ModelState.AddModelError(nameof(vm.ImageFile), error!);
                    vm.Categories = await GetCategorySelectListAsync();
                    return View(vm);
                }

                imageUrl = savedPath!;
            }

            var product = new Product
            {
                Name = vm.Name.Trim(),
                Description = vm.Description.Trim(),
                Price = vm.Price,
                Stock = vm.Stock,
                CategoryId = vm.CategoryId,
                ImageUrl = imageUrl
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Product \"{product.Name}\" has been created.";
            return RedirectToAction(nameof(Products));
        }

        [HttpGet]
        public async Task<IActionResult> EditProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            var vm = new ProductFormViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                Stock = product.Stock,
                CategoryId = product.CategoryId,
                ImageUrl = product.ImageUrl,
                Categories = await GetCategorySelectListAsync()
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProduct(ProductFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategorySelectListAsync();
                return View(vm);
            }

            var product = await _context.Products.FindAsync(vm.Id);
            if (product == null)
            {
                return NotFound();
            }

            if (vm.ImageFile != null && vm.ImageFile.Length > 0)
            {
                var (ok, savedPath, error) = await SaveUploadedImageAsync(vm.ImageFile);
                if (!ok)
                {
                    ModelState.AddModelError(nameof(vm.ImageFile), error!);
                    vm.Categories = await GetCategorySelectListAsync();
                    return View(vm);
                }

                product.ImageUrl = savedPath!;
            }
            else if (!string.IsNullOrWhiteSpace(vm.ImageUrl))
            {
                product.ImageUrl = vm.ImageUrl.Trim();
            }

            product.Name = vm.Name.Trim();
            product.Description = vm.Description.Trim();
            product.Price = vm.Price;
            product.Stock = vm.Stock;
            product.CategoryId = vm.CategoryId;

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Product \"{product.Name}\" has been updated.";
            return RedirectToAction(nameof(Products));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound();
            }

            bool isInOrders = await _context.OrderItems.AnyAsync(oi => oi.ProductId == id);
            if (isInOrders)
            {
                TempData["Error"] = $"Cannot delete \"{product.Name}\" because it is referenced in existing orders. Set its stock to 0 instead.";
                return RedirectToAction(nameof(Products));
            }

            var cartItems = await _context.CartItems.Where(c => c.ProductId == id).ToListAsync();
            if (cartItems.Count > 0)
            {
                _context.CartItems.RemoveRange(cartItems);
            }

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Product \"{product.Name}\" has been deleted.";
            return RedirectToAction(nameof(Products));
        }

        // ==================== CATEGORIES CRUD ====================

        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            var categories = await _context.Categories
                .OrderBy(c => c.Name)
                .AsNoTracking()
                .ToListAsync();

            var productCounts = await _context.Products
                .GroupBy(p => p.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            ViewBag.ProductCounts = productCounts;
            return View(categories);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCategory(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                TempData["Error"] = "Category name is required.";
                return RedirectToAction(nameof(Categories));
            }

            var cleanName = name.Trim();
            bool exists = await _context.Categories
                .AnyAsync(c => c.Name.ToLower() == cleanName.ToLower());

            if (exists)
            {
                TempData["Error"] = $"Category \"{cleanName}\" already exists.";
                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Add(new Category { Name = cleanName });
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Category \"{cleanName}\" has been added.";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditCategory(int id, string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                TempData["Error"] = "Category name cannot be empty.";
                return RedirectToAction(nameof(Categories));
            }

            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            var cleanName = name.Trim();
            bool duplicate = await _context.Categories
                .AnyAsync(c => c.Id != id && c.Name.ToLower() == cleanName.ToLower());

            if (duplicate)
            {
                TempData["Error"] = $"Another category named \"{cleanName}\" already exists.";
                return RedirectToAction(nameof(Categories));
            }

            category.Name = cleanName;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Category renamed to \"{cleanName}\".";
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }

            bool hasProducts = await _context.Products.AnyAsync(p => p.CategoryId == id);
            if (hasProducts)
            {
                TempData["Error"] = $"Cannot delete category \"{category.Name}\" while products are assigned to it.";
                return RedirectToAction(nameof(Categories));
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Category \"{category.Name}\" has been deleted.";
            return RedirectToAction(nameof(Categories));
        }

        // ==================== ORDERS MANAGEMENT ====================

        [HttpGet]
        public async Task<IActionResult> Orders(OrderStatus? status = null, string? search = null)
        {
            var query = _context.Orders
                .Include(o => o.Items)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(o => o.Status == status.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(o =>
                    o.OrderNumber.ToLower().Contains(term) ||
                    o.ShippingFullName.ToLower().Contains(term));
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .AsNoTracking()
                .ToListAsync();

            ViewBag.SelectedStatus = status;
            ViewBag.Search = search ?? "";

            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> OrderDetails(int id)
        {
            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
            {
                return NotFound();
            }

            var customer = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == order.UserId);

            ViewBag.CustomerEmail = customer?.Email ?? "Unknown";
            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateOrderStatus(int id, OrderStatus status)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
            if (order == null)
            {
                return NotFound();
            }

            if (status == OrderStatus.Cancelled)
            {
                var (success, error) = await _orderService.CancelOrderAsync(id);
                if (!success)
                {
                    TempData["Error"] = error ?? "Could not cancel order.";
                }
                else
                {
                    TempData["Success"] = $"Order {order.OrderNumber} marked as Cancelled (stock restored if previously deducted).";
                }

                return RedirectToAction(nameof(OrderDetails), new { id });
            }

            if (order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "A cancelled order cannot be moved to another status.";
                return RedirectToAction(nameof(OrderDetails), new { id });
            }

            order.Status = status;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Order {order.OrderNumber} status updated to {status}.";
            return RedirectToAction(nameof(OrderDetails), new { id });
        }

        // ==================== HELPERS ====================

        private async Task<List<SelectListItem>> GetCategorySelectListAsync()
        {
            return await _context.Categories
                .OrderBy(c => c.Name)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToListAsync();
        }

        private async Task<(bool Success, string? RelativePath, string? Error)> SaveUploadedImageAsync(IFormFile file)
        {
            if (file.Length > MaxImageBytes)
            {
                return (false, null, "Image file size cannot exceed 5 MB.");
            }

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            {
                return (false, null, "Only .jpg, .jpeg, .png, .webp, and .gif images are allowed.");
            }

            var uploadsFolder = Path.Combine(_environment.WebRootPath, "images", "products");
            Directory.CreateDirectory(uploadsFolder);

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(uploadsFolder, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return (true, $"/images/products/{fileName}", null);
        }
    }
}