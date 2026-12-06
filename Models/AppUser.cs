using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskManagerApp.Models
{
    public enum UserRole
    {
        Admin,
        ProjectManager,
        Developer,
        Designer,
        Viewer
    }

    public class AppUser
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(120)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [MaxLength(60)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MaxLength(200)]
        public string Password { get; set; } = string.Empty;

        public UserRole Role { get; set; }

        [MaxLength(5)]
        public string AvatarInitials { get; set; } = string.Empty;

        [MaxLength(20)]
        public string AvatarColor { get; set; } = "#7C3AED";

        public int DepartmentId { get; set; } = 1;
        public Department? DepartmentEntity { get; set; }

        public DateTime JoinedDate { get; set; } = DateTime.UtcNow;
        public bool IsOnline { get; set; }

        [NotMapped]
        public string Department { get; set; } = string.Empty;

        [NotMapped]
        public int TasksCompleted { get; set; }

        [NotMapped]
        public int TasksInProgress { get; set; }
    }
}
