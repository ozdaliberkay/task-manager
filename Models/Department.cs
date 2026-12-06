using System.ComponentModel.DataAnnotations;

namespace TaskManagerApp.Models
{
    public class Department
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(250)]
        public string Description { get; set; } = string.Empty;

        public List<AppUser> Users { get; set; } = new();
    }
}
