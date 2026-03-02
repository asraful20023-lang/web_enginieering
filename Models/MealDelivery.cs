namespace MealWeb.Models
{
    public class MealDelivery
    {
        public int Id { get; set; }
        public string UserId { get; set; }
        public DateTime MealDate { get; set; }
        public int MealCount { get; set; }

        public bool IsConfirmed { get; set; } // false = Pending
    }
}
