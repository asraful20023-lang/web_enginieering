using MealWeb.Models;
using System.ComponentModel.DataAnnotations;

namespace MealWeb.Order
{
    public class MealOrder
    {
            public int Id { get; set; }
            public string Name { get; set; }
            [Required]
            public string UserId { get; set; }

            // Navigation (optional)
            public ApplicationUser User { get; set; }

            [Required]
             public DateTime OrderDate { get; set; } = DateTime.UtcNow.Date;

  
            public int Lunch { get; set; } = 0;
            public int Dinner { get; set; } = 0;

    }
}
