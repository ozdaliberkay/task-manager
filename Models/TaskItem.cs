using System.ComponentModel.DataAnnotations;

namespace TaskManagerApp.Models
{
    public enum TaskStatus
    {
        Todo,
        InProgress,
        Review,
        Done
    }

    public enum TaskPriority
    {
        Low,
        Medium,
        High,
        Urgent
    }

    public class TaskItem
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Görev başlığı zorunludur.")]
        [Display(Name = "Görev Başlığı")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "Açıklama")]
        public string Description { get; set; } = string.Empty;

        [Display(Name = "Atanan Kişi")]
        public string Assignee { get; set; } = string.Empty;

        public string AssigneeAvatar { get; set; } = string.Empty;

        [Display(Name = "Atanan Kişi (ID)")]
        public int AssigneeUserId { get; set; }

        [Display(Name = "Durum")]
        public TaskStatus Status { get; set; }

        [Display(Name = "Öncelik")]
        public TaskPriority Priority { get; set; }

        [Range(0, 100)]
        [Display(Name = "İlerleme (%)")]
        public int Progress { get; set; } // 0-100

        [Display(Name = "Bitiş Tarihi")]
        public DateTime DueDate { get; set; }

        public DateTime CreatedAt { get; set; }

        [Required]
        [Display(Name = "Proje")]
        public int ProjectId { get; set; }

        public string ProjectName { get; set; } = string.Empty;

        [Display(Name = "Etiketler")]
        public string Tags { get; set; } = string.Empty;

        [Display(Name = "Tahmini Süre (sa)")]
        public int EstimatedHours { get; set; }

        [Display(Name = "Harcanan Süre (sa)")]
        public int LoggedHours { get; set; }

        public List<TaskNote> Notes { get; set; } = new();
    }

    public class TaskNote
    {
        public int Id { get; set; }
        public string Author { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    // Görev durum değiştirme için ViewModel
    public class UpdateStatusViewModel
    {
        public int TaskId { get; set; }
        public TaskStatus NewStatus { get; set; }
    }

    // Atama için ViewModel
    public class AssignTaskViewModel
    {
        public int TaskId { get; set; }
        public int UserId { get; set; }
    }

    // Not ekleme için ViewModel
    public class AddNoteViewModel
    {
        [Required(ErrorMessage = "Not içeriği boş olamaz.")]
        public int TaskId { get; set; }

        [Required(ErrorMessage = "Not içeriği zorunludur.")]
        [MinLength(3, ErrorMessage = "Not en az 3 karakter olmalıdır.")]
        public string Content { get; set; } = string.Empty;
    }
}
