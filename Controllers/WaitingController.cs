using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MealWeb.Controllers
{
    [Authorize]
    public class WaitingController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public WaitingController(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.Users
                .Include(u => u.GroupMembers)
                .FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);

            // 🔐 Safety
            if (user == null)
                return RedirectToAction("Login", "Account");

            // ✅ যদি approved group member হয় → Dashboard
            if (user.GroupMembers.Any(gm => gm.IsApproved))
                return RedirectToAction("Index", "Dashboard");

            // ❌ না হলে Waiting page
            var vm = new WaitingPageVM
            {
                FullName = user.FullName,
                UserName = user.UserName,
                Email = user.Email
            };

            return View(vm);
        }
    }
}
