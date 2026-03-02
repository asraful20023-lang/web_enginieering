namespace MealWeb.Models
{
    public class MemberMeal
    {
            public string UserId { get; set; }
            public string UserName { get; set; }
            public bool Lunch { get; set; }
            public bool Dinner { get; set; }
            public int TotalMeal => (Lunch ? 1 : 0) + (Dinner ? 1 : 0);
        
    }
}
