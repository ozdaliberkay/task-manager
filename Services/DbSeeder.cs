using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Services
{
    public static class DbSeeder
    {
        public static void Seed(Context c)
        {
            if (c.Departments.Any()) return;

            var departments = new List<Department>
            {
                new() { Name = "Engineering", Description = "Yazılım geliştirme ve altyapı ekibi" },
                new() { Name = "Product",     Description = "Ürün yönetimi ve iş analizi ekibi" },
                new() { Name = "Design",      Description = "UI/UX ve görsel tasarım ekibi" }
            };
            c.Departments.AddRange(departments);
            c.SaveChanges();

            var users = new List<AppUser>
            {
                new() { FullName = "Berkay Özdalı", Username = "berkay", Email = "berkay@taskmanager.io", Password = "admin123", Role = UserRole.Admin,          AvatarInitials = "BÖ", AvatarColor = "#7C3AED", DepartmentId = departments[0].Id, JoinedDate = new DateTime(2024, 1, 10), IsOnline = true },
                new() { FullName = "Ayşe Kara",     Username = "ayse",   Email = "ayse@taskmanager.io",   Password = "user123",  Role = UserRole.ProjectManager, AvatarInitials = "AK", AvatarColor = "#EC4899", DepartmentId = departments[1].Id, JoinedDate = new DateTime(2024, 2, 15), IsOnline = true },
                new() { FullName = "Can Demir",     Username = "can",    Email = "can@taskmanager.io",    Password = "user123",  Role = UserRole.Developer,      AvatarInitials = "CD", AvatarColor = "#06B6D4", DepartmentId = departments[0].Id, JoinedDate = new DateTime(2024, 3, 20), IsOnline = false },
                new() { FullName = "Zeynep Arslan", Username = "zeynep", Email = "zeynep@taskmanager.io", Password = "user123",  Role = UserRole.Designer,       AvatarInitials = "ZA", AvatarColor = "#F59E0B", DepartmentId = departments[2].Id, JoinedDate = new DateTime(2024, 4, 5),  IsOnline = true }
            };
            c.AppUsers.AddRange(users);
            c.SaveChanges();

            var projects = new List<Project>
            {
                new() { Name = "TaskManager UI Redesign", Description = "Tam kapsamlı UI/UX yenileme projesi",   Color = "#7C3AED", Icon = "🎨", OwnerUserId = users[0].Id, StartDate = new DateTime(2026, 9, 1),  EndDate = new DateTime(2026, 12, 31) },
                new() { Name = "E-Commerce Backend",      Description = "Yüksek performanslı backend servisleri", Color = "#06B6D4", Icon = "⚡", OwnerUserId = users[2].Id, StartDate = new DateTime(2026, 8, 15), EndDate = new DateTime(2027, 2, 28) },
                new() { Name = "Mobile App v2",           Description = "iOS ve Android için yeni sürüm",         Color = "#F59E0B", Icon = "📱", OwnerUserId = users[3].Id, StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2027, 3, 31) }
            };
            c.Projects.AddRange(projects);
            c.SaveChanges();

            var tasks = new List<TaskItem>
            {
                new() { Title = "Login sayfası tasarımı",     Description = "Kullanıcı dostu, modern ve şık bir giriş ekranı tasarla.",                   AssigneeUserId = users[3].Id, Status = TaskStatus.Done,       Priority = TaskPriority.High,   Progress = 100, DueDate = new DateTime(2026, 10, 5),  CreatedAt = new DateTime(2026, 9, 10), ProjectId = projects[0].Id, Tags = "Design,UI",             EstimatedHours = 8,  LoggedHours = 7 },
                new() { Title = "Dashboard bileşenleri",      Description = "İstatistik kartları, grafik alanları ve proje özet widget'larını oluştur.", AssigneeUserId = users[2].Id, Status = TaskStatus.InProgress, Priority = TaskPriority.High,   Progress = 65,  DueDate = new DateTime(2026, 10, 20), CreatedAt = new DateTime(2026, 9, 15), ProjectId = projects[0].Id, Tags = "Frontend,Components",   EstimatedHours = 16, LoggedHours = 10 },
                new() { Title = "API endpoint'leri yaz",      Description = "Task CRUD, proje yönetim ve kullanıcı yetkilendirme endpoint'leri.",        AssigneeUserId = users[0].Id, Status = TaskStatus.InProgress, Priority = TaskPriority.Urgent, Progress = 50,  DueDate = new DateTime(2026, 10, 25), CreatedAt = new DateTime(2026, 9, 20), ProjectId = projects[1].Id, Tags = "Backend,API",           EstimatedHours = 24, LoggedHours = 12 },
                new() { Title = "Responsive test & QA",       Description = "Tüm ekran boyutlarında (320px - 4K) responsive testler yap.",                AssigneeUserId = users[1].Id, Status = TaskStatus.Review,     Priority = TaskPriority.Medium, Progress = 80,  DueDate = new DateTime(2026, 10, 15), CreatedAt = new DateTime(2026, 9, 25), ProjectId = projects[0].Id, Tags = "QA,Testing",            EstimatedHours = 12, LoggedHours = 9 },
                new() { Title = "Veritabanı şeması tasarımı", Description = "PostgreSQL için normalize edilmiş veritabanı şeması ve migration'lar.",     AssigneeUserId = users[2].Id, Status = TaskStatus.Done,       Priority = TaskPriority.High,   Progress = 100, DueDate = new DateTime(2026, 9, 30),  CreatedAt = new DateTime(2026, 9, 1),  ProjectId = projects[1].Id, Tags = "Database,Backend",      EstimatedHours = 10, LoggedHours = 11 },
                new() { Title = "Mobile wireframes",          Description = "iOS ve Android için temel ekran wireframe'leri hazırla.",                   AssigneeUserId = users[3].Id, Status = TaskStatus.InProgress, Priority = TaskPriority.Medium, Progress = 35,  DueDate = new DateTime(2026, 11, 10), CreatedAt = new DateTime(2026, 10, 2), ProjectId = projects[2].Id, Tags = "Design,Mobile",         EstimatedHours = 20, LoggedHours = 7 },
                new() { Title = "Performans optimizasyonu",   Description = "Sayfa yükleme sürelerini azalt, lazy loading ve caching uygula.",           AssigneeUserId = users[0].Id, Status = TaskStatus.Todo,       Priority = TaskPriority.Low,    Progress = 0,   DueDate = new DateTime(2026, 11, 30), CreatedAt = new DateTime(2026, 10, 8), ProjectId = projects[0].Id, Tags = "Performance,Frontend",  EstimatedHours = 8,  LoggedHours = 0 },
                new() { Title = "Kullanıcı bildirim sistemi", Description = "E-posta ve uygulama içi bildirimler için altyapı kur.",                      AssigneeUserId = users[1].Id, Status = TaskStatus.Todo,       Priority = TaskPriority.Medium, Progress = 0,   DueDate = new DateTime(2026, 11, 15), CreatedAt = new DateTime(2026, 10, 8), ProjectId = projects[1].Id, Tags = "Backend,Notifications", EstimatedHours = 14, LoggedHours = 0 }
            };
            c.Tasks.AddRange(tasks);
            c.SaveChanges();

            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "System",
                EntityId = 0,
                ActionType = "INSERT",
                ActorName = "Sistem",
                Summary = "EF Core Code First başlangıç verileri oluşturuldu.",
                CreatedAt = DateTime.Now
            });
            c.SaveChanges();
        }
    }
}
