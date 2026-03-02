namespace MealWeb.ViewModels
{
    public class AdminUserMealRowVM
    {
        public string UserName { get; set; }
        public int Lunch { get; set; }
        public int Dinner { get; set; }
        public int TotalMeals => Lunch + Dinner;
        public decimal Cost { get; set; }
    }
}
