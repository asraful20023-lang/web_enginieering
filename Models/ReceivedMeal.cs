using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MealWeb.Models
{
    public class ReceivedMeal
    {
        public int Id { get; set; }

        public string UserId { get; set; }
        public ApplicationUser User { get; set; }

        public Guid GroupId { get; set; }
        public Group Group { get; set; }

        public DateTime Date { get; set; }

        public bool LunchReceived { get; set; }
        public bool DinnerReceived { get; set; }


        public DateTime? LunchDeliveredAt { get; set; }
        public DateTime? DinnerDeliveredAt { get; set; }

        public string? DeliveredByAdminId { get; set; }

        [ForeignKey(nameof(DeliveredByAdminId))]
        public ApplicationUser? DeliveredByAdmin { get; set; }

        public DateTime? DeliveredAt { get; set; }
    }

}