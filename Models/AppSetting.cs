using System;
using System.ComponentModel.DataAnnotations;

namespace MealWeb.Models
{
    public class AppSetting
    {
        [Key]
        public int Id { get; set; } = 1; // single row
        public TimeSpan CutOffTime { get; set; } = new TimeSpan(11, 0, 0);
    }
}
