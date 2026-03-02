using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace MealWeb.Models
{
    public class Meal
    {
        [Key]
        public int Id { get; set; }

        // Which user gave/consumed the meal (nullable if admin confirmed manually)
        [Required]
        public string UserId { get; set; }


        public Guid? GroupId { get; set; }

        [Required]
        public DateTime Date { get; set; }

        // Lunch / Dinner flags (or you can use enum)
        public bool Lunch { get; set; }
        public bool Dinner { get; set; }

        public decimal Cost { get; set; }


        public int Quantity { get; set; }

        [ForeignKey("UserId")]
        public ApplicationUser User { get; set; }

        // who confirmed (admin id) - nullable if user self-logged and auto-confirmed
        public string? ConfirmedByAdminId { get; set; }

        // time when recorded
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
