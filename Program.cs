using MealWeb.Controllers;
using MealWeb.Data;
using MealWeb.Hubs;
using MealWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Rotativa.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

//var connection = builder.Configuration.GetConnectionString("DefaultConnection");
//builder.Services.AddDbContext<ApplicationDbContext>(options =>
//    options.UseSqlServer(connection)
//        .EnableSensitiveDataLogging()  // ✅ For debugging
//        .LogTo(Console.WriteLine));

// Services
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<GroupApprovalFilter>();

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));



builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.Cookie.SameSite = SameSiteMode.Lax; // dev friendly
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // or None for http (not recommended)
});

//builder.Services.AddScoped<GroupApprovalFilter>();

builder.Services.AddSignalR();

var app = builder.Build();

//  ROLE + ADMIN SEED (FIXED)
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    //string[] roles = { "Admin", "User" };
    string[] roles = { "Admin", "User", "GroupAdmin" };


    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }

    // Admin seed
    var adminEmail = "admin@meal.com";
    var adminUser = await userManager.FindByEmailAsync(adminEmail);

    if (adminUser == null)
    {
        adminUser = new ApplicationUser
        {
            UserName = "admin",
            Email = adminEmail,
            FullName = "System Administrator",
            EmailConfirmed = true
        };

        await userManager.CreateAsync(adminUser, "Admin@123");
        await userManager.AddToRoleAsync(adminUser, "Admin");
      

    }
}
//app.UseRotativa();// for PDF generation

// Middleware
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

//app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication(); //  প্রথম ধাপ: Authentication (ব্যবহারকারী কে তা শনাক্ত করা)
app.UseAuthorization(); //  দ্বিতীয় ধাপ: Authorization (ব্যবহারকারীর অধিকার যাচাই করা)


app.MapControllerRoute(
    name: "default",
    //pattern: "{controller=Dashboard}/{action=Index}/{id?}");

pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapHub<MealsHub>("/mealsHub");
app.MapHub<ApprovalHub>("/approvalHub");

app.Run();
