namespace MealWeb.ViewModels
{
    public class MonthlyMealReportVM
    {
        public string UserId { get; set; }
        public string UserName { get; set; }

        public int Year { get; set; }
        public int Month { get; set; }

        /// Selected month (1-12)
        public int SelectedMonth { get; set; }

        /// <summary>
        /// Month name (e.g., "January")
        /// </summary>
        public string SelectedMonthName { get; set; }

        /// <summary>
        /// Selected year (e.g., 2026)
        /// </summary>
        public int SelectedYear { get; set; }

        public List<MealSummaryVM> MealSummaries { get; set; } = new List<MealSummaryVM>();
        /// <summary>
        /// Total days in selected month (28-31)
        /// </summary>
        public int DaysInMonth { get; set; }

        /// <summary>
        /// List of members with their daily meal breakdown
        /// </summary>
        public List<MemberMealRow> Members { get; set; } = new();

        public int OverallTotal { get; set; }

        /// <summary>
        /// Group ID (for reference)
        /// </summary>
        public Guid GroupId { get; set; }

        /// <summary>
        /// Group name (for display)
        /// </summary>
        public string GroupName { get; set; }

        // <summary>
        // Overall lunch count
        // </summary>
        public int TotalLunchCount { get; set; }

        /// <summary>
        /// Overall dinner count
        /// </summary>
        public int TotalDinnerCount { get; set; }

        // <summary>
        // Available year range for filter (e.g., 2020-2035)
        //</summary>
        public int MinYear { get; set; } = 2020;
        public int MaxYear { get; set; } = 2035;

        public List<DailyMealRowVM> Days { get; set; }

        public int TotalLunch { get; set; }
        public int TotalDinner { get; set; }
        public int TotalMeals => TotalLunch + TotalDinner;

        public decimal TotalCost { get; set; }

        public bool IsAdminView { get; set; }
    }

}
