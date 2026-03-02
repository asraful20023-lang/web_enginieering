
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Drawing.Charts;
using DocumentFormat.OpenXml.InkML;
using MealWeb.Data;
using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Exchange.WebServices.Data;
using Rotativa.AspNetCore;
using Rotativa.AspNetCore.Options;
using System;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Orientation = Rotativa.AspNetCore.Options.Orientation;

namespace MealWeb.Controllers
{
    [Authorize]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ILogger<AdminController> _logger;


        public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILogger<AdminController> logger)
        {
            _db = db;
            _userManager = userManager;
            _logger = logger;
    
        }
        //===================
        // GET: /Admin
        //===================
        public async Task<IActionResult> Index()
        {
            var today = DateTime.UtcNow.Date;

            var setting = await _db.AppSettings.FirstOrDefaultAsync();
            var cutoff = setting?.CutOffTime ?? new TimeSpan(11, 0, 0);

            var usersCount = await _userManager.Users.CountAsync();

            var todayMeals = await _db.Meals
                .Where(m => m.Date == today)
                .ToListAsync();

            var todayLunch = todayMeals.Count(m => m.Lunch);
            var todayDinner = todayMeals.Count(m => m.Dinner);
            var todayTotal = todayLunch + todayDinner;

            // build today detail rows
            var todayDetails = todayMeals
                .Join(_userManager.Users, m => m.UserId, u => u.Id, (m, u) => new DailyMealRowVM
                {
                    Date = m.Date,
                    UserId = u.Id,
                    UserName = u.UserName,
                    Lunch = m.Lunch,
                    Dinner = m.Dinner,
                    ConfirmedByAdmin = !string.IsNullOrEmpty(m.ConfirmedByAdminId),
                    ConfirmedByAdminId = m.ConfirmedByAdminId
                })
                .OrderBy(d => d.UserName)
                .ToList();

            // Monthly summaries (last 30 days or current month)
            var startOfMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
            var monthMeals = await _db.MealHistories
                .Where(h => h.Date >= startOfMonth)
                .ToListAsync();

            var monthlySummary = monthMeals
                .GroupBy(h => h.UserId)
                .Select(g =>
                {
                    var u = _userManager.Users.FirstOrDefault(x => x.Id == g.Key);
                    return new UserMonthlySummaryVM
                    {
                        UserId = g.Key,
                        UserName = u?.UserName ?? g.Key,
                        LunchCount = g.Count(x => x.Lunch),
                        DinnerCount = g.Count(x => x.Dinner)
                    };
                }).OrderByDescending(x => x.TotalMeals).ToList();

            var vm = new AdminAdvancedVM
            {
                AdminName = (await _userManager.GetUserAsync(User))?.UserName,
                TotalUsers = usersCount,
                TodayTotalMeals = todayTotal,
                TodayLunch = todayLunch,
                TodayDinner = todayDinner,
                CutOffTime = cutoff.ToString(@"hh\:mm"),
                TodayDetails = todayDetails,
                MonthlySummaries = monthlySummary
            };

            return View(vm);
        }







        //==================
        //IsGroupAdmin
        //==================
        private async Task<bool> IsGroupAdmin()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return false;

            // শুধুমাত্র AdminId চেক না করে, মেম্বার টেবিল চেক করা হচ্ছে
            return await _db.Groups
                .AnyAsync(g => g.Members.Any(m => m.UserId == user.Id && m.IsAdmin));
        }







        //=======================================
        // DataTables server-side: GetUsers
        //=========================================
        [HttpPost]
        public async Task<IActionResult> GetUsers()
        {
            var draw = Request.Form["draw"].FirstOrDefault();
            var start = Request.Form["start"].FirstOrDefault();
            var length = Request.Form["length"].FirstOrDefault();
            var searchValue = Request.Form["search[value]"].FirstOrDefault();

            int pageSize = length != null ? Convert.ToInt32(length) : 10;
            int skip = start != null ? Convert.ToInt32(start) : 0;

            var query = _userManager.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchValue))
            {
                searchValue = searchValue.Trim().ToLower();
                query = query.Where(u => u.UserName.ToLower().Contains(searchValue) || u.Email.ToLower().Contains(searchValue));
            }

            int recordsTotal = await _userManager.Users.CountAsync();
            int recordsFiltered = await query.CountAsync();

            var data = await query.OrderBy(u => u.UserName)
                .Skip(skip)
                .Take(pageSize)
                .Select(u => new {
                    userId = u.Id,
                    userName = u.UserName,
                    email = u.Email,
                    actions = $"<button class='btn btn-sm btn-danger deleteUserBtn' data-id='{u.Id}'>Delete</button>"
                })
                .ToListAsync();

            return Json(new { draw = draw, recordsTotal = recordsTotal, recordsFiltered = recordsFiltered, data = data });
        }









        //=================
        //MakeAdmin
        //===================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MakeAdmin(Guid groupId, string userId)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if(currentUser == null)
                return Unauthorized();

            var group = await _db.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if(group == null)
                return NotFound();

            //only current admin can make another admin
            if(group.AdminId != currentUser.Id)
                return Forbid();


            //user must be a member of the group
            var member = await _db.GroupMembers
                .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId && m.IsApproved);


            if(member == null)
                return Json(new { success = false, message = "User must be an approved member of the group" });

            //change admin
            group.AdminId = userId;
            _db.Groups.Update(group);
            await _db.SaveChangesAsync();

            return Json(new { success = true, message = "Admin changed successfully" });
        }








        //========================
        // RestoreAdmin
        //========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreAdmin(Guid groupId)
        {
            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return Unauthorized();

            var group = await _db.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null)
                return NotFound();


            //only current admin can restore admin
            if (group.AdminId != currentUser.Id)
                return Forbid();

            group.AdminId = currentUser.Id;
            await _db.SaveChangesAsync();
            return Json(new { success = true, message = "Admin restored successfully" });
        }


        // ============================================
        // MONTHLY MEAL HISTORY (MAIN ACTION)
        // ============================================
        public async Task<IActionResult> MealHistory(int? month, int? year)
        {
            try
            {
                // 1. Get current admin user
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                    return RedirectToAction("Index", "Dashboard");


                // ✅ FIX: IsAdmin = true চেক করুন
                var groupMember = await _db.GroupMembers
                    .AsNoTracking()
                    .FirstOrDefaultAsync(gm => gm.UserId == userId && gm.IsAdmin && gm.IsApproved);

                if (groupMember == null)
                {
                    TempData["Error"] = "You are not a group admin.";
                    return RedirectToAction("Index", "Dashboard");
                }


                // 2. Verify admin owns a group
                var group = await _db.Groups
                    .AsNoTracking()
                    .FirstOrDefaultAsync(g => g.AdminId == userId);

                if (group == null)
                {
                    TempData["Error"] = "You are not a group admin.";
                    return RedirectToAction("Index", "Dashboard");
                }

                // 3. Determine selected month and year
                int selectedMonth = month ?? DateTime.Now.Month;
                int selectedYear = year ?? DateTime.Now.Year;

                // Validate month range
                if (selectedMonth < 1 || selectedMonth > 12)
                    selectedMonth = DateTime.Now.Month;

                // 4. Get month details
                int daysInMonth = DateTime.DaysInMonth(selectedYear, selectedMonth);
                string monthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(selectedMonth);

                // 5. Build the report
                var model = await GenerateMonthlyReport( group.Id, selectedMonth, selectedYear);

                model.GroupId = group.Id;
                model.GroupName = group.GroupName;
                model.SelectedMonth = selectedMonth;
                model.SelectedMonthName = monthName;
                model.SelectedYear = selectedYear;
                model.DaysInMonth = daysInMonth;

                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in MealHistory");
                TempData["Error"] = "An error occurred while loading meal history.";
                return RedirectToAction("Index", "Dashboard");
            }
        }








        //==============
        //GenerateRepost
        //core business logic: generate monthly meal for group
        //=================

        private async Task<MonthlyMealReportVM> GenerateMonthlyReport(Guid groupId,int month, int year)
        {
            try
            {
                int daysInMonth = DateTime.DaysInMonth(year, month);

                // Get all approved members of the group
                var members = await _db.GroupMembers
                    .Where(gm => gm.GroupId == groupId && gm.IsApproved)
                    .Include(gm => gm.User)
                    .AsNoTracking()
                    .ToListAsync();

                // ✅ FIX: Create memberIds list BEFORE using in LINQ
                var memberIds = members.Select(m => m.UserId).ToList();

                // ✅ FIX: Now memberIds is a concrete list, not null
                var meals = new List<Meal>();
                if (memberIds.Any())
                {
                    meals = await _db.Meals
                        .Where(m => m.Date.Year == year &&
                                    m.Date.Month == month &&
                                    memberIds.Contains(m.UserId))
                        .AsNoTracking()
                        .ToListAsync();
                }

                var model = new MonthlyMealReportVM
                {
                    SelectedMonth = month,
                    SelectedYear = year,
                    DaysInMonth = daysInMonth
                };

                int overallLunch = 0;
                int overallDinner = 0;
                int overallTotal = 0;

                // Build per-member rows
                foreach (var member in members.OrderBy(m => m.User.UserName))
                {
                    var row = new MemberMealRow
                    {
                        UserId = member.UserId,
                        MemberName = member.User.UserName,
                        Email = member.User.Email ?? string.Empty
                    };

                    // Initialize daily meals for this month
                    for (int day = 1; day <= daysInMonth; day++)
                    {
                        row.DailyMeals[day] = 0;
                    }

                    // Process meals for each day
                    var memberMeals = meals.Where(m => m.UserId == member.UserId).ToList();

                    foreach (var meal in memberMeals)
                    {
                        int day = meal.Date.Day;
                        int count = 0;

                        if (meal.Lunch) count++;
                        if (meal.Dinner) count++;

                        row.DailyMeals[day] = count;

                        if (meal.Lunch) row.LunchTotal++;
                        if (meal.Dinner) row.DinnerTotal++;

                        row.TotalCost += meal.Cost;
                    }

                    overallLunch += row.LunchTotal;
                    overallDinner += row.DinnerTotal;
                    overallTotal += row.Total;

                    model.Members.Add(row);
                }

                model.OverallTotal = overallTotal;
                model.TotalLunchCount = overallLunch;
                model.TotalDinnerCount = overallDinner;

                return model;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error in GenerateMonthlyReport");
                throw;
            }
        }










        // ============================================
        // DOWNLOAD EXCEL
        // ============================================
        [HttpGet]
        public async Task<IActionResult> DownloadExcel(int month, int year)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                var group = await _db.Groups
                    .AsNoTracking()
                    .FirstOrDefaultAsync(g => g.AdminId == userId);

                if (group == null)
                    return Forbid();

                var model = await GenerateMonthlyReport(group.Id, month, year);
                model.GroupName = group.GroupName;

                using var workbook = new XLWorkbook();
                var ws = workbook.Worksheets.Add($"Meal Report {month}/{year}");

                // Add title
                ws.Cell(1, 1).Value = $"Meal History - {model.GroupName}";
                ws.Cell(1, 1).Style.Font.Bold = true;
                ws.Cell(1, 1).Style.Font.FontSize = 14;

                ws.Cell(2, 1).Value = $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month)} {year}";
                ws.Cell(2, 1).Style.Font.Bold = true;
                ws.Cell(2, 1).Style.Font.FontSize = 12;

                // Headers
                int headerRow = 4;
                ws.Cell(headerRow, 1).Value = "Member";
                ws.Cell(headerRow, 1).Style.Font.Bold = true;
                ws.Cell(headerRow, 1).Style.Fill.BackgroundColor = XLColor.FromArgb(0, 51, 102);
                ws.Cell(headerRow, 1).Style.Font.FontColor = XLColor.White;

                for (int day = 1; day <= model.DaysInMonth; day++)
                {
                    var cell = ws.Cell(headerRow, day + 1);
                    cell.Value = day;
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.BackgroundColor = XLColor.FromArgb(0, 51, 102);
                    cell.Style.Font.FontColor = XLColor.White;
                    cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                }

                // Total columns
                var lunchTotalCell = ws.Cell(headerRow, model.DaysInMonth + 2);
                lunchTotalCell.Value = "Lunch Total";
                lunchTotalCell.Style.Font.Bold = true;
                lunchTotalCell.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 193, 7);
                lunchTotalCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                var dinnerTotalCell = ws.Cell(headerRow, model.DaysInMonth + 3);
                dinnerTotalCell.Value = "Dinner Total";
                dinnerTotalCell.Style.Font.Bold = true;
                dinnerTotalCell.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 152, 0);
                dinnerTotalCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                var totalCell = ws.Cell(headerRow, model.DaysInMonth + 4);
                totalCell.Value = "Total";
                totalCell.Style.Font.Bold = true;
                totalCell.Style.Fill.BackgroundColor = XLColor.FromArgb(76, 175, 80);
                totalCell.Style.Font.FontColor = XLColor.White;
                totalCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Data rows
                int row = headerRow + 1;
                foreach (var member in model.Members)
                {
                    ws.Cell(row, 1).Value = member.MemberName;
                    ws.Cell(row, 1).Style.Font.Bold = true;

                    for (int day = 1; day <= model.DaysInMonth; day++)
                    {
                        var cell = ws.Cell(row, day + 1);
                        cell.Value = member.DailyMeals[day];
                        cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    }

                    var ltCell = ws.Cell(row, model.DaysInMonth + 2);
                    ltCell.Value = member.LunchTotal;
                    ltCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    ltCell.Style.Font.Bold = true;

                    var dtCell = ws.Cell(row, model.DaysInMonth + 3);
                    dtCell.Value = member.DinnerTotal;
                    dtCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    dtCell.Style.Font.Bold = true;

                    var tCell = ws.Cell(row, model.DaysInMonth + 4);
                    tCell.Value = member.Total;
                    tCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                    tCell.Style.Font.Bold = true;
                    tCell.Style.Fill.BackgroundColor = XLColor.FromArgb(200, 230, 201);

                    row++;
                }

                // Overall totals row
                ws.Cell(row, 1).Value = "TOTAL";
                ws.Cell(row, 1).Style.Font.Bold = true;
                ws.Cell(row, 1).Style.Fill.BackgroundColor = XLColor.FromArgb(230, 230, 230);

                var overallLunchCell = ws.Cell(row, model.DaysInMonth + 2);
                overallLunchCell.Value = model.TotalLunchCount;
                overallLunchCell.Style.Font.Bold = true;
                overallLunchCell.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 250, 200);
                overallLunchCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                var overallDinnerCell = ws.Cell(row, model.DaysInMonth + 3);
                overallDinnerCell.Value = model.TotalDinnerCount;
                overallDinnerCell.Style.Font.Bold = true;
                overallDinnerCell.Style.Fill.BackgroundColor = XLColor.FromArgb(255, 240, 200);
                overallDinnerCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                var overallTotalCell = ws.Cell(row, model.DaysInMonth + 4);
                overallTotalCell.Value = model.OverallTotal;
                overallTotalCell.Style.Font.Bold = true;
                overallTotalCell.Style.Fill.BackgroundColor = XLColor.FromArgb(76, 175, 80);
                overallTotalCell.Style.Font.FontColor = XLColor.White;
                overallTotalCell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // Auto-fit columns
                ws.Columns().AdjustToContents();

                using var stream = new MemoryStream();
                workbook.SaveAs(stream);

                var fileName = $"MealHistory_{model.GroupName}_{month:D2}_{year}.xlsx";
                return File(stream.ToArray(),
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    fileName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exporting Excel");
                TempData["Error"] = "Error exporting to Excel.";
                return RedirectToAction("MealHistory");
            }
        }




        // ============================================
        // DOWNLOAD PDF
        // ============================================
        [HttpGet]
        public async Task<IActionResult> DownloadPdf(int month, int year)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrEmpty(userId))
                    return Unauthorized();

                var group = await _db.Groups
                    .AsNoTracking()
                    .FirstOrDefaultAsync(g => g.AdminId == userId);

                if (group == null)
                    return Forbid();

                var model = await GenerateMonthlyReport(group.Id, month, year);
                model.GroupName = group.GroupName;
                model.SelectedMonthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month);

                return new ViewAsPdf("MonthlyReportPdf", model)
                {
                    PageOrientation = Orientation.Landscape,
                    PageMargins = { Left = 10, Right = 10, Top = 10, Bottom = 10 },
                    FileName = $"MealHistory_{model.GroupName}_{month:D2}_{year}.pdf"
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating PDF");
                TempData["Error"] = "Error generating PDF.";
                return RedirectToAction("MealHistory");
            }
        }










        // Admin can update cut-off time
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCutOff(string cutOff) // expecting "HH:mm"
        {
            if (!TimeSpan.TryParse(cutOff, out var ts)) return BadRequest("Invalid time");

            var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Id == 1);
            if (setting == null)
            {
                setting = new AppSetting { CutOffTime = ts };
                _db.AppSettings.Add(setting);
            }
            else
            {
                setting.CutOffTime = ts;
                _db.AppSettings.Update(setting);
            }
            await _db.SaveChangesAsync();

            return Json(new { success = true, cutOff = ts.ToString(@"hh\:mm") });
        }








        //========================
        // Admin confirm or add meal for a user (admin action)
        //=========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmMeal(string userId, bool lunch, bool dinner)
        {
            if (string.IsNullOrEmpty(userId)) 
                return BadRequest("Missing userId");


            var admin = await _userManager.GetUserAsync(User);
            if (admin == null)
                return Unauthorized();


            //admin seek the group
            var group = await _db.Groups
                .FirstOrDefaultAsync(g => g.AdminId == admin.Id);

            if (group == null)
                return BadRequest("Admin has no group");


            var today = DateTime.UtcNow.Date;



            //save in meal table
            var meal = await _db.Meals.FirstOrDefaultAsync(m => m.UserId == userId && m.Date == today);
            if (meal == null)
            {
                meal = new Meal
                {
                    UserId = userId,
                    Date = today,
                    Lunch = lunch,
                    Dinner = dinner,
                    ConfirmedByAdminId = admin.Id,  //confirm by admin
                    CreatedAt = DateTime.UtcNow
                };
                _db.Meals.Add(meal);
            }
            else
            {
                meal.Lunch = lunch;
                meal.Dinner = dinner;
                meal.ConfirmedByAdminId = admin.Id;  //confirm by admin
     
            }

            // ===== MealHistories টেবিলে save করা (এডমিন কনফার্ম হলেই) =====
            var history = await _db.MealHistories
                .FirstOrDefaultAsync(h => h.UserId == userId && h.Date == today);

            if (history == null)
            {
                history = new MealHistory 
                {
                    UserId = userId,
                    GroupId = group.Id,
                    Date = today,
                    Lunch = lunch,
                    Dinner = dinner,
                    Cost = 0
                };
                _db.MealHistories.Add(history);
            }
            else
            {
                history.Lunch = lunch;
                history.Dinner = dinner;

            }

            try
            {
                await _db.SaveChangesAsync();
                return Json(new {success = true, message = "Meal confirmed successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error confirming meal");
                return BadRequest("Could not confirm meal");
            }
        }








        //========================
        // DeleteUser
        //========================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteUser(string userId)
        {
            if (string.IsNullOrEmpty(userId)) return BadRequest("Missing userId");

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            if (user.UserName == "Admin") return BadRequest("Admin cannot be deleted");

            var res = await _userManager.DeleteAsync(user);
            if (!res.Succeeded) return BadRequest("Could not delete");

            return Json(new { success = true });
        }








        // Get daily meals (optionally by date)
        [HttpGet]
        public async Task<IActionResult> GetDailyMeals(string date = "")
        {
            DateTime day;
            if (!DateTime.TryParse(date, out day)) day = DateTime.UtcNow.Date;

            var rows = await _db.Meals
                .Where(m => m.Date == day)
                .Join(_userManager.Users, m => m.UserId, u => u.Id, (m, u) => new {
                    date = m.Date,
                    userId = u.Id,
                    userName = u.UserName,
                    lunch = m.Lunch,
                    dinner = m.Dinner,
                    confirmedBy = m.ConfirmedByAdminId
                }).OrderBy(x => x.userName)
                .ToListAsync();

            return Json(new { total = rows.Count, items = rows });
        }







        //=========================
        // Monthly details per user
        //=========================
        [HttpGet]
        public async Task<IActionResult> GetUserMonthly(string userId, string month = "")
        {
            if (string.IsNullOrEmpty(userId)) return BadRequest("userId required");

            DateTime start;
            if (!string.IsNullOrEmpty(month) && DateTime.TryParse(month + "-01", out start))
            {
                // ok
            }
            else
            {
                start = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
            }
            var end = start.AddMonths(1);

            var items = await _db.MealHistories.Where(h => h.UserId == userId && h.Date >= start && h.Date < end)
                .OrderByDescending(h => h.Date)
                .Select(h => new {
                    date = h.Date,
                    lunch = h.Lunch,
                    dinner = h.Dinner,
                    cost = h.Cost
                }).ToListAsync();

            // summary
            var lunchCount = items.Count(x => x.lunch);
            var dinnerCount = items.Count(x => x.dinner);

            return Json(new { userId, lunchCount, dinnerCount, total = lunchCount + dinnerCount, items });
        }

    
     




  
        //=====================
        //GetDeliveryList
        //========================
        [HttpGet]
        public async Task<IActionResult> GetDeliveryList(string date = "")
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null)
                return Unauthorized();

            // ১. এডমিনের গ্রুপটি খুঁজে বের করা
            var group = await _db.Groups
                .Include(g => g.Members)
                .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(g => g.Members.Any(m => m.UserId == admin.Id && m.IsAdmin && m.IsApproved));

            if (group == null) 
                return Json(new { success = false, message = "No group found for this admin." });

            // ২. তারিখ নির্ধারণ করা (বাংলাদেশ সময় অনুযায়ী +6 hours যোগ করা হয়েছে আপনার রিকোয়ারমেন্ট অনুযায়ী)
            DateTime day;
            if (!DateTime.TryParse(date, out day))
                day = DateTime.UtcNow.AddHours(6).Date;
            else
                day = day.Date;

            // ৩. শুধুমাত্র ওই গ্রুপের এপ্রুভড মেম্বারদের ইউজার আইডি নেওয়া
            var approvedMembers = group.Members
                .Where(m => m.IsApproved)
                .Select(m => m.User)
                .ToList();

            var memberIds = approvedMembers.Select(u => u.Id).ToList();

            // ৪. ওই দিনের মিল অর্ডার এবং ডেলিভারি রেকর্ড নিয়ে আসা
            var meals = await _db.Meals
                .Where(m => m.Date == day && memberIds.Contains(m.UserId))
                .ToListAsync();

            var deliveredRecords = await _db.ReceivedMeals
                .Where(r => r.Date == day && r.GroupId == group.Id && memberIds.Contains(r.UserId))
                .ToListAsync();

            //  ফ্রন্টএন্ডের জাভাস্ক্রিপ্ট (Deliveries.cshtml) অনুযায়ী ডাটা ফরম্যাট করা
            var resultList = approvedMembers.Select(u =>
            {
                var meal = meals.FirstOrDefault(m => m.UserId == u.Id);
                var del = deliveredRecords.FirstOrDefault(d => d.UserId == u.Id);

                return new
                {
                    userId = u.Id,
                    userName = u.UserName,
                    fullName = u.FullName,
                    email = u.Email,

                    orderedLunch = meal?.Lunch ?? false,
                    orderedDinner = meal?.Dinner ?? false,

                    deliveredLunch = del?.LunchReceived ?? false,
                    deliveredDinner = del?.DinnerReceived ?? false,

                 
                    lunchDeliveredAt = del?.LunchDeliveredAt,
                    dinnerDeliveredAt = del?.DinnerDeliveredAt
                };

            }).OrderBy(x => x.userName).ToList();

            return Json(resultList);
        }












        // ===========================
        // /Admin/MarkDelivered
        //==============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDelivered(string userId, bool lunch, bool dinner)
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null)
                return Json(new { success = false, message = "Unauthorized" });

            var group = await _db.Groups.FirstOrDefaultAsync(g => g.AdminId == admin.Id);
            
            if (group == null)
                return Json(new { success = false, message = "No group found." });

            var today = DateTime.UtcNow.AddHours(6).Date;

            // নিশ্চিত করা হচ্ছে ইউজার এই গ্রুপের approved member
            var isMember = await _db.GroupMembers.AnyAsync(gm =>
                gm.GroupId == group.Id &&
                gm.UserId == userId &&
                gm.IsApproved);

            if (!isMember)
                return Json(new { success = false, message = "User not a member." });

            // ✅ প্রথমে Meals টেবিল থেকে ডেটা নিন (যা ইউজার অর্ডার করেছে)
            var meal = await _db.Meals
                .FirstOrDefaultAsync(m => m.UserId == userId && m.Date == today);

            if(meal == null)
                return Json(new { success = false, message = "No meal order found for this user today." });

            // // ReceivedMeal খোঁজা বা তৈরি করা
            var rec = await _db.ReceivedMeals.FirstOrDefaultAsync(r =>
                r.UserId == userId &&
                r.Date == today &&
                r.GroupId == group.Id);

            if(rec == null)
            {
                rec = new ReceivedMeal 
                { 
                  UserId = userId,
                  GroupId = group.Id,
                  Date = today,
                    DeliveredByAdminId = admin.Id
                };
                _db.ReceivedMeals.Add(rec);
            }

            //lunch ডেলিভার্ড মার্ক করা হচ্ছে
            if(lunch && !rec.LunchReceived)
            {
                rec.LunchReceived = true;
                rec.LunchDeliveredAt = DateTime.UtcNow.AddHours(6);

            }
            //Dinner update
            if(dinner && !rec.DinnerReceived)
            {
                rec.DinnerReceived = true;
                rec.DinnerDeliveredAt = DateTime.UtcNow.AddHours(6);
            }

            // ✅ এখানেই MealHistory টেবিলে সংরক্ষণ করুন (Admin কনফার্ম করলেই)

            // ✅ সঠিক: MealHistory-তে শুধু তখন লিখব যখন উজার অর্ডার করেছিল AND admin কনফার্ম করছে
            // যেমন: meal.Lunch=true (ইউজার অর্ডার) AND lunch=true (admin confirm) তখনই history.Lunch = true

            bool shouldRecordLunch = meal.Lunch && lunch; // ইউজার অর্ডার করেছিল AND admin কনফার্ম করছে
            bool shouldRecordDinner = meal.Dinner && dinner; // ইউজার অর্ডার করেছিল AND admin কনফার্ম করছে

            //যদি অন্তত কোনো একটি মিল confirm হয়েছে তবেই history-তে লিখব

            if(shouldRecordLunch || shouldRecordDinner)
            {
                var history = await _db.MealHistories
                    .FirstOrDefaultAsync(h => h.UserId == userId && h.Date == today);

                if(history == null)
                {
                    // নতুন রেকর্ড - শুধু কনফার্ম করা মিল লিখব
                    history = new MealHistory 
                    { 
                        UserId = userId,
                        GroupId = group.Id,
                        Date = today,
                        Lunch = shouldRecordLunch,   // ✅ Admin যা কনফার্ম করেছে তাই
                        Dinner = shouldRecordDinner,  // ✅ Admin যা কনফার্ম করেছে তাই
                        Cost = 0                     // ✅ Meal থেকে Cost নিন
                    };
                    _db.MealHistories.Add(history);
                }
                else
                {
                                       // বিদ্যমান রেকর্ড আপডেট - শুধু কনফার্ম করা মিল আপডেট করব
                    history.Lunch = shouldRecordLunch;   // ✅ Admin যা কনফার্ম করেছে তাই
                    history.Dinner = shouldRecordDinner;  // ✅ Admin যা কনফার্ম করেছে তাই
                                                          //if (meal.Cost.HasValue)
                                                          //    history.Cost = meal.Cost.Value;  // ✅ Meal থেকে Cost নিন

                }
            }

            // ❌ না হলে MealHistory-তে কিছুই করব না


            try
            {
                await _db.SaveChangesAsync();
                return Json(new
                {
                    success = true,
                    message = "Meal confirmed and record in history",
                    deliveredLunch = rec.LunchReceived,
                    deliveredDinner = rec.DinnerReceived,
                    deliveredAt = rec.DeliveredAt
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error marking delivery");
                return Json(new { success = false, message = "Error saving delivery status" });
            }
        }









        //=========================================
        //======== Deliveries View ==============
        //======================================
        public async Task<IActionResult> Deliveries()
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null) 
                return Challenge();

            var group = await _db.Groups
            .Include(g => g.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(g =>
                g.Members.Any(m => m.UserId == admin.Id && m.IsAdmin == true));


            if (group == null)
            {
                TempData["Error"] = "You have no group.";
                return RedirectToAction("Index");
            }

            var today = DateTime.UtcNow.AddHours(6).Date;


           

            var memberIds = group.Members
                .Where(m => m.IsApproved)
                .Select(m => m.UserId)
                .ToList();

            var meals = await _db.Meals
                .Where(m => m.Date == today && memberIds.Contains(m.UserId))
                .ToListAsync();

            var delivered = await _db.DeliveredMeals
                .Where(d => d.Date == today && d.GroupId == group.Id)
                .ToListAsync();

            var vm = meals.Select(m =>
            {
                var del = delivered.FirstOrDefault(d => d.UserId == m.UserId);
                var member = group.Members.FirstOrDefault(x => x.UserId == m.UserId);
                var user = group.Members.First(x => x.UserId == m.UserId).User;
                //var user = member?.User;

                return new DeliveryRowVM
                {
                    UserId = m.UserId,
                    UserName = user?.UserName ?? "Unknown",
                    LunchOrdered = m.Lunch,
                    DinnerOrdered = m.Dinner,
                    LunchDelivered = del?.LunchDelivered ?? false,
                    DinnerDelivered = del?.DinnerDelivered ?? false
                };
            }).ToList();

            return View(vm);

        }

        //==========================
        // DownloadDeliveries
        //===========================
        [HttpGet]
        public async Task<IActionResult> DownloadDeliveries(string date = "")
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null) return Unauthorized();

            var group = await _db.Groups
                .Include(g => g.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(g => g.AdminId == admin.Id);

            if (group == null) return Forbid();

            DateTime day;
            if (!DateTime.TryParse(date, out day)) day = DateTime.UtcNow.AddHours(6).Date;

            var memberIds = group.Members.Where(m => m.IsApproved).Select(m => m.UserId).ToList();

            var meals = await _db.Meals.Where(m => m.Date == day && memberIds.Contains(m.UserId)).ToListAsync();

            var delivered = await _db.ReceivedMeals.Where(r => r.Date == day && r.GroupId == group.Id).ToListAsync();

            var rows = group.Members
                .Where(m => m.IsApproved)
                .Select(m =>
                {
                    var u = m.User;
                    var meal = meals.FirstOrDefault(x => x.UserId == u.Id);
                    var del = delivered.FirstOrDefault(x => x.UserId == u.Id);
                    return new
                    {
                        UserName = u.UserName,
                        FullName = u.FullName,
                        Email = u.Email,
                        OrderedLunch = meal?.Lunch ?? false,
                        OrderedDinner = meal?.Dinner ?? false,
                        DeliveredLunch = del?.LunchReceived ?? false,
                        DeliveredDinner = del?.DinnerReceived ?? false
                    };
                })
                .OrderBy(x => x.UserName)
                .ToList();

            var sb = new StringBuilder();
            sb.AppendLine("UserName,FullName,Email,OrderedLunch,OrderedDinner,DeliveredLunch,DeliveredDinner");
            foreach (var r in rows)
            {
                // escape commas if needed by wrapping in quotes
                string line = $"\"{r.UserName}\",\"{r.FullName}\",\"{r.Email}\",{(r.OrderedLunch ? "1" : "0")},{(r.OrderedDinner ? "1" : "0")},{(r.DeliveredLunch ? "1" : "0")},{(r.DeliveredDinner ? "1" : "0")}";
                sb.AppendLine(line);
            }

            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var filename = $"deliveries-{day:yyyyMMdd}.csv";
            return File(bytes, "text/csv; charset=utf-8", filename);
        }

        //=========================
        //ConfirmDelivery
        //====================



        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmDelivery(string userId, bool lunch, bool dinner)
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null) return Unauthorized();

            var group = await _db.Groups.FirstOrDefaultAsync(g => g.AdminId == admin.Id);
            if (group == null) return Forbid();

            var today = DateTime.UtcNow.AddHours(6).Date;

            var rec = await _db.DeliveredMeals
                .FirstOrDefaultAsync(x =>
                    x.UserId == userId &&
                    x.GroupId == group.Id &&
                    x.Date == today);

            if (rec == null)
            {
                rec = new DeliveredMeal
                {
                    UserId = userId,
                    GroupId = group.Id,
                    Date = today,
                    LunchDelivered = lunch,
                    DinnerDelivered = dinner,
                    DeliveredByAdminId = admin.Id,
                    DeliveredAt = DateTime.UtcNow
                };
                _db.DeliveredMeals.Add(rec);
            }
            else
            {
                rec.LunchDelivered = true;
                rec.DinnerDelivered = true;
            }

            await _db.SaveChangesAsync();
            return Json(new { success = true });
        }

        //===============
        //ExportExcel
        //================

        [HttpGet]
        public async Task<IActionResult> ExportExcel(DateTime date)
        {
            if (!await IsGroupAdmin())
                return Forbid();

            var data = await _db.ReceivedMeals
                .Include(r => r.User)
                .Where(r => r.Date == date)
                .Select(r => new
                {
                    r.User.UserName,
                    r.User.FullName,
                    Lunch = r.LunchReceived ? "Yes" : "No",
                    LunchTime = r.LunchDeliveredAt,
                    Dinner = r.DinnerReceived ? "Yes" : "No",
                    DinnerTime = r.DinnerDeliveredAt
                })
                .ToListAsync();

            using var wb = new ClosedXML.Excel.XLWorkbook();
            var ws = wb.Worksheets.Add("Deliveries");

            ws.Cell(1, 1).Value = "Username";
            ws.Cell(1, 2).Value = "Full Name";
            ws.Cell(1, 3).Value = "Lunch";
            ws.Cell(1, 4).Value = "Lunch Time";
            ws.Cell(1, 5).Value = "Dinner";
            ws.Cell(1, 6).Value = "Dinner Time";

            for (int i = 0; i < data.Count; i++)
            {
                ws.Cell(i + 2, 1).Value = data[i].UserName;
                ws.Cell(i + 2, 2).Value = data[i].FullName;
                ws.Cell(i + 2, 3).Value = data[i].Lunch;
                ws.Cell(i + 2, 4).Value = data[i].LunchTime?.ToString("HH:mm");
                ws.Cell(i + 2, 5).Value = data[i].Dinner;
                ws.Cell(i + 2, 6).Value = data[i].DinnerTime?.ToString("HH:mm");
            }

            using var stream = new MemoryStream();
            wb.SaveAs(stream);

            return File(
                stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"Deliveries_{date:yyyy-MM-dd}.xlsx"
            );
        }
        //=====================
        //ExportPdf
        //=====================
        public async Task<IActionResult> ExportPdf(DateTime date)
        {
            if (!await IsGroupAdmin())
                return Forbid();

            var list = await _db.ReceivedMeals
                .Include(r => r.User)
                .Where(r => r.Date == date)
                .ToListAsync();

            return new Rotativa.AspNetCore.ViewAsPdf("ExportPdf", list)
            {
                FileName = $"Deliveries_{date:yyyy-MM-dd}.pdf"
            };
        }

    }
}

