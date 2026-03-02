using System.Collections.Generic;

namespace MealWeb.ViewModels
{
    public class ProfilePageVM
    {
        public ProfileVM Profile { get; set; } = new ProfileVM();
        public ChangePasswordVM ChangePassword { get; set; } = new ChangePasswordVM();

        // New: roles and group memberships for display
        public List<string> Roles { get; set; } = new List<string>();
        public List<GroupMembershipVM> Groups { get; set; } = new List<GroupMembershipVM>();
    }
}