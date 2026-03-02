namespace MealWeb.ViewModels
{
    public class AdminAdvancedVM
    {
        // admin info
        public string AdminName { get; set; }

        // summary
        public int TotalUsers { get; set; } = 0;
        public int TodayTotalMeals { get; set; }
        public int TodayLunch { get; set; }
        public int TodayDinner { get; set; }

        // cutoffs visible to all
        public string CutOffTime { get; set; } // e.g. "11:00"

        // per-day detail (today)
        public List<DailyMealRowVM> TodayDetails { get; set; }

        // monthly summaries (for chart/table)
        public List<UserMonthlySummaryVM> MonthlySummaries { get; set; }

        // users listing (for DataTables server-side will fill)
        public List<AdminUserVM> Users { get; set; }
    }
}
