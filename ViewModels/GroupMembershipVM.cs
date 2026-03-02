namespace MealWeb.ViewModels
{
    public class GroupMembershipVM
    {
        public Guid GroupId { get; set; }
        public string GroupName { get; set; }
        public bool IsApproved { get; set; }
        public bool IsAdmin { get; set; }
    }
}