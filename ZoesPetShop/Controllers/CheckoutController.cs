using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Stripe.Checkout;
using ZoesPetShop.Data;
using ZoesPetShop.Models;
using ZoesPetShop.Services;

namespace ZoesPetShop.Controllers
{
    [Authorize]
    public class CheckoutController : Controller
    {
        private const string GuestCartKey = "GuestCart";

        private readonly ApplicationDbContext _context;
        private readonly CartService _cartService;
        private readonly OrderService _orderService;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IConfiguration _configuration;

        public CheckoutController(
            ApplicationDbContext context,
            CartService cartService,
            OrderService orderService,
            UserManager<IdentityUser> userManager,
            IConfiguration configuration)
        {
            _context = context;
            _cartService = cartService;
            _orderService = orderService;
            _userManager = userManager;
            _configuration = configuration;
        }

        // Pasul 1: Selectare adresa | Pasul 2: Metoda de livrare | Pasul 3: Sumar & Plata
        [HttpGet]
        public async Task<IActionResult> Index(int step = 1, int? addressId = null, string? deliveryCode = null)
        {
            var userId = _userManager.GetUserId(User)!;
            await MergeGuestCartIfPresentAsync(userId);

            var cart = await _cartService.GetCartAsync(userId);
            if (cart.Items.Count == 0)
            {
                TempData["Error"] = "Your cart is empty. Add products before checking out.";
                return RedirectToAction("Index", "Cart");
            }

            var addresses = await _context.Addresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ThenBy(a => a.Id)
                .AsNoTracking()
                .ToListAsync();

            var selectedAddress = addressId.HasValue
                ? addresses.FirstOrDefault(a => a.Id == addressId.Value)
                : addresses.FirstOrDefault();

            var selectedDelivery = DeliveryOptions.GetByCode(deliveryCode)
                ?? DeliveryOptions.All[0];

            // Validam ca pasii precedenti au fost completati
            if (step >= 2 && selectedAddress == null)
            {
                TempData["Error"] = "Please add and select a delivery address first.";
                step = 1;
            }

            if (step >= 3 && DeliveryOptions.GetByCode(deliveryCode) == null)
            {
                step = 2;
            }

            var vm = new CheckoutViewModel
            {
                Step = Math.Clamp(step, 1, 3),
                Addresses = addresses,
                SelectedAddressId = selectedAddress?.Id,
                SelectedAddress = selectedAddress,
                DeliveryMethods = DeliveryOptions.All,
                SelectedDeliveryCode = selectedDelivery.Code,
                SelectedDelivery = selectedDelivery,
                Cart = cart
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SelectAddress(int addressId)
        {
            return RedirectToAction(nameof(Index), new { step = 2, addressId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SelectDelivery(int addressId, string deliveryCode)
        {
            return RedirectToAction(nameof(Index), new { step = 3, addressId, deliveryCode });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(int addressId, string deliveryCode)
        {
            var userId = _userManager.GetUserId(User)!;

            var stripeKey = _configuration["Stripe:SecretKey"];
            if (string.IsNullOrWhiteSpace(stripeKey))
            {
                TempData["Error"] = "Stripe SecretKey is not configured in .env.";
                return RedirectToAction(nameof(Index), new { step = 3, addressId, deliveryCode });
            }

            var (success, order, error) = await _orderService.CreateOrderFromCartAsync(
                userId, addressId, deliveryCode);

            if (!success || order == null)
            {
                TempData["Error"] = error ?? "Could not create order.";
                return RedirectToAction("Index", "Cart");
            }

            return await RedirectToStripeCheckoutAsync(order);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RetryPayment(int orderId)
        {
            var userId = _userManager.GetUserId(User)!;

            var order = await _context.Orders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            if (order.Status != OrderStatus.New && order.Status != OrderStatus.Unpaid)
            {
                TempData["Error"] = "This order can no longer be paid.";
                return RedirectToAction(nameof(Confirmation), new { orderId = order.Id });
            }

            return await RedirectToStripeCheckoutAsync(order);
        }

        [HttpGet]
        public async Task<IActionResult> Confirmation(int orderId)
        {
            var userId = _userManager.GetUserId(User)!;

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            // IMPORTANT (A6): NU marcam comanda ca Paid aici!
            // Statusul devine Paid doar din WebhooksController.
            return View(order);
        }

        [HttpGet]
        public async Task<IActionResult> Cancelled(int orderId)
        {
            var userId = _userManager.GetUserId(User)!;

            var order = await _context.Orders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

            if (order == null)
            {
                return NotFound();
            }

            return View(order);
        }

        private async Task<IActionResult> RedirectToStripeCheckoutAsync(Order order)
        {
            Stripe.StripeConfiguration.ApiKey = _configuration["Stripe:SecretKey"];

            var domain = $"{Request.Scheme}://{Request.Host}";

            var lineItems = order.Items.Select(item => new SessionLineItemOptions
            {
                Quantity = item.Quantity,
                PriceData = new SessionLineItemPriceDataOptions
                {
                    Currency = "ron",
                    UnitAmount = (long)Math.Round(item.UnitPrice * 100m),
                    ProductData = new SessionLineItemPriceDataProductDataOptions
                    {
                        Name = item.ProductName
                    }
                }
            }).ToList();

            if (order.DeliveryCost > 0)
            {
                lineItems.Add(new SessionLineItemLineItemHelper().BuildDeliveryLineItem(order));
            }

            var metadata = new Dictionary<string, string>
            {
                ["orderId"] = order.Id.ToString(),
                ["orderNumber"] = order.OrderNumber
            };

            var options = new SessionCreateOptions
            {
                Mode = "payment",
                LineItems = lineItems,
                Metadata = metadata,
                PaymentIntentData = new SessionPaymentIntentDataOptions
                {
                    Metadata = metadata
                },
                SuccessUrl = $"{domain}/Checkout/Confirmation?orderId={order.Id}",
                CancelUrl = $"{domain}/Checkout/Cancelled?orderId={order.Id}"
            };

            try
            {
                var sessionService = new SessionService();
                var session = await sessionService.CreateAsync(options);

                order.StripeSessionId = session.Id;
                await _context.SaveChangesAsync();

                Response.Headers.Location = session.Url;
                return new StatusCodeResult(303);
            }
            catch (Stripe.StripeException ex)
            {
                await _orderService.MarkPaymentFailedAsync(order.Id);
                TempData["Error"] = $"Payment error: {ex.Message}";
                return RedirectToAction(nameof(Cancelled), new { orderId = order.Id });
            }
        }

        private async Task MergeGuestCartIfPresentAsync(string userId)
        {
            var json = HttpContext.Session.GetString(GuestCartKey);
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            var guestCart = JsonSerializer.Deserialize<Dictionary<int, int>>(json);
            if (guestCart != null && guestCart.Count > 0)
            {
                await _cartService.MergeGuestCartAsync(userId, guestCart);
                HttpContext.Session.Remove(GuestCartKey);
            }
        }

        private class SessionLineItemLineItemHelper
        {
            public SessionLineItemOptions BuildDeliveryLineItem(Order order)
            {
                return new SessionLineItemOptions
                {
                    Quantity = 1,
                    PriceData = new SessionLineItemPriceDataOptions
                    {
                        Currency = "ron",
                        UnitAmount = (long)Math.Round(order.DeliveryCost * 100m),
                        ProductData = new SessionLineItemPriceDataProductDataOptions
                        {
                            Name = $"Delivery: {order.DeliveryMethod}"
                        }
                    }
                };
            }
        }
    }
}