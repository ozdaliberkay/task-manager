using System.ComponentModel.DataAnnotations;

namespace TaskManagerApp.Models
{
    public class ActivityLog
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(40)]
        public string EntityType { get; set; } = string.Empty;

        public int EntityId { get; set; }

        [Required]
        [MaxLength(20)]
        public string ActionType { get; set; } = string.Empty;

        [Required]
        [MaxLength(120)]
        public string ActorName { get; set; } = string.Empty;

        [Required]
        public string Summary { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
