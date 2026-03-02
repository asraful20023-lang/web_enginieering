namespace MealWeb.Models
{
    public class MealConfirmUserVM
    {
        public string UserId { get; set; }
        public string UserName { get; set; }
        public bool Lunch { get; set; }
        public bool Dinner { get; set; }
        public bool IsConfirmed { get; set; }
    }
}
