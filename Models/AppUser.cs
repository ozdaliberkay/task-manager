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
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public UserRole Role { get; set; }
        public string AvatarInitials { get; set; } = string.Empty;
        public string AvatarColor { get; set; } = "#7C3AED";
        public string Department { get; set; } = string.Empty;
        public DateTime JoinedDate { get; set; }
        public int TasksCompleted { get; set; }
        public int TasksInProgress { get; set; }
        public bool IsOnline { get; set; }
    }
}
