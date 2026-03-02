using MealWeb.Models;

namespace MealWeb.ViewModels
{
    public class GroupDetailsVM
    {
        public int GroupId { get; set; }
        public string GroupName { get; set; }
        public string AdminName { get; set; }
        public List<ApplicationUser> Members { get; set; }
    }
}
