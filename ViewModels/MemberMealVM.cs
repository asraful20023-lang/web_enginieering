namespace MealWeb.ViewModels
{
    public class MemberMealVM
    {
        public string UserName { get; set; }
        public string Email { get; set; }

        public bool Lunch { get; set; }
        public bool Dinner { get; set; }

        public int TotalMeal => (Lunch ? 1 : 0) + (Dinner ? 1 : 0);

        public string UserId { get; internal set; }
    }
}
