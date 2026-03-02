using System.ComponentModel.DataAnnotations;

namespace MealWeb.ViewModels
{
    public class LoginVM
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; }    //public setter


        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; }


        public bool RememberMe { get; set; }   //recommended for login forms
     
    }
}
