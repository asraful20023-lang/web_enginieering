namespace MealWeb.ViewModels
{
    public class DeliveryRowVM
    {
        public string UserId { get; set; }
        public string UserName { get; set; }

        public bool LunchOrdered { get; set; }
        public bool DinnerOrdered { get; set; }

        public bool LunchDelivered { get; set; }
        public bool DinnerDelivered { get; set; }
    }

}
