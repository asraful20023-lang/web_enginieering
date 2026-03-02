
using DocumentFormat.OpenXml.Drawing.Spreadsheet;
using MealWeb.Data;
using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Claims;

namespace MealWeb.Controllers
{
    [Authorize]
    [ServiceFilter(typeof(GroupApprovalFilter))]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<DashboardController> _logger;

        public DashboardController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, ILogger<DashboardController> logger)
        {
            _context = context;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task<IActionResult> Index()
        {
            try
            {
                //  FIX 1: user null check and return 
                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    _logger.LogWarning("User not found in Dashboard Index");
                    return RedirectToAction("Login", "Account");
                }

                //  FIX 2: member সরাসরি null check 
                var member = await _context.GroupMembers.AsNoTracking()
                .FirstOrDefaultAsync(gm => gm.UserId == user.Id && gm.IsApproved);

                if (member == null)
                {
                    // যদি মেম্বার না হয় তবে চেক করুন সে কি কোনো রিকোয়েস্ট পাঠিয়েছে কি না
                    var hasRequest = await _context.GroupMembers.AsNoTracking().AnyAsync(gm => gm.UserId == user.Id);
                   
                    if (hasRequest)
                        return RedirectToAction("Index", "Waiting");
                    else
                        return RedirectToAction("Create", "Group");
                }
                //fix 3: group related data eager load করা
                var group = await _context.Groups.AsNoTracking()
                .Include(g => g.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(g => g.Id == member.GroupId);

                if (group == null)
                {
                    _logger.LogWarning($"Group not found for user {member.GroupId}");
                    return RedirectToAction("Index", "Waiting");
                }


                var today = DateTime.UtcNow.AddHours(6).Date;

                //fix 4: user's own meal
                var myMeal = await _context.Meals.AsNoTracking()
                    .FirstOrDefaultAsync(m => m.UserId == user.Id && m.Date == today);

                //fix 5:  approved member ids(List convert)
                var memberIds = group.Members.Where(m => m.IsApproved).
                        Select(m => m.UserId).ToList();

                //fix 6 : if have no member
                if (!memberIds.Any())
                {
                    _logger.LogWarning($"No approved members in group {group.Id}");
                    return RedirectToAction("Index", "Waiting");
                }


                //fix 7: group totals computed from Meals table
                var todayTotalLunch = await _context.Meals.AsNoTracking()
                    .CountAsync(m => memberIds.Contains(m.UserId) && m.Date == today && m.Lunch);

                var todayTotalDinner = await _context.Meals
                    .CountAsync(m => memberIds.Contains(m.UserId) && m.Date == today && m.Dinner);

                // fix 8:  members who ordered today (MemberMeal model)
                var todayOrdered = await _context.Meals
                    .Where(m => m.Date == today && memberIds.Contains(m.UserId) && (m.Lunch || m.Dinner)).AsNoTracking()
                    .Join(_userManager.Users,
                          m => m.UserId,
                          u => u.Id,
                          (m, u) => new MemberMealVM
                          {
                              UserId = u.Id,
                              UserName = u.UserName,
                              Email = u.Email ?? string.Empty, // email optional; if needed you can include it in the join above
                              Lunch = m.Lunch,
                              Dinner = m.Dinner
                          })
                    .OrderBy(x => x.UserName)
                    .ToListAsync();

             

                // fix 9: cutoff pick
                TimeSpan cutoff;
                if (group.CutOffTime != default(TimeSpan))
                {
                    cutoff = group.CutOffTime;
                }
                else
                {
                    try
                    {
                        var settings = await _context.AppSettings.AsNoTracking().FirstOrDefaultAsync();
                        cutoff = settings?.CutOffTime ?? new TimeSpan(11, 0, 0);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to read AppSettings; using default cutoff");
                        cutoff = new TimeSpan(11, 0, 0);
                    }
                }
                // ✅ FIX: IsAdmin দিয়ে চেক করুন (শুধু Group.AdminId নয়)
                var currentUserMember = group.Members.FirstOrDefault(m => m.UserId == user.Id && m.IsApproved);
                bool isAdmin = currentUserMember?.IsAdmin == true;

                var vm = new DashboardVM
                {
                    User = user,
                    UserId = user.Id,
                    UserName = user.UserName,

                    Group = group,
                    GroupId = group.Id,
                    GroupName = group.GroupName,

                    IsAdmin = isAdmin,

                    AdminId = group.AdminId,

                    TotalMembers = memberIds.Count,

                    TodayLunch = myMeal?.Lunch == true ? 1 : 0,
                    TodayDinner = myMeal?.Dinner == true ? 1 : 0,

                    TodayTotalLunch = todayTotalLunch,
                    TodayTotalDinner = todayTotalDinner,

                    // total meals for group (used for today's total)
                    TotalMeals = todayTotalLunch + todayTotalDinner,

                    CutOffTime = cutoff.ToString(@"hh\:mm"),
                    IsMealTimeClosed = DateTime.UtcNow.AddHours(6).TimeOfDay > cutoff,

                    // NEW: set the ordered-members list (MemberMealVM)
                    TodayMembers = todayOrdered
                };

                _logger.LogInformation("Dashboard for user {UserId}: myLunch={MyLunch} myDinner={MyDinner} groupTotals L={L} D={D}",
                    user.Id, vm.TodayLunch, vm.TodayDinner, todayTotalLunch, todayTotalDinner);

                return View(vm);

            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error loading dashboard for user {UserId}", User.Identity.Name);
                TempData["Error"] = "An error occurred. Please try again.";
                return RedirectToAction("Login", "Account");
            }
        }

        // ============================
        // USER DASHBOARD
        // ============================
        [Authorize(Roles = "User,Admin")]
        public async Task<IActionResult> UserDashboard()
        {
            try
            {
                var user = await _userManager.Users
                    .Include(u => u.GroupMembers).AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);

                if (user == null)
                    return Challenge();

                var member = user.GroupMembers
                    .FirstOrDefault(gm => gm.IsApproved);

                if (member == null)
                    return RedirectToAction("Index", "Waiting");

                var group = await _context.Groups.AsNoTracking().FirstOrDefaultAsync(g => g.Id == member.GroupId);

                if (group == null)
                    return RedirectToAction("Index", "Waiting");

                var today = DateTime.UtcNow.AddHours(6).Date;
                var myMeal = await _context.Meals
                        .AsNoTracking()
                        .FirstOrDefaultAsync(m => m.UserId == user.Id && m.Date == today);

                var settings = await _context.AppSettings.AsNoTracking().FirstOrDefaultAsync();
                var cutoff = settings?.CutOffTime ?? new TimeSpan(11, 0, 0);

                var nowBd = DateTime.UtcNow.AddHours(6);
                var vm = new DashboardVM
                {
                    UserId = user.Id,
                    UserName = user.UserName,
                    GroupName = group?.GroupName ?? "Unknown",

                    TotalMembers = await _context.GroupMembers
                            .AsNoTracking()
                            .CountAsync(gm => gm.GroupId == member.GroupId && gm.IsApproved),

                    TotalMeals = myMeal == null ? 0 :
                                (myMeal.Lunch ? 1 : 0) + (myMeal.Dinner ? 1 : 0),

                    TodayLunch = myMeal?.Lunch == true ? 1 : 0,
                    TodayDinner = myMeal?.Dinner == true ? 1 : 0,

                    CutOffTime = cutoff.ToString(@"hh\:mm"),
                    //IsMealTimeClosed = DateTime.UtcNow.TimeOfDay > cutoff

                  
                    IsMealTimeClosed = nowBd.TimeOfDay > cutoff


                };

                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "EError is UserDashboard");
                return RedirectToAction("Index");
            }
        }
        // ============================
        // ADMIN DASHBOARD
        // ============================
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminDashboard()
        {
            try
            {

                var user = await _userManager.Users
                    .Include(u => u.GroupMembers).AsNoTracking()
                    .FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);

                if (user == null)
                    return Challenge();

                var isAdminOfAnyGroup = await _context.GroupMembers
                    .AsNoTracking()
                    .AnyAsync(gm => gm.UserId == user.Id &&
                    gm.IsAdmin &&
                    gm.IsApproved);

                if (!isAdminOfAnyGroup)
                    return RedirectToAction("Index", "Waiting");

                return View();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in AdminDashboard");
                return RedirectToAction("Index");
            }
        }

        //======================
        //GetGroupDailyMeals
        //======================
        [HttpGet]
            public async Task<IActionResult> GetGroupDailyMeals(string date = "")
            {
                try
                {
                    var user = await _userManager.GetUserAsync(User);
                    if (user == null) return Unauthorized();

                    var gm = await _context.GroupMembers
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.UserId == user.Id && x.IsApproved);
                    if (gm == null) return Forbid();

                    var group = await _context.Groups
                        .AsNoTracking()
                        .Include(g => g.Members)
                        .ThenInclude(m => m.User)
                        .FirstOrDefaultAsync(g => g.Id == gm.GroupId);

                    if (group == null) return Forbid();

                    DateTime day;
                    if (!DateTime.TryParse(date, out day))
                        day = DateTime.UtcNow.AddHours(6).Date;

                    var memberIds = group.Members
                        .Where(m => m.IsApproved)
                        .Select(m => m.UserId)
                        .ToList();

                    var rows = await _context.Meals
                        .Where(m => m.Date == day && memberIds.Contains(m.UserId) && (m.Lunch || m.Dinner))
                        .AsNoTracking()
                        .Join(_userManager.Users, m => m.UserId, u => u.Id, (m, u) => new
                        {
                            userId = u.Id,
                            userName = u.UserName,
                            fullName = u.FullName,
                            lunch = m.Lunch,
                            dinner = m.Dinner
                        })
                        .OrderBy(x => x.userName)
                        .ToListAsync();

                    return Json(rows);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in GetGroupDailyMeals");
                    return Json(new { error = "An error occurred" });
                }
            }


            // inside DashboardController class
            [HttpGet]
            public async Task<IActionResult> GetTodayOrders()
            {
                try
                {
                    var user = await _userManager.GetUserAsync(User);
                    if (user == null) return Unauthorized();

                    var member = await _context.GroupMembers.AsNoTracking()
                                .FirstOrDefaultAsync(gm => gm.UserId == user.Id && gm.IsApproved);
                    if (member == null) return Forbid();

                    var group = await _context.Groups.AsNoTracking()
                                .Include(g => g.Members)
                                    .ThenInclude(m => m.User)
                                .FirstOrDefaultAsync(g => g.Id == member.GroupId);

                    if (group == null) return Forbid();

                    var today = DateTime.UtcNow.AddHours(6).Date;

                    var memberIds = group.Members.Where(m => m.IsApproved).Select(m => m.UserId).ToList();

                    var ordered = await _context.Meals
                        .Where(m => m.Date == today && memberIds.Contains(m.UserId) && (m.Lunch || m.Dinner))
                        .Join(_userManager.Users,
                              m => m.UserId,
                              u => u.Id,
                              (m, u) => new MealWeb.ViewModels.MemberMealVM
                              {
                                  UserId = u.Id,
                                  UserName = u.UserName,
                                  Email = u.Email,
                                  Lunch = m.Lunch,
                                  Dinner = m.Dinner
                              })
                        .OrderBy(x => x.UserName)
                        .ToListAsync();

                    return Json(ordered);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error in GetTodayOrders");
                    return Json(new { error = "An error occurred" });
                }
            }


        //======================
        //UpdateCutOff
        //======================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCutOff(Guid groupId, string cutOff)
        {
            // ১. বর্তমান লগইন করা ইউজারকে বের করা
            var user = await _userManager.GetUserAsync(User);
            if (user == null) 
                return Unauthorized();

            // ২. চেক করা হচ্ছে ইউজার ওই গ্রুপের মেম্বার লিস্টে এডমিন হিসেবে আছে কি না
            var group = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId &&
                 g.Members.Any(m => m.UserId == user.Id && m.IsAdmin));

            // যদি গ্রুপ না পাওয়া যায় বা ইউজারের এডমিন পারমিশন না থাকে
            if (group == null)
            {
                return BadRequest("আপনি এই গ্রুপের এডমিন নন অথবা গ্রুপটি খুঁজে পাওয়া যায়নি।");
            }

            // ৩. টাইম ফরম্যাট চেক (যেমন: 11:30)
            if (!TimeSpan.TryParse(cutOff, out var parsed))
            {
                return BadRequest("সময়ের ফরম্যাট সঠিক নয়।");
            }

            // ৪. ডাটাবেজে আপডেট ও সেভ
            group.CutOffTime = parsed;
            await _context.SaveChangesAsync();

            return Json(new { success = true, time = cutOff });
        }



    }
}




