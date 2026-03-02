using System.ComponentModel.DataAnnotations;

namespace MealWeb.ViewModels
{
    public class CreateGroupVM
    {
        [Required]
        [Display(Name = "Group Name")]
        [StringLength(100)]
        public string GroupName { get; set; }
    }
}
