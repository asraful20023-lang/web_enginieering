using MealWeb.Models;
using System;
using System.Collections.Generic;

namespace MealWeb.ViewModels
{
    public class AdminDashboardVM
    {
        public string AdminName { get; set; }
        public string Email { get; set; }

        public int TotalUsers { get; set; }
        public int TodayTotalMeals { get; set; }
        public int TodayLunchTotal { get; set; }
        public int TodayDinnerTotal { get; set; }
        public int PendingConfirmations { get; set; }

        public List<GroupUserVM> GroupUsers { get; set; }
        public List<MealConfirmUserVM> MealConfirmList { get; set; }
        public List<UserMealHistorySummaryVM> MonthlyMealHistory { get; set; }
    }

}
