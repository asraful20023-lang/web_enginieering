using MealWeb.Data;
using MealWeb.Models;
using MealWeb.Setting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.Tasks;

[Authorize(Roles = "Admin")]
public class SettingsController : Controller
{
    private readonly ApplicationDbContext _db;

    public SettingsController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: /Settings/Edit
    public async Task<IActionResult> Edit()
    {
        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Id == 1);
        if (setting == null)
        {
            setting = new AppSetting { CutOffTime = new TimeSpan(11, 0, 0) };
            _db.AppSettings.Add(setting);
            await _db.SaveChangesAsync();
        }

        return View(setting);
    }

    // POST
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AppSetting model)
    {
        if (!ModelState.IsValid) return View(model);

        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Id == 1);
        if (setting == null)
        {
            _db.AppSettings.Add(model);
        }
        else
        {
            setting.CutOffTime = model.CutOffTime;
            _db.AppSettings.Update(setting);
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = "Cut-off time updated";
        return RedirectToAction(nameof(Edit));
    }
}
