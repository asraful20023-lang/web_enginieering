using MealWeb.Data;
using MealWeb.Hubs;
using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Drawing.Text;
using System.Security.Claims;

namespace MealWeb.Controllers
{
    [Authorize]
    public class GroupController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IHubContext<ApprovalHub> _hub;
        private readonly ILogger<GroupController> _logger;

        public GroupController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IHubContext<ApprovalHub> hub, ILogger<GroupController> logger)
        {
            _context = context;
            _userManager = userManager;
            _hub = hub;
            _logger = logger;
        }

        // SHOW MY GROUP
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var group = await _context.Groups
                .Include(g => g.Members)
                    .ThenInclude(m => m.User)
                .FirstOrDefaultAsync(g =>
                                g.AdminId == userId || g.Members.Any(m => m.UserId == userId));

            if (group == null)
                return View(null);

            return View(group);
        }
        //===========================
        // CREATE GROUP (Admin)
        //===========================
        [Authorize]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new CreateGroupVM());
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateGroupVM model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.GetUserAsync(User);

            var alreadyApproved = await _context.GroupMembers
                .AnyAsync(gm => gm.UserId == user.Id && gm.IsApproved);

            if (alreadyApproved)
            {
                TempData["Error"] = "You are already an approved member of another group. Leave that group first or ask admin to remove you.";
                return RedirectToAction("Index", "Dashboard");
            }

            var group = new Group
            {
                GroupName = model.GroupName,
                AdminId = user.Id,
                Members = new List<GroupMember>(),
                CutOffTime = new TimeSpan(11, 0, 0) // default
            };

            // ✅ FIX: প্রথম owner কে IsAdmin = true করুন!
            group.Members.Add(new GroupMember
            {
                UserId = user.Id,
                IsApproved = true,
                IsAdmin = true 
            });

            _context.Groups.Add(group);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Create group failed for user {UserId}", user.Id);
                TempData["Error"] = "Could not create group.";
                return RedirectToAction("Index", "Dashboard");
            }

            return RedirectToAction("Index", "Dashboard");
        }

        // Admin can set group's cut-off time
      

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCutOff(Guid groupId, string cutOff)
        {
            var adminUser = await _userManager.GetUserAsync(User);
            if (adminUser == null)
                return Unauthorized();

            var group = await _context.Groups.FindAsync(groupId);
            if (group == null)
                return NotFound();

            // ✅ FIX: Multi-admin check
            var isCurrentUserAdmin = await _context.GroupMembers
                .AnyAsync(m => m.GroupId == groupId &&
                               m.UserId == adminUser.Id &&
                               m.IsAdmin);

            if (!isCurrentUserAdmin)
                return Forbid();

            if (!TimeSpan.TryParse(cutOff, out var ts))
            {
                TempData["Error"] = "Invalid time format. Use HH:mm";
                return RedirectToAction("Index");
            }

            group.CutOffTime = ts;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Cut-off time updated to {ts:hh\\:mm}";
            return RedirectToAction("Index", "Dashboard");
        }


        //===========================
        //SerchUsers
        //===========================
        // SEARCH for typeahead (GET) -> returns up to 10 users matching q
        [HttpGet]
        public async Task<IActionResult> SearchUsers(string q , Guid groupId)
        {
            if (string.IsNullOrWhiteSpace(q))
                return Json(new object[0]);

            var currentUser = await _userManager.GetUserAsync(User);
            if (currentUser == null)
                return Json(new object[0]);

            // ✅ FIX: সব গ্রুপ খুঁজুন যেখানে current user admin আছে (IsAdmin = true)
            var myGroup = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g =>
                    g.Id == groupId &&
                    g.Members.Any(m => m.UserId == currentUser.Id && m.IsAdmin));



            if (myGroup == null)
                return Json(new object[0]); // admin না হলে কিছু return করবে না

            q = q.Trim().ToLower();

            var candidates = await _userManager.Users
                .Where(u =>
                    (!string.IsNullOrEmpty(u.UserName) && u.UserName.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(u.Email) && u.Email.ToLower().Contains(q)) ||
                    (!string.IsNullOrEmpty(u.FullName) && u.FullName.ToLower().Contains(q)))
                .OrderBy(u => u.UserName)
                .Take(10)
                .Select(u => new { u.Id, u.UserName, u.FullName, u.Email })
                .ToListAsync();

            var ids = candidates.Select(c => c.Id).ToList();

            // ✅ সব গ্রুপে approved members খুঁজুন
            var approvedInAnyGroup = await _context.GroupMembers
                .Where(gm => ids.Contains(gm.UserId) && gm.IsApproved)
                .Select(gm => new { gm.UserId, gm.GroupId, gm.Group.GroupName })
                .ToListAsync();

            // ✅ এই গ্রুপে পেন্ডিং বা approved আছে কিনা
            var inThisGroup = await _context.GroupMembers
                .Where(gm => ids.Contains(gm.UserId) && gm.GroupId == myGroup.Id)
                .Select(gm => new { gm.UserId })
                .ToListAsync();

            var result = candidates.Select(c =>
            {
                // অন্য কোন গ্রুপে অ্যাপ্রুভড আছে কিনা
                var approvedElsewhere = approvedInAnyGroup.FirstOrDefault(x => x.UserId == c.Id && x.GroupId != myGroup.Id);

                // এই গ্রুপে আছে কিনা
                var inThisGroupCheck = inThisGroup.Any(x => x.UserId == c.Id);

                return new
                {
                    id = c.Id,
                    userName = c.UserName,
                    fullName = c.FullName,
                    email = c.Email,
                    // ✅ আগে থেকে এই গ্রুপে আছে কিনা
                    alreadyInThisGroup = inThisGroupCheck,
                    // ✅ অন্য গ্রুপে অ্যাপ্রুভড আছে কিনা
                    alreadyInOtherGroup = approvedElsewhere != null,
                    otherGroupName = approvedElsewhere?.GroupName
                };
            })
            // ✅ Filter: শুধু যারা অন্য গ্রুপে approved নয় তাদের দেখাবে
            .Where(x => !x.alreadyInOtherGroup)
            .ToList();

            return Json(result);
        }




        //===============================
        // Add member (AJAX POST) - admin only, anti-forgery verified
        //===============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddMemberAjax(Guid groupId, string userId)  // ✅ userId parameter
        {
            var adminUser = await _userManager.GetUserAsync(User);
            if (adminUser == null)
                return Json(new { success = false, message = "Unauthorized" });

            var group = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null)
                return Json(new { success = false, message = "Group not found." });



            // ✅ FIX: চেক করুন admin user এই গ্রুপের কোন admin কিনা (IsAdmin = true)
            var isCurrentUserAdmin = group.Members.Any(m =>
                m.UserId == adminUser.Id && m.IsAdmin);

            if (!isCurrentUserAdmin)
                return Json(new { success = false, message = "Only group admins can add members." });

            if (string.IsNullOrWhiteSpace(userId))
                return Json(new { success = false, message = "Please select a user." });

            // ✅ userId থেকে সরাসরি user খুঁজুন (searchText এর বদলে)
            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
                return Json(new { success = false, message = "User not found." });

            if (user.Id == adminUser.Id)
                return Json(new { success = false, message = "You cannot add yourself (you are already the admin)." });

            // Check if user already approved in ANY group
            var alreadyApproved = await _context.GroupMembers
                .Include(gm => gm.Group)
                .FirstOrDefaultAsync(gm => gm.UserId == user.Id && gm.IsApproved);

            if (alreadyApproved != null)
            {
                if (alreadyApproved.GroupId == groupId)
                {
                    return Json(new { success = false, message = "User is already an approved member of this group." });
                }
                else
                {
                    return Json(new { success = false, message = $"User is already member of group '{alreadyApproved.Group?.GroupName ?? alreadyApproved.GroupId.ToString()}'." });
                }
            }

            var existing = await _context.GroupMembers
                .FirstOrDefaultAsync(gm => gm.GroupId == groupId && gm.UserId == user.Id);

            if (existing == null)
            {
                existing = new GroupMember
                {
                    GroupId = groupId,
                    UserId = user.Id,
                    IsApproved = true,
                    IsAdmin = false      //default member
                };
                _context.GroupMembers.Add(existing);
            }
            else
            {
                existing.IsApproved = true;
                _context.GroupMembers.Update(existing);
            }

            try
            {
                await _context.SaveChangesAsync();

                // notify user via SignalR if available
                try
                {
                    if (_hub != null)
                        await _hub.Clients.User(user.Id).SendAsync("Approved");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "SignalR notify failed for user {UserId}", user.Id);
                }

                return Json(new
                {
                    success = true,
                    message = "User added to group successfully.",
                    member = new
                    {
                        userId = user.Id,
                        userName = user.UserName,
                        fullName = user.FullName,
                        email = user.Email
                    }
                });
            }
            catch (DbUpdateException ex)
            {
                _logger.LogError(ex, "Failed to add member {UserId} to group {GroupId}", user.Id, groupId);
                return Json(new { success = false, message = "Could not add user due to database error." });
            }
        }

        // Remove member (AJAX POST) - admin only, anti-forgery verified
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveMemberAjax(Guid groupId, string userId)
        {
            var adminUser = await _userManager.GetUserAsync(User);
            if (adminUser == null) 
                return Json(new { success = false, message = "Unauthorized" });

            var group = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null)
                return Json(new { success = false, message = "Group not found." });



            // ✅ FIX: চেক করুন admin user এই গ্রুপের কোন admin কিনা
            var isCurrentUserAdmin = group.Members.Any(m =>
                m.UserId == adminUser.Id && m.IsAdmin);

            if (!isCurrentUserAdmin)
                return Json(new { success = false, message = "Only the group admin can remove members." });

            var gm = await _context.GroupMembers
                .FirstOrDefaultAsync(x => x.GroupId == groupId && x.UserId == userId);

            if (gm == null) 
                return Json(new { success = false, message = "Member not found in this group." });


            // যদি সেই ব্যক্তি এখনও admin হয়, তাহলে demote করতে হবে আগে
            if (gm.IsAdmin)
            {
                var adminCount = group.Members.Count(m => m.IsAdmin);
                if (adminCount <= 1)
                    return Json(new { success = false, message = "Cannot remove the last admin. Promote someone else to admin first." });
            }


            _context.GroupMembers.Remove(gm);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Member removed successfully.", userId = userId });
        }

        //===========================
        // GET: /Group/Deliveries
        //===========================
        [HttpGet]
        public async Task<IActionResult> Deliveries()
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null) return Challenge();
            
            var group = await _context.Groups.Include(g =>g.Members)
                .FirstOrDefaultAsync(g =>
                 g.Members.Any(m => m.UserId == admin.Id && m.IsAdmin));
            if (group == null)
            {
                TempData["Error"] = "You are not an admin of any group.";
                return RedirectToAction("Index");
            }

            // view: Views/Group/Deliveries.cshtml (created below)
            return View();
        }

        // GET: /Group/GetDeliveryList?date=2026-01-23
        [HttpGet]
        public async Task<IActionResult> GetDeliveryList(string date = "")
        {
            var admin = await _userManager.GetUserAsync(User);
            if (admin == null) 
                return Unauthorized();

            var group = await _context.Groups
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g =>
                g.Members.Any(m => m.UserId == admin.Id && m.IsAdmin));

            if (group == null) return Forbid();

            DateTime day;
            if (!DateTime.TryParse(date, out day)) day = DateTime.UtcNow.AddHours(6).Date;

            var members = group.Members.Where(m => m.IsApproved).Select(m => m.User).ToList();

            var meals = await _context.Meals
                        .Where(m => m.Date == day && members.Select(u => u.Id).Contains(m.UserId))
                        .ToListAsync();

            var delivered = await _context.ReceivedMeals
                        .Where(r => r.Date == day && r.GroupId == group.Id)
                        .ToListAsync();

            var list = members.Select(u =>
            {
                var meal = meals.FirstOrDefault(m => m.UserId == u.Id);
                var del = delivered.FirstOrDefault(d => d.UserId == u.Id);
                return new
                {
                    userId = u.Id,
                    userName = u.UserName,
                    fullName = u.FullName,
                    email = u.Email,
                    orderedLunch = meal?.Lunch ?? false,
                    orderedDinner = meal?.Dinner ?? false,
                    deliveredLunch = del?.LunchReceived ?? false,
                    deliveredDinner = del?.DinnerReceived ?? false
                };
            }).OrderBy(x => x.userName);

            return Json(list);
        }
        //============================
        // POST: /Group/MarkDelivered
        //  MarkDelivered - এডমিন মিল কনফার্ম করলে MealHistories এ যাব
        //============================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkDelivered(string userId, bool lunch, bool dinner)
        {
            var admin = await _userManager.GetUserAsync(User);

            if (admin == null) 
                return Json(new { success = false, message = "Unauthorized" });

            var group = await _context.Groups
            .Include(g => g.Members)
            .FirstOrDefaultAsync(g =>
                g.Members.Any(m => m.UserId == admin.Id && m.IsAdmin));


            if (group == null) 
                return Json(new { success = false, message = "No group found." });

            var today = DateTime.UtcNow.AddHours(6).Date;

            //  Meals টেবিল থেকে ইউজারের আজকের অর্ডার খুঁজুন
            var meal = await _context.Meals
                .FirstOrDefaultAsync(m => m.UserId == userId && m.Date == today);

            if (meal == null)
                return Json(new { success = false, message = "No meal order found." });


            var isMember = await _context.GroupMembers
                .AnyAsync(m => m.GroupId == group.Id &&
                m.UserId == userId && m.IsApproved );

            if(!isMember)
                return Json(new { success = false, message = "User is not an approved member of the group." });



            // ReceivedMeal সংরক্ষণ করুন

            var rec = await _context.ReceivedMeals
                .FirstOrDefaultAsync(r => r.UserId == userId && r.Date == today && r.GroupId == group.Id);
            if (rec == null)
            {
                rec = new ReceivedMeal
                {
                    UserId = userId,
                    GroupId = group.Id,
                    Date = today,
                    LunchReceived = lunch,
                    DinnerReceived = dinner,
                    DeliveredByAdminId = admin.Id,
                    DeliveredAt = DateTime.UtcNow.AddHours(6)
                };
                _context.ReceivedMeals.Add(rec);
            }
            else
            {
                rec.LunchReceived = rec.LunchReceived || lunch;
                rec.DinnerReceived = rec.DinnerReceived || dinner;
                rec.DeliveredByAdminId = admin.Id;
                rec.DeliveredAt = DateTime.UtcNow.AddHours(6);
            }

            // ✅ সঠিক: শুধু অর্ডার করা এবং কনফার্ম করা মিলই history-তে যাব
            bool shouldRecordLunch = meal.Lunch && lunch;
            bool shouldRecordDinner = meal.Dinner && dinner;    


            if(shouldRecordLunch || shouldRecordDinner)
            {
                var history = await _context.MealHistories
              .FirstOrDefaultAsync(x => x.UserId == userId && x.Date == today);

                if (history == null)
                {
                    history = new MealHistory
                    {
                        UserId = userId,
                        GroupId = group.Id,
                        Date = today,
                        Lunch = shouldRecordLunch,  // ✅ শুধু অর্ডার + কনফার্
                        Dinner = shouldRecordDinner,  // ✅ শুধু অর���ডার + কনফার্
                        Cost = 0m // Meal থেকে cost নেওয়া যাবে যদি প্রয়োজন হয়, এখন 0 ধরে নিচ্ছি
                    };
                    _context.MealHistories.Add(history);
                }
                else
                {
                    history.Lunch = shouldRecordLunch;
                    history.Dinner = shouldRecordDinner;
                }
            }


 

            try
            {
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Meal confirmed & recorded." });
            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Failed to mark meal delivered for user {UserId} on {Date}", userId, today);
                return Json(new { success = false, message = "Failed to confirm meal delivery." });
            }
            
       
        }

        //==================
        //LeaveGroup (for members)
        //==================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LeaveGroup()
        {
            var user = await _userManager.GetUserAsync(User);

            if(user == null)
                return Json(new { success = false, message = "Unauthorized" });

            var member = await _context.GroupMembers.Include(m => m.Group)
                .FirstOrDefaultAsync(m => m.UserId == user.Id && m.IsApproved);

            if (member == null)
            
                return Json(new { success = false, message = "you are not in any group" });



            // ✅ FIX: IsAdmin দিয়ে চেক করুন
            if (member.IsAdmin)
            {
                var adminCount = await _context.GroupMembers
                    .CountAsync(m => m.GroupId == member.GroupId && m.IsAdmin);

                if (adminCount <= 1)
                    return Json(new { success = false, message = "Admin cannot leave the group. Please promote someone else to admin first or delete the group." });
            }


            _context.GroupMembers.Remove(member);
            await _context.SaveChangesAsync();
            return Json(new 
            {
                success = true,
                RedirectUrl = Url.Action("Create", "Group"),

            });


        }


        //=====================
        // MakeAdminAjax - বর্তমান admin অন্যকে admin বানাতে পারবে (একসাথে multiple admins)
        //=====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MakeAdminAjax(Guid groupId, string userId)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Json(new { success = false, message = "Unauthorized" });


            // মেম্বারকে অ্যাডমিন করার সময় রোলও আপডেট করুন
            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                await _userManager.AddToRoleAsync(user, "Admin"); // তাকে রোল লিস্টে অ্যাডমিন হিসেবে যোগ করা
            }

            var group = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null)
                return Json(new { success = false, message = "Group not found" });

            // ✅ CHANGED: এখন শুধু বর্তমান user এর GroupMember এ IsAdmin = true কিনা চেক করব
            var currentUserMember = group.Members.FirstOrDefault(m => m.UserId == currentUser.Id && m.IsAdmin);

            if (currentUserMember == null)
                return Json(new { success = false, message = "Only group admins can make other members admin." });

            // Target user এর GroupMember খুঁজুন
            var targetMember = group.Members.FirstOrDefault(m => m.UserId == userId);

            if (targetMember == null)
                return Json(new { success = false, message = "User is not a member of this group." });

            // যদি ইতিমধ্যে admin হয় তাহলে error দেখান
            if (targetMember.IsAdmin)
                return Json(new { success = false, message = "User is already an admin of this group." });

            // ✅ CHANGED: IsAdmin = true সেট করুন (Group.AdminId পরিবর্তন করবেন না)
            targetMember.IsAdmin = true;
            _context.GroupMembers.Update(targetMember);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "User is now a group admin." });
        }


        //===================
        // DemoteAdminAjax - Admin কাউকে demote করতে পারবে (কিন্তু অন্তত একজন admin থাকতে হবে)
        //===================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DemoteAdminAjax(Guid groupId, string userId)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Json(new { success = false, message = "Unauthorized" });

            var group = await _context.Groups
                .Include(g => g.Members)
                .FirstOrDefaultAsync(g => g.Id == groupId);

            if (group == null)
                return Json(new { success = false, message = "Group not found" });

            // ✅ Current user admin কিনা চেক করুন
            var currentUserMember = group.Members.FirstOrDefault(m => m.UserId == currentUser.Id && m.IsAdmin);
            if (currentUserMember == null)
                return Json(new { success = false, message = "Only group admins can demote members." });

            // ✅ কমপক্ষে একজন admin থাকতে হবে
            var adminCount = group.Members.Count(m => m.IsAdmin);
            if (adminCount <= 1)
                return Json(new { success = false, message = "At least one admin must remain in the group." });

            // Target member খুঁজুন
            var targetMember = group.Members.FirstOrDefault(m => m.UserId == userId && m.IsAdmin);

            if (targetMember == null)
                return Json(new { success = false, message = "User is not an admin." });

            // Demote করুন
            targetMember.IsAdmin = false;
            _context.GroupMembers.Update(targetMember);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "User is no longer an admin." });
        }



    }
}