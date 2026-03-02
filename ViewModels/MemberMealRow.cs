namespace MealWeb.ViewModels
{
    /// <summary>
    /// Represents a single member's daily meal breakdown for a month
    /// </summary>
    public class MemberMealRow
    {
        public string UserId { get; set; }
        public string MemberName { get; set; }
        public string Email { get; set; }

        /// <summary>
        /// Dictionary: Day (1-31) -> Meal count (0, 1=lunch/dinner, 2=both)
        /// </summary>
        public Dictionary<int, int> DailyMeals { get; set; } = new();

        /// <summary>
        /// Total lunch count for the month
        /// </summary>
        public int LunchTotal { get; set; }

        /// <summary>
        /// Total dinner count for the month
        /// </summary>
        public int DinnerTotal { get; set; }

        /// <summary>
        /// Total meals (Lunch + Dinner)
        /// </summary>
        public int Total => LunchTotal + DinnerTotal;

        /// <summary>
        /// Total cost for the month
        /// </summary>
        public decimal TotalCost { get; set; }
    }
}