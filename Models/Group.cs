using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace MealWeb.Models
{
    public class Group
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        public string GroupName { get; set; }

        [Required]
        public string AdminId { get; set; } 

        public ApplicationUser Admin { get; set; }

        public  ICollection<GroupMember> Members { get; set; } =new List<GroupMember>();

        public TimeSpan CutOffTime { get; set; } = new TimeSpan(11, 0, 0);
    }
}
