namespace MealWeb.ViewModels
{
    public class UserMonthlySummaryVM
    {
        public string UserId { get; set; }
        public string UserName { get; set; }
        public int LunchCount { get; set; }
        public int DinnerCount { get; set; }
        public int TotalMeals => LunchCount + DinnerCount;

    }
}
