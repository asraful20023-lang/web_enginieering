namespace MealWeb.Models
{
    public static class BdTime
    {
        public static DateTime Now => DateTime.UtcNow.AddHours(6);
        public static DateTime Today => Now.Date;
    }

}
