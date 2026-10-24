using Microsoft.AspNetCore.Mvc;
using TaskManagerApp.Models;
using TaskManagerApp.Services;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Controllers
{
    public class TaskController : Controller
    {
        // Yardımcı: session'dan oturum bilgisi al
        private (int? UserId, string? Role, string? FullName) GetSessionUser()
        {
            return (
                HttpContext.Session.GetInt32("UserId"),
                HttpContext.Session.GetString("UserRole"),
                HttpContext.Session.GetString("UserFullName")
            );
        }

        // GET: /Task/Index
        public IActionResult Index(string? status, string? priority, string? assignee, int? projectId)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var tasks = MockDataService.GetTasks();

            // Filtreleme
            if (!string.IsNullOrEmpty(status) && Enum.TryParse<TaskStatus>(status, out var parsedStatus))
                tasks = tasks.Where(t => t.Status == parsedStatus).ToList();

            if (!string.IsNullOrEmpty(priority) && Enum.TryParse<TaskPriority>(priority, out var parsedPriority))
                tasks = tasks.Where(t => t.Priority == parsedPriority).ToList();

            if (!string.IsNullOrEmpty(assignee))
                tasks = tasks.Where(t => t.Assignee.Contains(assignee, StringComparison.OrdinalIgnoreCase)).ToList();

            if (projectId.HasValue)
                tasks = tasks.Where(t => t.ProjectId == projectId.Value).ToList();

            ViewData["Title"] = "Görev Listesi";
            ViewBag.Users = MockDataService.GetUsers();
            ViewBag.Projects = MockDataService.GetProjects();
            ViewBag.CurrentStatus = status;
            ViewBag.CurrentPriority = priority;
            ViewBag.CurrentAssignee = assignee;
            ViewBag.CurrentProjectId = projectId;

            // İstatistikler
            var allTasks = MockDataService.GetTasks();
            ViewBag.TotalCount = allTasks.Count;
            ViewBag.DoneCount = allTasks.Count(t => t.Status == TaskStatus.Done);
            ViewBag.InProgressCount = allTasks.Count(t => t.Status == TaskStatus.InProgress);
            ViewBag.TodoCount = allTasks.Count(t => t.Status == TaskStatus.Todo);

            ViewBag.UserRole = role;

            return View(tasks);
        }

        // GET: /Task/Details/{id}
        public IActionResult Details(int id)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = MockDataService.GetTaskById(id);
            if (task == null) return NotFound();

            var allTasks = MockDataService.GetTasks();
            ViewData["Title"] = task.Title;
            ViewBag.RelatedTasks = allTasks.Where(t => t.ProjectId == task.ProjectId && t.Id != id).Take(3).ToList();
            ViewBag.AllUsers = MockDataService.GetUsers();
            ViewBag.UserRole = role;
            ViewBag.CurrentUserId = userId;
            ViewBag.CurrentUserName = fullName;

            // Yetki: Admin/PM → tüm işlemler; Diğerleri → sadece kendi görevleri üzerinde not + durum
            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;
            ViewBag.CanAssign = isAdminOrPM;
            ViewBag.CanChangeStatus = isAdminOrPM || isAssignee;
            ViewBag.CanAddNote = true; // herkes not ekleyebilir

            return View(task);
        }

        // GET: /Task/Create  — Sadece Admin/PM görebilir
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
            ViewBag.Users = MockDataService.GetUsers();
            ViewBag.Projects = MockDataService.GetProjects();
            ViewBag.UserRole = role;
            return View();
        }

        // POST: /Task/Create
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

            // Atanan kişiyi ayarla
            if (task.AssigneeUserId > 0)
            {
                var assignee = MockDataService.GetUserById(task.AssigneeUserId);
                if (assignee != null)
                {
                    task.Assignee = assignee.FullName;
                    task.AssigneeAvatar = assignee.AvatarInitials;
                }
            }

            // Proje adını ayarla
            var project = MockDataService.GetProjectById(task.ProjectId);
            if (project != null) task.ProjectName = project.Name;

            // Görevi kaydet
            var created = MockDataService.CreateTask(task);

            TempData["SuccessMessage"] = $"✅ '{created.Title}' görevi başarıyla oluşturuldu!";
            return RedirectToAction("Details", new { id = created.Id });
        }

        // POST: /Task/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult UpdateStatus(UpdateStatusViewModel model)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var task = MockDataService.GetTaskById(model.TaskId);
            if (task == null) return NotFound();

            // Yetki kontrolü
            var isAdminOrPM = role == "Admin" || role == "ProjectManager";
            var isAssignee = task.AssigneeUserId == userId;

            if (!isAdminOrPM && !isAssignee)
            {
                TempData["ErrorMessage"] = "Bu görevi güncelleme yetkiniz yok.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            MockDataService.UpdateTaskStatus(model.TaskId, model.NewStatus, fullName ?? "Sistem");
            TempData["SuccessMessage"] = "Görev durumu güncellendi.";
            return RedirectToAction("Details", new { id = model.TaskId });
        }

        // POST: /Task/AssignUser
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult AssignUser(AssignTaskViewModel model)
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            // Sadece Admin/PM atama yapabilir
            if (role != "Admin" && role != "ProjectManager")
            {
                TempData["ErrorMessage"] = "Kişi atama yetkiniz bulunmamaktadır.";
                return RedirectToAction("Details", new { id = model.TaskId });
            }

            var success = MockDataService.AssignTask(model.TaskId, model.UserId, fullName ?? "Admin");
            if (success)
                TempData["SuccessMessage"] = "Görev başarıyla atandı.";
            else
                TempData["ErrorMessage"] = "Atama işlemi başarısız.";

            return RedirectToAction("Details", new { id = model.TaskId });
        }

        // POST: /Task/AddNote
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

            MockDataService.AddNote(model.TaskId, model.Content, fullName ?? "Kullanıcı");
            TempData["SuccessMessage"] = "Not başarıyla eklendi.";
            return RedirectToAction("Details", new { id = model.TaskId });
        }
    }
}
