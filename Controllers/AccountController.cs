using MealWeb.Data;
using MealWeb.Models;
using MealWeb.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace MealWeb.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _context;
        private readonly ILogger<AccountController> _logger;
        private readonly IWebHostEnvironment _env;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext context,
            ILogger<AccountController> logger,
            IWebHostEnvironment env)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _logger = logger;
            _env = env;
        }

        // ============================
        //          REGISTER
        // ============================
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Dashboard");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterVM model)
        {
            _logger.LogInformation("Register attempt for email={Email}, username={UserName}", model.Email, model.UserName);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Register modelstate invalid for email={Email}", model.Email);
                return View(model);
            }

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                ModelState.AddModelError("", "Email already exists");
                _logger.LogWarning("Register failed - email already exists: {Email}", model.Email);
                return View(model);
            }

            var user = new ApplicationUser
            {
                FullName = model.FullName,
                UserName = model.UserName,
                Email = model.Email,
                IsApproved = false
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (!result.Succeeded)
            {
                foreach (var err in result.Errors)
                    ModelState.AddModelError("", err.Description);

                _logger.LogWarning("Register failed for email={Email}. Errors: {Errors}",
                    model.Email, string.Join(", ", result.Errors.Select(e => e.Description)));

                return View(model);
            }

            await _userManager.AddToRoleAsync(user, "User");

            // AUTO LOGIN AFTER REGISTER
            await _signInManager.SignInAsync(user, isPersistent: false);
            _logger.LogInformation("User created and signed in: {UserId} ({Email})", user.Id, user.Email);

            // decide where to send the user
            var isAdminOfAnyGroup = await _context.Groups.AnyAsync(g => g.AdminId == user.Id);
            var isApprovedMember = await _context.GroupMembers.AnyAsync(gm => gm.UserId == user.Id && gm.IsApproved);

            if (isAdminOfAnyGroup || isApprovedMember)
            {
                _logger.LogInformation("Redirecting newly registered user {UserId} to Dashboard (has group)", user.Id);
                return RedirectToAction("Index", "Dashboard");
            }

            _logger.LogInformation("Redirecting newly registered user {UserId} to Waiting (no group)", user.Id);
            return RedirectToAction("Index", "Waiting");
        }

        // ============================
        //            LOGIN
        // ============================
        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity.IsAuthenticated)
                return RedirectToAction("Index", "Dashboard");

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginVM model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // normalize input email
            var normalizedEmail = model.Email?.Trim().ToLower();
            var user = await _userManager.Users
                        .Include(u => u.GroupMembers)
                        .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail);

            if (user == null)
            {
                ModelState.AddModelError("", "Invalid login attempt.");
                return View(model);
            }

            // Use SignInManager to verify credentials + handle lockout automatically
            var signInResult = await _signInManager.PasswordSignInAsync(
                user.UserName,               // sign in by username (it's safer/standard)
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true       // enables lockout counting if configured
            );

            if (signInResult.Succeeded)
            {
                // reset access failed count for safety
                await _userManager.ResetAccessFailedCountAsync(user);

                // Decide where to send the user
                var isAdminOfAnyGroup = await _context.Groups.AnyAsync(g => g.AdminId == user.Id);
                var isApprovedMember = await _context.GroupMembers.AnyAsync(gm => gm.UserId == user.Id && gm.IsApproved);

                if (isAdminOfAnyGroup || isApprovedMember)
                    return RedirectToAction("Index", "Dashboard");
                else
                    return RedirectToAction("Index", "Waiting");
            }

            if (signInResult.IsLockedOut)
            {
                ModelState.AddModelError("", "Account locked out due to multiple failed login attempts.");
                return View(model);
            }

            // other failures
            ModelState.AddModelError("", "Invalid login attempt.");
            return View(model);
        }


        //=====================
        //Waiting
        //=====================
        [Authorize]
        public async Task<IActionResult> Waiting()
        {
            var user = await _userManager.Users.Include(u => u.GroupMembers)
          .FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);

            if (user == null)
            {
                _logger.LogWarning("Waiting: authenticated principal but user record not found. PrincipalName={Name}", User.Identity.Name);
                return RedirectToAction("Login");
            }

            // Already in group → redirect
            if (user.GroupMembers.Any(gm => gm.IsApproved))
            {
                _logger.LogInformation("Waiting: user {UserId} is already approved in a group; redirecting to Dashboard", user.Id);
                return RedirectToAction("Index", "Dashboard");
            }

            var vm = new WaitingPageVM
            {
                FullName = user.FullName,
                UserName = user.UserName,
                Email = user.Email
            };

            _logger.LogInformation("Showing Waiting page for user {UserId}", user.Id);
            return View(vm);
        }

        //checkEmail
        [HttpGet]
        public async Task<IActionResult> CheckEmail(string email)
        {
            if (string.IsNullOrEmpty(email))
            {
                return Json(false);
            }
            var user = await _userManager.FindByEmailAsync(email);
            return Json(user == null); //true = available , false = not available
        }

        //checkUsername
        [HttpGet]
        public async Task<IActionResult> CheckUsername(string userName)
        {
            if (string.IsNullOrWhiteSpace(userName))
                return Json(false);

            var user = await _userManager.FindByNameAsync(userName);
            return Json(user == null); //true = available , false = not available
        }

        //============================================
        // ================= LOGOUT =================
        //===========================================


        //[HttpGet]
        //public IActionResult Logout()
        //{
        //    if (!User.Identity.IsAuthenticated)
        //    {
        //        return RedirectToAction("Login");
        //    }

        //    return View(new LogoutVM());
        //}

        //POST: /Account/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            if (!User.Identity.IsAuthenticated)
            {
                return RedirectToAction("Login");
            }

            await _signInManager.SignOutAsync();

            TempData["LogoutSuccess"] = "You have logged out successfully";
            _logger.LogInformation("User logged out");

            return RedirectToAction("Login");
        }

        //public async Task<IActionResult> Logout(LogoutVM model)
        //{
        //    if (!ModelState.IsValid)
        //        return View(model);

        //    var loggedUser = await _userManager.GetUserAsync(User);
        //    if (loggedUser == null)
        //    {
        //        _logger.LogWarning("Logout: no logged-in user found in context");
        //        return RedirectToAction("Login");
        //    }

        //    // email must match logged user
        //    if (loggedUser.Email != model.Email)
        //    {
        //        ModelState.AddModelError("", "Email does not match logged-in account.");
        //        _logger.LogWarning("Logout failed: email mismatch for userId={UserId}", loggedUser.Id);
        //        return View(model);
        //    }

        //    // password check
        //    var passwordValid = await _userManager.CheckPasswordAsync(loggedUser, model.Password);
        //    if (!passwordValid)
        //    {
        //        ModelState.AddModelError("", "Invalid password.");
        //        _logger.LogWarning("Logout failed: invalid password for userId={UserId}", loggedUser.Id);
        //        return View(model);
        //    }

        //    await _signInManager.SignOutAsync();
        //    TempData["LogoutSuccess"] = "You have logged out successfully ";
        //    _logger.LogInformation("User logged out: {UserId}", loggedUser.Id);

        //    return RedirectToAction("Login");
        //}



        // ================= AJAX CHECK =================
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> CheckGroupStatus()
        {
            var user = await _userManager.Users
                .Include(u => u.GroupMembers)
                .FirstOrDefaultAsync(u => u.UserName == User.Identity.Name);

            return Json(new
            {
                approved = user != null && user.GroupMembers.Any(gm => gm.IsApproved)
            });
        }

        // GET: /Account/Profile
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("Profile GET: user not found for principal {Name}", User.Identity.Name);
                return RedirectToAction("Login");
            }

            var vm = new ProfilePageVM
            {
                Profile = new ProfileVM
                {
                    FullName = user.FullName,
                    UserName = user.UserName,
                    Email = user.Email
                }
            };

            // roles
            vm.Roles = (await _userManager.GetRolesAsync(user)).ToList();

            // group memberships (include group to get name and admin)
            var memberships = await _context.GroupMembers
                .Include(gm => gm.Group)
                .Where(gm => gm.UserId == user.Id)
                .ToListAsync();

            vm.Groups = memberships.Select(gm => new GroupMembershipVM
            {
                GroupId = gm.GroupId,
                GroupName = gm.Group != null ? gm.Group.GroupName : "Unknown",
                IsApproved = gm.IsApproved,
                IsAdmin = (gm.Group != null && gm.Group.AdminId == user.Id)
            }).ToList();

            _logger.LogInformation("Profile GET for user {UserId} - roles={RolesCount}, groups={GroupsCount}",
                user.Id, vm.Roles.Count, vm.Groups.Count);

            return View(vm);
        }

        // POST: update profile (FullName)
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfilePageVM model)
        {
            _logger.LogInformation("Profile POST for principal {Name}", User.Identity.Name);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Profile POST modelstate invalid for principal {Name}", User.Identity.Name);

                // repopulate roles/groups for view
                var userForError = await _userManager.GetUserAsync(User);
                if (userForError != null)
                {
                    model.Profile ??= new ProfileVM
                    {
                        FullName = userForError.FullName,
                        UserName = userForError.UserName,
                        Email = userForError.Email
                    };

                    model.Roles = (await _userManager.GetRolesAsync(userForError)).ToList();

                    model.Groups = await _context.GroupMembers
                        .Include(gm => gm.Group)
                        .Where(gm => gm.UserId == userForError.Id)
                        .Select(gm => new GroupMembershipVM
                        {
                            GroupId = gm.GroupId,
                            GroupName = gm.Group.GroupName,
                            IsApproved = gm.IsApproved,
                            IsAdmin = (gm.Group.AdminId == userForError.Id)
                        }).ToListAsync();
                }

                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("Profile POST: user not found for principal {Name}", User.Identity.Name);
                return RedirectToAction("Login");
            }

            user.FullName = model.Profile.FullName ?? user.FullName;

            var res = await _userManager.UpdateAsync(user);
            if (!res.Succeeded)
            {
                foreach (var err in res.Errors)
                    ModelState.AddModelError("", err.Description);

                _logger.LogWarning("Profile update failed for user {UserId}: {Errors}",
                    user.Id, string.Join(", ", res.Errors.Select(e => e.Description)));

                model.Roles = (await _userManager.GetRolesAsync(user)).ToList();

                model.Groups = await _context.GroupMembers
                    .Include(gm => gm.Group)
                    .Where(gm => gm.UserId == user.Id)
                    .Select(gm => new GroupMembershipVM
                    {
                        GroupId = gm.GroupId,
                        GroupName = gm.Group.GroupName,
                        IsApproved = gm.IsApproved,
                        IsAdmin = (gm.Group.AdminId == user.Id)
                    })
                    .ToListAsync();

                return View(model);
            }

            _logger.LogInformation("Profile updated for user {UserId}", user.Id);
            TempData["Success"] = "Profile updated successfully";
            return RedirectToAction("Profile");
        }

        // POST: /Account/ChangePassword
        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ProfilePageVM model)
        {
            _logger.LogInformation("ChangePassword POST for principal {Name}", User.Identity.Name);

            if (!ModelState.IsValid)
            {
                _logger.LogWarning("ChangePassword modelstate invalid for principal {Name}", User.Identity.Name);

                var u = await _userManager.GetUserAsync(User);
                if (u != null)
                {
                    model.Profile = new ProfileVM
                    {
                        FullName = u.FullName,
                        UserName = u.UserName,
                        Email = u.Email
                    };
                    model.Roles = (await _userManager.GetRolesAsync(u)).ToList();
                    model.Groups = await _context.GroupMembers
                        .Include(gm => gm.Group)
                        .Where(gm => gm.UserId == u.Id)
                        .Select(gm => new GroupMembershipVM
                        {
                            GroupId = gm.GroupId,
                            GroupName = gm.Group.GroupName,
                            IsApproved = gm.IsApproved,
                            IsAdmin = (gm.Group.AdminId == u.Id)
                        }).ToListAsync();
                }

                return View("Profile", model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                _logger.LogWarning("ChangePassword: user not found for principal {Name}", User.Identity.Name);
                return RedirectToAction("Login");
            }

            var cp = model.ChangePassword;
            var result = await _userManager.ChangePasswordAsync(user, cp.CurrentPassword, cp.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var err in result.Errors)
                    ModelState.AddModelError("", err.Description);

                _logger.LogWarning("ChangePassword failed for user {UserId}: {Errors}",
                    user.Id, string.Join(", ", result.Errors.Select(e => e.Description)));

                model.Profile = new ProfileVM
                {
                    FullName = user.FullName,
                    UserName = user.UserName,
                    Email = user.Email
                };
                model.Roles = (await _userManager.GetRolesAsync(user)).ToList();
                model.Groups = await _context.GroupMembers
                    .Include(gm => gm.Group)
                    .Where(gm => gm.UserId == user.Id)
                    .Select(gm => new GroupMembershipVM
                    {
                        GroupId = gm.GroupId,
                        GroupName = gm.Group.GroupName,
                        IsApproved = gm.IsApproved,
                        IsAdmin = (gm.Group.AdminId == user.Id)
                    })
                    .ToListAsync();

                return View("Profile", model);
            }

            await _signInManager.RefreshSignInAsync(user);
            _logger.LogInformation("Password changed successfully for user {UserId}", user.Id);

            TempData["Success"] = "Password changed successfully";
            return RedirectToAction("Profile");
        }


    }
}