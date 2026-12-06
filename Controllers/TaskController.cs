using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Controllers
{
    public class TaskController : Controller
    {
        Context c = new Context();

        // Yardımcı: session'dan oturum bilgisi al
        private (int? UserId, string? Role, string? FullName) GetSessionUser()
        {
            return (
                HttpContext.Session.GetInt32("UserId"),
                HttpContext.Session.GetString("UserRole"),
                HttpContext.Session.GetString("UserFullName")
            );
        }

        // EF Core ile yüklenen TaskItem'ların View için yardımcı alanlarını doldur
        private static void HydrateTask(TaskItem t)
        {
            t.Assignee = t.AssigneeUser?.FullName ?? "Atanmamış";
            t.AssigneeAvatar = t.AssigneeUser?.AvatarInitials ?? "--";
            t.ProjectName = t.Project?.Name ?? "";
        }

        // GET: /Task/Index
        public IActionResult Index(string? status, string? priority, string? assignee, int? projectId)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var allTasks = c.Tasks
                .Include(t => t.AssigneeUser)
                .Include(t => t.Project)
                .OrderByDescending(t => t.Id)
                .ToList();

            allTasks.ForEach(HydrateTask);

            var tasks = allTasks.AsEnumerable();

            // Filtreleme
            if (!string.IsNullOrEmpty(status) && Enum.TryParse<TaskStatus>(status, out var parsedStatus))
                tasks = tasks.Where(t => t.Status == parsedStatus);

            if (!string.IsNullOrEmpty(priority) && Enum.TryParse<TaskPriority>(priority, out var parsedPriority))
                tasks = tasks.Where(t => t.Priority == parsedPriority);

            if (!string.IsNullOrEmpty(assignee))
                tasks = tasks.Where(t => t.Assignee.Contains(assignee, StringComparison.OrdinalIgnoreCase));

            if (projectId.HasValue)
                tasks = tasks.Where(t => t.ProjectId == projectId.Value);

            ViewData["Title"] = "Görev Listesi";
            ViewBag.Users = c.AppUsers.OrderBy(u => u.Id).ToList();
            ViewBag.Projects = c.Projects.OrderBy(p => p.Id).ToList();
            ViewBag.CurrentStatus = status;
            ViewBag.CurrentPriority = priority;
            ViewBag.CurrentAssignee = assignee;
            ViewBag.CurrentProjectId = projectId;

            // İstatistikler
            ViewBag.TotalCount = allTasks.Count;
            ViewBag.DoneCount = allTasks.Count(t => t.Status == TaskStatus.Done);
            ViewBag.InProgressCount = allTasks.Count(t => t.Status == TaskStatus.InProgress);
            ViewBag.TodoCount = allTasks.Count(t => t.Status == TaskStatus.Todo);
            ViewBag.UserRole = role;

            return View(tasks.ToList());
        }

        // GET: /Task/Details/{id}
        public IActionResult Details(int id)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = c.Tasks
                .Include(t => t.AssigneeUser)
                .Include(t => t.Project)
                .Include(t => t.Notes)
                .FirstOrDefault(t => t.Id == id);

            if (task == null) return NotFound();
            HydrateTask(task);

            var relatedTasks = c.Tasks
                .Include(t => t.AssigneeUser)
                .Where(t => t.ProjectId == task.ProjectId && t.Id != id)
                .Take(3)
                .ToList();
            relatedTasks.ForEach(HydrateTask);

            ViewData["Title"] = task.Title;
            ViewBag.RelatedTasks = relatedTasks;
            ViewBag.AllUsers = c.AppUsers.OrderBy(u => u.Id).ToList();
            ViewBag.UserRole = role;
            ViewBag.CurrentUserId = userId;
            ViewBag.CurrentUserName = fullName;

            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;
            ViewBag.CanAssign = isAdminOrPM;
            ViewBag.CanChangeStatus = isAdminOrPM || isAssignee;
            ViewBag.CanAddNote = true;

            return View(task);
        }

        // GET: /Task/Create — Yeni Görev Formu
        public IActionResult Create()
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");
            if (role != "Admin" && role != "ProjectManager")
            {
                TempData["ErrorMessage"] = "Görev oluşturma yetkiniz bulunmamaktadır.";
                return RedirectToAction("Index");
            }

            ViewData["Title"] = "Yeni Görev";
            ViewBag.Users = c.AppUsers.OrderBy(u => u.Id).ToList();
            ViewBag.Projects = c.Projects.OrderBy(p => p.Id).ToList();
            ViewBag.UserRole = role;
            return View();
        }

        // POST: /Task/Create — Ekleme İşlemi (EF Core Add + SaveChanges)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(TaskItem task)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");
            if (role != "Admin" && role != "ProjectManager")
            {
                TempData["ErrorMessage"] = "Yetki hatası.";
                return RedirectToAction("Index");
            }

            if (task.AssigneeUserId == 0) task.AssigneeUserId = null;
            if (task.DueDate == default) task.DueDate = DateTime.Now.AddDays(7);
            task.CreatedAt = DateTime.Now;
            task.Description ??= string.Empty;
            task.Tags ??= string.Empty;

            c.Tasks.Add(task);
            c.SaveChanges();

            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "Task",
                EntityId = task.Id,
                ActionType = "INSERT",
                ActorName = fullName ?? "Sistem",
                Summary = $"Yeni görev eklendi: {task.Title}",
                CreatedAt = DateTime.Now
            });
            c.SaveChanges();

            TempData["SuccessMessage"] = $"✅ '{task.Title}' görevi veritabanına eklendi!";
            return RedirectToAction("Details", new { id = task.Id });
        }

        // POST: /Task/UpdateStatus — Durum Güncelleme
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateStatus(UpdateStatusViewModel model)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = c.Tasks.Find(model.TaskId);
            if (task == null) return NotFound();

            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;
            if (!isAdminOrPM && !isAssignee)
            {
                TempData["ErrorMessage"] = "Bu görevi güncelleme yetkiniz yok.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            var oldStatus = task.Status;
            task.Status = model.NewStatus;
            if (model.NewStatus == TaskStatus.Done) task.Progress = 100;

            c.TaskNotes.Add(new TaskNote
            {
                TaskId = task.Id,
                Author = fullName ?? "Sistem",
                Content = $"Durum güncellendi: {oldStatus} → {model.NewStatus}",
                CreatedAt = DateTime.Now
            });

            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "Task",
                EntityId = task.Id,
                ActionType = "UPDATE",
                ActorName = fullName ?? "Sistem",
                Summary = $"Görev durumu güncellendi ({task.Title}): {oldStatus} → {model.NewStatus}",
                CreatedAt = DateTime.Now
            });

            c.SaveChanges();
            TempData["SuccessMessage"] = "Görev durumu güncellendi.";
            return RedirectToAction("Details", new { id = model.TaskId });
        }

        // POST: /Task/AssignUser — Kişi Atama
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AssignUser(AssignTaskViewModel model)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            if (role != "Admin" && role != "ProjectManager")
            {
                TempData["ErrorMessage"] = "Kişi atama yetkiniz bulunmamaktadır.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            var task = c.Tasks.Find(model.TaskId);
            var user = c.AppUsers.Find(model.UserId);
            if (task == null || user == null)
            {
                TempData["ErrorMessage"] = "Atama işlemi başarısız.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            task.AssigneeUserId = user.Id;
            c.TaskNotes.Add(new TaskNote
            {
                TaskId = task.Id,
                Author = fullName ?? "Admin",
                Content = $"Görev {user.FullName} adlı kişiye atandı.",
                CreatedAt = DateTime.Now
            });

            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "Task",
                EntityId = task.Id,
                ActionType = "UPDATE",
                ActorName = fullName ?? "Admin",
                Summary = $"Görev ataması güncellendi -> {user.FullName}",
                CreatedAt = DateTime.Now
            });

            c.SaveChanges();
            TempData["SuccessMessage"] = "Görev başarıyla atandı.";
            return RedirectToAction("Details", new { id = model.TaskId });
        }

        // POST: /Task/AddNote — Not Ekleme
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AddNote(AddNoteViewModel model)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "Not içeriği zorunludur.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            c.TaskNotes.Add(new TaskNote
            {
                TaskId = model.TaskId,
                Author = fullName ?? "Kullanıcı",
                Content = model.Content.Trim(),
                CreatedAt = DateTime.Now
            });
            c.SaveChanges();

            TempData["SuccessMessage"] = "Not başarıyla eklendi.";
            return RedirectToAction("Details", new { id = model.TaskId });
        }

        // GET: /Task/Edit/{id} — Görev Güncelleme Formu
        public IActionResult Edit(int id)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = c.Tasks.Find(id);
            if (task == null) return NotFound();

            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;
            if (!isAdminOrPM && !isAssignee)
            {
                TempData["ErrorMessage"] = "Bu görevi düzenleme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Details", new { id });
            }

            ViewData["Title"] = $"Düzenle: {task.Title}";
            ViewBag.Users = c.AppUsers.OrderBy(u => u.Id).ToList();
            ViewBag.Projects = c.Projects.OrderBy(p => p.Id).ToList();
            ViewBag.UserRole = role;
            return View(task);
        }

        // POST: /Task/Edit — Güncelleme İşlemi (EF Core Find + SaveChanges)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(TaskItem updated)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = c.Tasks.Find(updated.Id);
            if (task == null) return NotFound();

            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;
            if (!isAdminOrPM && !isAssignee)
            {
                TempData["ErrorMessage"] = "Bu görevi düzenleme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Details", new { id = updated.Id });
            }

            task.Title = updated.Title;
            task.Description = updated.Description ?? string.Empty;
            task.ProjectId = updated.ProjectId;
            task.AssigneeUserId = updated.AssigneeUserId == 0 ? null : updated.AssigneeUserId;
            task.Status = updated.Status;
            task.Priority = updated.Priority;
            task.Progress = updated.Status == TaskStatus.Done ? 100 : Math.Clamp(updated.Progress, 0, 100);
            task.DueDate = updated.DueDate;
            task.Tags = updated.Tags ?? string.Empty;
            task.EstimatedHours = Math.Max(0, updated.EstimatedHours);
            task.LoggedHours = Math.Max(0, updated.LoggedHours);

            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "Task",
                EntityId = task.Id,
                ActionType = "UPDATE",
                ActorName = fullName ?? "Sistem",
                Summary = $"Görev güncellendi: {task.Title}",
                CreatedAt = DateTime.Now
            });

            c.SaveChanges();
            TempData["SuccessMessage"] = $"✏️ '{task.Title}' görevi veritabanında güncellendi!";
            return RedirectToAction("Details", new { id = task.Id });
        }

        // POST: /Task/Delete/{id} — Silme İşlemi (EF Core Remove + SaveChanges)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Delete(int id)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            if (role != "Admin" && role != "ProjectManager")
            {
                TempData["ErrorMessage"] = "Görev silme yetkiniz bulunmamaktadır.";
                return RedirectToAction("Details", new { id });
            }

            var task = c.Tasks.Find(id);
            if (task == null) return NotFound();

            string deletedTitle = task.Title;
            c.Tasks.Remove(task);
            c.ActivityLogs.Add(new ActivityLog
            {
                EntityType = "Task",
                EntityId = id,
                ActionType = "DELETE",
                ActorName = fullName ?? "Admin",
                Summary = $"Görev silindi: {deletedTitle}",
                CreatedAt = DateTime.Now
            });
            c.SaveChanges();

            TempData["SuccessMessage"] = $"🗑️ '{deletedTitle}' görevi veritabanından silindi!";
            return RedirectToAction("Index");
        }

        // GET: /Task/LiveDb — Canlı Veritabanı İzleme (Sadece Admin)
        public IActionResult LiveDb()
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            if (role != "Admin")
            {
                TempData["ErrorMessage"] = "Canlı veritabanı ekranına sadece Admin erişebilir.";
                return RedirectToAction("Index");
            }

            bool isConnected;
            string dbInfo;
            List<TaskItem> tasks = new();
            List<ActivityLog> logs = new();

            try
            {
                isConnected = c.Database.CanConnect();
                dbInfo = isConnected ? "PostgreSQL (EF Core Code First - Context) Bağlantısı Aktif" : "Bağlantı kurulamadı";
                if (isConnected)
                {
                    tasks = c.Tasks.Include(t => t.Project).OrderByDescending(t => t.Id).ToList();
                    tasks.ForEach(HydrateTask);
                    logs = c.ActivityLogs.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id).Take(25).ToList();
                }
            }
            catch (Exception ex)
            {
                isConnected = false;
                dbInfo = ex.Message;
            }

            ViewData["Title"] = "Canlı Veritabanı";
            ViewBag.IsConnected = isConnected;
            ViewBag.DbInfo = dbInfo;
            ViewBag.Tasks = tasks;
            ViewBag.Logs = logs;
            ViewBag.UserRole = role;
            return View();
        }
    }
}
