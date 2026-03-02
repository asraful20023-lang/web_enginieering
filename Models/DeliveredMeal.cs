namespace MealWeb.Models
{
    public class DeliveredMeal
    {
        public int Id { get; set; }
        public string UserId { get; set; }
        public Guid GroupId { get; set; }

        public DateTime Date { get; set; }

        public bool LunchDelivered { get; set; }
        public bool DinnerDelivered { get; set; }

        public string DeliveredByAdminId { get; set; }
        public DateTime DeliveredAt { get; set; }

    }
}
