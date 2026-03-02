using MealWeb.Data;
using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic;
using Microsoft.AspNetCore.SignalR;
using MealWeb.Hubs;

[Authorize]
public class MealController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<MealController> _logger;
    private readonly IHubContext<MealsHub> _mealsHub;

    public MealController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ILogger<MealController> logger,IHubContext<MealsHub> mealsHub)
    {
        _context = context;
        _userManager = userManager;
        _logger = logger;
        _mealsHub = mealsHub;
    }

    private DateTime TodayBd() => DateTime.UtcNow.AddHours(6).Date;

    // ================= GIVE MEAL =================
    //  শুধু Meals টেবিলে যাবে, MealHistories এ যাবে না
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GiveMeal(string type)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) 
            return Challenge();

        var member = await _context.GroupMembers
            .FirstOrDefaultAsync(gm => gm.UserId == user.Id && gm.IsApproved);

        if (member == null)
        {
            TempData["Error"] = "You are not approved in any group.";
            return RedirectToAction("Index", "Dashboard");
        }

        var today = TodayBd();



        var meal = await _context.Meals
            .FirstOrDefaultAsync(m => m.UserId == user.Id && m.Date == today);
    

        if (meal == null)
        {
            meal = new Meal
            {
                UserId = user.Id,
                Date = today,
                Lunch = false,
                Dinner = false,
                CreatedAt = DateTime.UtcNow
                //  ConfirmedByAdminId null রাখা হবে (admin confirm না করা পর্যন্ত)
                // ❌ MealHistories এ যাবে না
            };
            _context.Meals.Add(meal);
        }
   

        switch ((type ?? "").ToLowerInvariant())
        {
            case "lunch":
                meal.Lunch = true;
                break;
            case "dinner":
                meal.Dinner = true;
                break;
            case "both":
                meal.Lunch = true;
                meal.Dinner = true;
                break;
            default:
                TempData["Error"] = "Unknown meal type.";
                return RedirectToAction("Index", "Dashboard");
        } 
        // only save in meal table
        await _context.SaveChangesAsync();
        TempData["Success"] = "Meal submitted successfully!";
        


        return RedirectToAction("Index", "Dashboard");
    }

    // ================= CANCEL MEAL =================
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelMeal(string type)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) 
            return Challenge();

        var member = await _context.GroupMembers
            .FirstOrDefaultAsync(gm => gm.UserId == user.Id && gm.IsApproved);

        if (member == null)
        {
            TempData["Error"] = "You are not approved in any group.";
            return RedirectToAction("Index", "Dashboard");
        }

        var groupId = member.GroupId;
        var today = TodayBd();

        // determine cutoff as above
        TimeSpan cutoff;
        var group = await _context.Groups.FindAsync(groupId);

        if (group != null && group.CutOffTime != default(TimeSpan))
            cutoff = group.CutOffTime;
        else
        {
            var app = await _context.AppSettings.FirstOrDefaultAsync();
            cutoff = app?.CutOffTime ?? new TimeSpan(11, 0, 0);
        }

        var nowBd = DateTime.UtcNow.AddHours(6).TimeOfDay;
        if (nowBd > cutoff)
        {
            TempData["Error"] = $"Cut-off time passed ({cutoff:hh\\:mm}). You cannot cancel meal now.";
            return RedirectToAction("Index", "Dashboard");
        }

        var meal = await _context.Meals.FirstOrDefaultAsync(m => m.UserId == user.Id && m.Date == today);
        if (meal == null)
        {
            TempData["Error"] = "No meal found to cancel.";
            return RedirectToAction("Index", "Dashboard");
        }

        switch ((type ?? "").ToLowerInvariant())
        {
            case "lunch":
                meal.Lunch = false;
                break;
            case "dinner":
                meal.Dinner = false;
                break;
            case "both":
                meal.Lunch = false;
                meal.Dinner = false;
                break;
            default:
                TempData["Error"] = "Unknown cancel type.";
                return RedirectToAction("Index", "Dashboard");
        }

        if (!meal.Lunch && !meal.Dinner)
            _context.Meals.Remove(meal);
        else
            _context.Meals.Update(meal);



        //  MealHistories থেকেও remove করা (যদি ইউজার cancel করে)
        //var history = await _context.MealHistories
        //    .FirstOrDefaultAsync(x =>
        //    x.UserId == user.Id &&
        //    x.Date.Date == today.Date);

        //if (history != null)
        //{
        //    _context.MealHistories.Remove(history);
        //}
        try
        {
            await _context.SaveChangesAsync();
            TempData["Success"] = "Meal cancelled successfully!";
        }
        catch (DbUpdateException ex)
        {
            _logger.LogError(ex, "SaveChanges failed in CancelMeal for user {UserId}", user.Id);
            TempData["Error"] = "Could not cancel meal. Please try again.";
        }

        return RedirectToAction("Index", "Dashboard");
    }


    // ================= MONTHLY REPORT =================
    [Authorize]
    public async Task<IActionResult> MonthlyReport(string userId, int? year, int? month)
    {
        var loggedUser = await _userManager.GetUserAsync(User);
        bool isAdmin = await _userManager.IsInRoleAsync(loggedUser, "Admin");

        if (!isAdmin)
        {
            userId = loggedUser.Id;
        }
        else
        {
            var adminGroup = await _context.GroupMembers
                .FirstOrDefaultAsync(gm =>
                    gm.UserId == loggedUser.Id && gm.IsApproved);

            var targetMember = await _context.GroupMembers
                .FirstOrDefaultAsync(gm =>
                    gm.UserId == userId && gm.IsApproved);

            if (adminGroup == null || targetMember == null ||
                adminGroup.GroupId != targetMember.GroupId)
                return Forbid();
        }

        int y = year ?? DateTime.Now.Year;
        int m = month ?? DateTime.Now.Month;

        var data = await _context.MealHistories
            .Where(x =>
                x.UserId == userId &&
                x.Date.Year == y &&
                x.Date.Month == m)
            .OrderBy(x => x.Date)
            .ToListAsync();

        var vm = new MonthlyMealReportVM
        {
            UserId = userId,
            Year = y,
            Month = m,
            Days = data.Select(x => new DailyMealRowVM
            {
                Date = x.Date,
                Lunch = x.Lunch,
                Dinner = x.Dinner,
                Cost = x.Cost
            }).ToList(),
            TotalLunch = data.Count(x => x.Lunch),
            TotalDinner = data.Count(x => x.Dinner),
            TotalCost = data.Sum(x => x.Cost),
            IsAdminView = isAdmin
        };

        return View(vm);
    }
}