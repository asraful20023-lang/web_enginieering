using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations.Schema;

namespace MealWeb.Models
{
    public class ApplicationUser : IdentityUser
    {
      
        public string FullName { get; set; }

        public ICollection<GroupMember> GroupMembers { get; set; } = new List<GroupMember>();

        public bool IsApproved { get; set; } = false;

    }
}
