using Microsoft.EntityFrameworkCore;
using System;
using System.ComponentModel.DataAnnotations;

namespace MealWeb.Models
{
    [Index(nameof(UserId), nameof(Date), IsUnique = true)]
    public class MealHistory
    {
        public int Id { get; set; }

        public string UserId { get; set; }
        public ApplicationUser User { get; set; }

        public Guid GroupId { get; set; }
        public Group Group { get; set; }

        public DateTime Date { get; set; }

        public bool Lunch { get; set; }
        public bool Dinner { get; set; }

        public decimal Cost { get; set; }
    }

}
