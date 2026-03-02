namespace MealWeb.ViewModels
{
    public class AdminMonthlyReportVM
    {
        public int Year { get; set; }
        public int Month { get; set; }

        public List<AdminUserMealRowVM> Users { get; set; }

        public int GroupTotalMeals { get; set; }
        public decimal GroupTotalCost { get; set; }
    }
}
