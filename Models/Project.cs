using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TaskManagerApp.Models
{
    public class Project
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        [MaxLength(20)]
        public string Color { get; set; } = "#7C3AED";

        [MaxLength(16)]
        public string Icon { get; set; } = "📁";

        public int OwnerUserId { get; set; } = 1;
        public AppUser? OwnerUser { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public List<TaskItem> Tasks { get; set; } = new();
        public List<ProjectNote> Notes { get; set; } = new();

        [NotMapped]
        public string Owner { get; set; } = string.Empty;

        [NotMapped]
        public int TotalTasks { get; set; }

        [NotMapped]
        public int CompletedTasks { get; set; }

        [NotMapped]
        public int Members { get; set; }

        [NotMapped]
        public List<string> TeamMembers { get; set; } = new();
    }

    public class ProjectNote
    {
        [Key]
        public int Id { get; set; }

        public int ProjectId { get; set; }
        public Project? Project { get; set; }

        [Required]
        [MaxLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Content { get; set; } = string.Empty;

        [MaxLength(120)]
        public string Author { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(50)]
        public string Category { get; set; } = "General";
    }
}
