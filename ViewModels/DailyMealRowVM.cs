namespace MealWeb.ViewModels
{
    public class DailyMealRowVM
    {
        public DateTime Date { get; set; }
        public string UserId { get; set; }
        public string UserName { get; set; }
        public bool Lunch { get; set; }
        public bool Dinner { get; set; }

    
        public bool ConfirmedByAdmin { get; set; }
        public string ConfirmedByAdminId { get; set; }

        public int DayTotal =>
       (Lunch ? 1 : 0) + (Dinner ? 1 : 0);

        public decimal Cost { get; set; }
    }
}
