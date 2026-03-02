using MealWeb.Controllers;
using MealWeb.Models;

namespace MealWeb.ViewModels
{
    public class DashboardVM
    {
        // ================= USER =================
        public string UserId { get; set; }
        public string UserName { get; set; }
        public ApplicationUser User { get; set; }

        // ================= ROLE =================
        public bool IsAdmin { get; set; }

        //=================Admin id=================
        public string AdminId { get; set; }



        // ================= GROUP =================
        public Guid? GroupId { get; set; }
        public string GroupName { get; set; } = "No Group";
        public Group Group { get; set; }

        // ================= MEMBERS =================
        public int TotalMembers { get; set; }
        public List<MemberMealVM> TodayMembers { get; set; } = new();

        // ================= TODAY (USER) =================
        public int TodayLunch { get; set; }
        public int TodayDinner { get; set; }
        public int TotalMeals { get; set; } // user total (not today's automatically set elsewhere)
        public int TodayTotalMeal => TodayLunch + TodayDinner;

      

        // ================= TODAY (GROUP / ADMIN) =================
        public int TodayTotalLunch { get; set; }
        public int TodayTotalDinner { get; set; }
        public int TodayGroupTotal => TodayTotalLunch + TodayTotalDinner;

        // ================= MEAL STATUS =================
        public bool IsMealTimeClosed { get; set; }
        public string CutOffTime { get; set; } = "11:00";

        public string LunchCutOff { get; set; }
        public string DinnerCutOff { get; set; }
        // ================= COST =================
        public decimal TotalExpense { get; set; }
    }
}