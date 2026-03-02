using System.ComponentModel.DataAnnotations;

namespace MealWeb.ViewModels
{
    public class ReAuthLogoutVM
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
