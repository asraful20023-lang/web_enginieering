using MealWeb.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MealWeb.Controllers
{
    public class GroupApprovalFilter : IAsyncActionFilter
    {
        private readonly UserManager<ApplicationUser> _userManager;

        public GroupApprovalFilter(UserManager<ApplicationUser> userManager)
        {
            _userManager = userManager;
        }

        public async Task OnActionExecutionAsync(
            ActionExecutingContext context,
            ActionExecutionDelegate next)
        {
            if (!context.HttpContext.User.Identity.IsAuthenticated)
            {
                await next();
                return;
            }

            var user = await _userManager.GetUserAsync(context.HttpContext.User);

            await next();
        }
    }
}
