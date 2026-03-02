using System;                  
using System.ComponentModel.DataAnnotations;

namespace MealWeb.Setting
{
    public class MealOrderSettings
    {
        [Key]
        public int Id { get; set; }

        public TimeSpan CutOffTime { get; set; }   
    }
}
