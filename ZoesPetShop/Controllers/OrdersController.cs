using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Data;
using ZoesPetShop.Models;
using ZoesPetShop.Services;

namespace ZoesPetShop.Controllers
{
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly OrderService _orderService;

        public OrdersController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager,
            OrderService orderService)
        {
            _context = context;
            _userManager = userManager;
            _orderService = orderService;
        }

        [HttpGet]
        public async Task<IActionResult> Index(OrderStatus? status = null)
        {
            var userId = _userManager.GetUserId(User)!;

            var query = _context.Orders
                .Include(o => o.Items)
                .Where(o => o.UserId == userId);

            if (status.HasValue)
            {
                query = query.Where(o => o.Status == status.Value);
            }

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .AsNoTracking()
                .ToListAsync();

            ViewBag.SelectedStatus = status;
            return View(orders);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = _userManager.GetUserId(User)!;

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var userId = _userManager.GetUserId(User)!;

            var order = await _context.Orders
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status == OrderStatus.Shipped || order.Status == OrderStatus.Delivered)
            {
                TempData["Error"] = "Orders that have already been shipped or delivered cannot be cancelled.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var (success, error) = await _orderService.CancelOrderAsync(id);
            if (!success)
            {
                TempData["Error"] = error ?? "Could not cancel the order.";
            }
            else
            {
                TempData["Success"] = $"Order {order.OrderNumber} has been cancelled and stock has been restored.";
            }

            return RedirectToAction(nameof(Details), new { id });
        }
    }
}