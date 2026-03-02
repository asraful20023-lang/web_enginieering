namespace MealWeb.ViewModels
{
    public class UserMonthlyReportVM
    {
        public int Year { get; set; }
        public int Month { get; set; }

        public int TotalLunch { get; set; }
        public int TotalDinner { get; set; }

        public int TotalMeals => TotalLunch + TotalDinner;

        public decimal TotalCost { get; set; }
    }

}
