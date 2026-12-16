using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ZoesPetShop.Services;

namespace ZoesPetShop.Controllers
{
    public class CartController : Controller
    {
        private const string GuestCartKey = "GuestCart";

        private readonly CartService _cartService;
        private readonly UserManager<IdentityUser> _userManager;

        public CartController(
            CartService cartService,
            UserManager<IdentityUser> userManager)
        {
            _cartService = cartService;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var userId = _userManager.GetUserId(User)!;
                await MergeGuestCartIfPresentAsync(userId);
                var cart = await _cartService.GetCartAsync(userId);
                return View(cart);
            }

            var guestCart = GetGuestCart();
            var guestVm = await _cartService.GetGuestCartViewModelAsync(guestCart);
            return View(guestVm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int productId, int quantity = 1, string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var userId = _userManager.GetUserId(User)!;
                await MergeGuestCartIfPresentAsync(userId);

                var (success, error) = await _cartService.AddItemAsync(userId, productId, quantity);
                if (success)
                    TempData["Success"] = "Product added to cart.";
                else
                    TempData["Error"] = error;
            }
            else
            {
                var guestCart = GetGuestCart();
                int newQty = guestCart.GetValueOrDefault(productId, 0) + quantity;

                var (success, error) = await _cartService.ValidateStockForQuantityAsync(productId, newQty);
                if (success)
                {
                    guestCart[productId] = newQty;
                    SaveGuestCart(guestCart);
                    TempData["Success"] = "Product added to cart.";
                }
                else
                {
                    TempData["Error"] = error;
                }
            }

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int productId, int quantity)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var userId = _userManager.GetUserId(User)!;
                var (success, error) = await _cartService.UpdateQuantityAsync(userId, productId, quantity);
                if (success)
                    TempData["Success"] = "Cart updated.";
                else
                    TempData["Error"] = error;
            }
            else
            {
                var guestCart = GetGuestCart();
                if (quantity <= 0)
                {
                    guestCart.Remove(productId);
                    SaveGuestCart(guestCart);
                    TempData["Success"] = "Item removed from cart.";
                }
                else
                {
                    var (success, error) = await _cartService.ValidateStockForQuantityAsync(productId, quantity);
                    if (success)
                    {
                        guestCart[productId] = quantity;
                        SaveGuestCart(guestCart);
                        TempData["Success"] = "Cart updated.";
                    }
                    else
                    {
                        TempData["Error"] = error;
                    }
                }
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int productId)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                var userId = _userManager.GetUserId(User)!;
                await _cartService.RemoveItemAsync(userId, productId);
            }
            else
            {
                var guestCart = GetGuestCart();
                guestCart.Remove(productId);
                SaveGuestCart(guestCart);
            }

            TempData["Success"] = "Item removed from cart.";
            return RedirectToAction(nameof(Index));
        }

        private Dictionary<int, int> GetGuestCart()
        {
            var json = HttpContext.Session.GetString(GuestCartKey);
            if (string.IsNullOrEmpty(json))
            {
                return new Dictionary<int, int>();
            }

            return JsonSerializer.Deserialize<Dictionary<int, int>>(json)
                   ?? new Dictionary<int, int>();
        }

        private void SaveGuestCart(Dictionary<int, int> cart)
        {
            HttpContext.Session.SetString(GuestCartKey, JsonSerializer.Serialize(cart));
        }

        private async Task MergeGuestCartIfPresentAsync(string userId)
        {
            var guestCart = GetGuestCart();
            if (guestCart.Count > 0)
            {
                await _cartService.MergeGuestCartAsync(userId, guestCart);
                HttpContext.Session.Remove(GuestCartKey);
            }
        }
    }
}