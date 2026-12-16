using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZoesPetShop.Data;
using ZoesPetShop.Models;

namespace ZoesPetShop.Controllers
{
    [Authorize]
    public class AddressesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<IdentityUser> _userManager;

        public AddressesController(
            ApplicationDbContext context,
            UserManager<IdentityUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User)!;

            var addresses = await _context.Addresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ThenBy(a => a.Id)
                .AsNoTracking()
                .ToListAsync();

            return View(addresses);
        }

        [HttpGet]
        public IActionResult Create(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new Address());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Address address, string? returnUrl = null)
        {
            var userId = _userManager.GetUserId(User)!;
            address.UserId = userId;
            ModelState.Remove(nameof(Address.UserId));

            if (!ModelState.IsValid)
            {
                ViewBag.ReturnUrl = returnUrl;
                return View(address);
            }

            if (address.IsDefault)
            {
                await ClearDefaultAddressesAsync(userId);
            }
            else if (!await _context.Addresses.AnyAsync(a => a.UserId == userId))
            {
                // Prima adresa salvata devine automat default
                address.IsDefault = true;
            }

            _context.Addresses.Add(address);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Delivery address saved.";

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetDefault(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var address = await _context.Addresses
                .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);

            if (address == null)
            {
                return NotFound();
            }

            await ClearDefaultAddressesAsync(userId);
            address.IsDefault = true;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Default address updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var address = await _context.Addresses
                .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);

            if (address == null)
            {
                return NotFound();
            }

            _context.Addresses.Remove(address);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Address deleted.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ClearDefaultAddressesAsync(string userId)
        {
            var existing = await _context.Addresses
                .Where(a => a.UserId == userId && a.IsDefault)
                .ToListAsync();

            foreach (var addr in existing)
            {
                addr.IsDefault = false;
            }
        }
    }
}