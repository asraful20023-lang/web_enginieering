namespace MealWeb.Models
{
    public class GroupMember
    {
        public int Id { get; set; }

        public string UserId { get; set; }
        public ApplicationUser User { get; set; }

        public Guid GroupId { get; set; }
        public Group Group { get; set; }

        public bool IsApproved { get; set; } = false;

        public bool IsAdmin { get; set; } 
    }

}
