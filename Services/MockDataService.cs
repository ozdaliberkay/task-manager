using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Services
{
    /// <summary>
    /// Uygulama boyunca tek bir statik veri deposu kullanır.
    /// Gerçek projede veritabanı kullanılır; burada in-memory mock data yeterlidir.
    /// </summary>
    public static class MockDataService
    {
        // Statik, kalıcı koleksiyonlar (uygulama yeniden başlatılana kadar veriler korunur)
        private static readonly List<AppUser> _users = InitUsers();
        private static readonly List<Project> _projects = InitProjects();
        private static readonly List<TaskItem> _tasks = InitTasks();
        private static int _taskNextId = 9;
        private static int _noteNextId = 10;

        // ===================== USERS =====================
        public static List<AppUser> GetUsers() => _users;

        public static AppUser? GetUserById(int id) => _users.FirstOrDefault(u => u.Id == id);

        public static AppUser? Authenticate(string username, string password) =>
            _users.FirstOrDefault(u =>
                u.Username.Equals(username, StringComparison.OrdinalIgnoreCase) &&
                u.Password == password);

        // ===================== PROJECTS =====================
        public static List<Project> GetProjects() => _projects;

        public static Project? GetProjectById(int id) => _projects.FirstOrDefault(p => p.Id == id);

        // ===================== TASKS =====================
        public static List<TaskItem> GetTasks() => _tasks;

        public static TaskItem? GetTaskById(int id) => _tasks.FirstOrDefault(t => t.Id == id);

        public static TaskItem CreateTask(TaskItem task)
        {
            task.Id = _taskNextId++;
            task.CreatedAt = DateTime.Now;
            _tasks.Add(task);

            // Proje istatistiklerini güncelle
            var project = _projects.FirstOrDefault(p => p.Id == task.ProjectId);
            if (project != null) project.TotalTasks++;

            return task;
        }

        public static bool UpdateTaskStatus(int taskId, TaskStatus newStatus, string updatedBy)
        {
            var task = GetTaskById(taskId);
            if (task == null) return false;

            var oldStatus = task.Status;
            task.Status = newStatus;

            if (newStatus == TaskStatus.Done) task.Progress = 100;

            // Proje istatistiklerini güncelle
            var project = _projects.FirstOrDefault(p => p.Id == task.ProjectId);
            if (project != null)
            {
                if (newStatus == TaskStatus.Done && oldStatus != TaskStatus.Done)
                    project.CompletedTasks++;
                else if (oldStatus == TaskStatus.Done && newStatus != TaskStatus.Done)
                    project.CompletedTasks = Math.Max(0, project.CompletedTasks - 1);
            }

            // Otomatik not ekle
            task.Notes.Add(new TaskNote
            {
                Id = _noteNextId++,
                Author = updatedBy,
                Content = $"Durum güncellendi: {oldStatus} → {newStatus}",
                CreatedAt = DateTime.Now
            });

            return true;
        }

        public static bool AssignTask(int taskId, int userId, string assignedBy)
        {
            var task = GetTaskById(taskId);
            var user = GetUserById(userId);
            if (task == null || user == null) return false;

            task.Assignee = user.FullName;
            task.AssigneeAvatar = user.AvatarInitials;
            task.AssigneeUserId = userId;

            task.Notes.Add(new TaskNote
            {
                Id = _noteNextId++,
                Author = assignedBy,
                Content = $"Görev {user.FullName} adlı kişiye atandı.",
                CreatedAt = DateTime.Now
            });

            return true;
        }

        public static bool AddNote(int taskId, string content, string author)
        {
            var task = GetTaskById(taskId);
            if (task == null || string.IsNullOrWhiteSpace(content)) return false;

            task.Notes.Add(new TaskNote
            {
                Id = _noteNextId++,
                Author = author,
                Content = content.Trim(),
                CreatedAt = DateTime.Now
            });

            return true;
        }

        // ===================== SEED DATA =====================
        private static List<AppUser> InitUsers() => new()
        {
            new AppUser { Id = 1, FullName = "Berkay Özdalı", Username = "berkay", Email = "berkay@taskmanager.io", Password = "admin123", Role = UserRole.Admin,          AvatarInitials = "BÖ", AvatarColor = "#7C3AED", Department = "Engineering", JoinedDate = new DateTime(2024, 1, 10), TasksCompleted = 42, TasksInProgress = 3, IsOnline = true  },
            new AppUser { Id = 2, FullName = "Ayşe Kara",    Username = "ayse",   Email = "ayse@taskmanager.io",   Password = "user123",  Role = UserRole.ProjectManager, AvatarInitials = "AK", AvatarColor = "#EC4899", Department = "Product",     JoinedDate = new DateTime(2024, 2, 15), TasksCompleted = 28, TasksInProgress = 5, IsOnline = true  },
            new AppUser { Id = 3, FullName = "Can Demir",    Username = "can",    Email = "can@taskmanager.io",    Password = "user123",  Role = UserRole.Developer,      AvatarInitials = "CD", AvatarColor = "#06B6D4", Department = "Engineering", JoinedDate = new DateTime(2024, 3, 20), TasksCompleted = 19, TasksInProgress = 2, IsOnline = false },
            new AppUser { Id = 4, FullName = "Zeynep Arslan",Username = "zeynep", Email = "zeynep@taskmanager.io", Password = "user123",  Role = UserRole.Designer,       AvatarInitials = "ZA", AvatarColor = "#F59E0B", Department = "Design",      JoinedDate = new DateTime(2024, 4,  5), TasksCompleted = 31, TasksInProgress = 4, IsOnline = true  },
        };

        private static List<Project> InitProjects() => new()
        {
            new Project
            {
                Id = 1, Name = "TaskManager UI Redesign", Description = "Tam kapsamlı UI/UX yenileme projesi", Color = "#7C3AED", Icon = "🎨",
                Owner = "Berkay Özdalı", StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2026, 12, 31),
                TotalTasks = 5, CompletedTasks = 2, Members = 4,
                TeamMembers = new List<string> { "BÖ", "AK", "CD", "ZA" },
                Notes = new List<ProjectNote>
                {
                    new ProjectNote { Id = 1, Title = "Tasarım Kararları",  Content = "Dark mode öncelikli olacak. Accent rengi #7C3AED olarak belirlendi.",        Author = "Berkay Özdalı", CreatedAt = new DateTime(2026, 9,  5), Category = "Design"    },
                    new ProjectNote { Id = 2, Title = "Sprint 1 Notları",   Content = "Login sayfası, sidebar ve dashboard tamamlandı.",                            Author = "Ayşe Kara",    CreatedAt = new DateTime(2026, 9, 20), Category = "Sprint"    },
                    new ProjectNote { Id = 3, Title = "Teknik Borçlar",     Content = "API entegrasyonu sonraki sprintte yapılacak. Mock data şimdilik yeterli.", Author = "Can Demir",    CreatedAt = new DateTime(2026, 10, 1), Category = "Technical" },
                }
            },
            new Project
            {
                Id = 2, Name = "E-Commerce Backend", Description = "Yüksek performanslı backend servisleri", Color = "#06B6D4", Icon = "⚡",
                Owner = "Can Demir", StartDate = new DateTime(2026, 8, 15), EndDate = new DateTime(2027, 2, 28),
                TotalTasks = 3, CompletedTasks = 1, Members = 3,
                TeamMembers = new List<string> { "CD", "BÖ", "AK" },
                Notes = new List<ProjectNote>
                {
                    new ProjectNote { Id = 4, Title = "Mimari Karar", Content = ".NET 10 ve PostgreSQL kullanılacak. Redis cache entegrasyonu planlandı.", Author = "Can Demir", CreatedAt = new DateTime(2026, 8, 20), Category = "Technical" },
                }
            },
            new Project
            {
                Id = 3, Name = "Mobile App v2", Description = "iOS ve Android için yeni sürüm", Color = "#F59E0B", Icon = "📱",
                Owner = "Zeynep Arslan", StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2027, 3, 31),
                TotalTasks = 0, CompletedTasks = 0, Members = 3,
                TeamMembers = new List<string> { "ZA", "BÖ", "AK" },
                Notes = new List<ProjectNote>()
            },
        };

        private static List<TaskItem> InitTasks() => new()
        {
            new TaskItem { Id = 1, Title = "Login sayfası tasarımı",    Description = "Kullanıcı dostu, modern ve şık bir giriş ekranı tasarla.",        Assignee = "Zeynep Arslan", AssigneeAvatar = "ZA", AssigneeUserId = 4, Status = TaskStatus.Done,       Priority = TaskPriority.High,   Progress = 100, DueDate = new DateTime(2026, 10,  5), CreatedAt = new DateTime(2026, 9, 10), ProjectId = 1, ProjectName = "TaskManager UI Redesign", Tags = "Design,UI",             EstimatedHours =  8, LoggedHours =  7, Notes = new List<TaskNote> { new TaskNote { Id = 1, Author = "Zeynep Arslan", Content = "Figma prototype hazır, onay bekleniyor.", CreatedAt = new DateTime(2026, 9, 12) } } },
            new TaskItem { Id = 2, Title = "Dashboard bileşenleri",      Description = "İstatistik kartları, grafik alanları ve proje özet widget'larını oluştur.", Assignee = "Can Demir",    AssigneeAvatar = "CD", AssigneeUserId = 3, Status = TaskStatus.InProgress, Priority = TaskPriority.High,   Progress =  65, DueDate = new DateTime(2026, 10, 20), CreatedAt = new DateTime(2026, 9, 15), ProjectId = 1, ProjectName = "TaskManager UI Redesign", Tags = "Frontend,Components",   EstimatedHours = 16, LoggedHours = 10, Notes = new List<TaskNote> { new TaskNote { Id = 2, Author = "Can Demir",    Content = "Sidebar tamamlandı, içerik alanı üzerinde çalışılıyor.",           CreatedAt = new DateTime(2026, 10, 1) } } },
            new TaskItem { Id = 3, Title = "API endpoint'leri yaz",      Description = "Task CRUD, proje yönetim ve kullanıcı yetkilendirme endpoint'leri.",   Assignee = "Berkay Özdalı",AssigneeAvatar = "BÖ", AssigneeUserId = 1, Status = TaskStatus.InProgress, Priority = TaskPriority.Urgent, Progress =  50, DueDate = new DateTime(2026, 10, 25), CreatedAt = new DateTime(2026, 9, 20), ProjectId = 2, ProjectName = "E-Commerce Backend",      Tags = "Backend,API",           EstimatedHours = 24, LoggedHours = 12, Notes = new List<TaskNote> { new TaskNote { Id = 3, Author = "Berkay Özdalı",Content = "Auth ve Task endpoint'leri tamam, Project endpoint'leri yazılıyor.", CreatedAt = new DateTime(2026, 10, 5) } } },
            new TaskItem { Id = 4, Title = "Responsive test & QA",       Description = "Tüm ekran boyutlarında (320px - 4K) responsive testler yap.",           Assignee = "Ayşe Kara",    AssigneeAvatar = "AK", AssigneeUserId = 2, Status = TaskStatus.Review,     Priority = TaskPriority.Medium, Progress =  80, DueDate = new DateTime(2026, 10, 15), CreatedAt = new DateTime(2026, 9, 25), ProjectId = 1, ProjectName = "TaskManager UI Redesign", Tags = "QA,Testing",            EstimatedHours = 12, LoggedHours =  9, Notes = new List<TaskNote>() },
            new TaskItem { Id = 5, Title = "Veritabanı şeması tasarımı", Description = "PostgreSQL için normalize edilmiş veritabanı şeması ve migration'lar.", Assignee = "Can Demir",    AssigneeAvatar = "CD", AssigneeUserId = 3, Status = TaskStatus.Done,       Priority = TaskPriority.High,   Progress = 100, DueDate = new DateTime(2026,  9, 30), CreatedAt = new DateTime(2026, 9,  1), ProjectId = 2, ProjectName = "E-Commerce Backend",      Tags = "Database,Backend",      EstimatedHours = 10, LoggedHours = 11, Notes = new List<TaskNote>() },
            new TaskItem { Id = 6, Title = "Mobile wireframes",          Description = "iOS ve Android için temel ekran wireframe'leri hazırla.",              Assignee = "Zeynep Arslan", AssigneeAvatar = "ZA", AssigneeUserId = 4, Status = TaskStatus.InProgress, Priority = TaskPriority.Medium, Progress =  35, DueDate = new DateTime(2026, 11, 10), CreatedAt = new DateTime(2026, 10, 2), ProjectId = 3, ProjectName = "Mobile App v2",           Tags = "Design,Mobile",         EstimatedHours = 20, LoggedHours =  7, Notes = new List<TaskNote>() },
            new TaskItem { Id = 7, Title = "Performans optimizasyonu",   Description = "Sayfa yükleme sürelerini azalt, lazy loading ve caching uygula.",      Assignee = "Berkay Özdalı",AssigneeAvatar = "BÖ", AssigneeUserId = 1, Status = TaskStatus.Todo,       Priority = TaskPriority.Low,    Progress =   0, DueDate = new DateTime(2026, 11, 30), CreatedAt = new DateTime(2026, 10, 8), ProjectId = 1, ProjectName = "TaskManager UI Redesign", Tags = "Performance,Frontend",  EstimatedHours =  8, LoggedHours =  0, Notes = new List<TaskNote>() },
            new TaskItem { Id = 8, Title = "Kullanıcı bildirim sistemi", Description = "E-posta ve uygulama içi bildirimler için altyapı kur.",                Assignee = "Ayşe Kara",    AssigneeAvatar = "AK", AssigneeUserId = 2, Status = TaskStatus.Todo,       Priority = TaskPriority.Medium, Progress =   0, DueDate = new DateTime(2026, 11, 15), CreatedAt = new DateTime(2026, 10, 8), ProjectId = 2, ProjectName = "E-Commerce Backend",      Tags = "Backend,Notifications", EstimatedHours = 14, LoggedHours =  0, Notes = new List<TaskNote>() },
        };
    }
}
