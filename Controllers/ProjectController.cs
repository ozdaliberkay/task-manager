using Microsoft.AspNetCore.Mvc;
using TaskManagerApp.Models;
using TaskManagerApp.Services;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Controllers
{
    public class ProjectController : Controller
    {
        private (int? UserId, string? Role, string? FullName) GetSessionUser()
        {
            return (
                HttpContext.Session.GetInt32("UserId"),
                HttpContext.Session.GetString("UserRole"),
                HttpContext.Session.GetString("UserFullName")
            );
        }

        // GET: /Project/Dashboard
        public IActionResult Dashboard()
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var projects = MockDataService.GetProjects();
            var tasks = MockDataService.GetTasks();
            var users = MockDataService.GetUsers();

            ViewData["Title"] = "Proje Panosu";
            ViewBag.TotalTasks = tasks.Count;
            ViewBag.CompletedTasks = tasks.Count(t => t.Status == TaskStatus.Done);
            ViewBag.InProgressTasks = tasks.Count(t => t.Status == TaskStatus.InProgress);
            ViewBag.TotalMembers = users.Count;
            ViewBag.RecentTasks = tasks.OrderByDescending(t => t.CreatedAt).Take(5).ToList();
            ViewBag.Users = users;
            ViewBag.UserRole = role;
            return View(projects);
        }

        // GET: /Project/Notes/{id}
        public IActionResult Notes(int id = 1)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var projects = MockDataService.GetProjects();
            var project = projects.FirstOrDefault(p => p.Id == id);

            if (project == null) return NotFound();

            ViewData["Title"] = $"{project.Name} - Notlar";
            ViewBag.AllProjects = projects;
            ViewBag.UserRole = role;
            return View(project);
        }

        // GET: /Project/Overview/{id}
        public IActionResult Overview(int id = 1)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var projects = MockDataService.GetProjects();
            var project = projects.FirstOrDefault(p => p.Id == id);

            if (project == null) return NotFound();

            var tasks = MockDataService.GetTasks().Where(t => t.ProjectId == id).ToList();

            ViewData["Title"] = project.Name;
            ViewBag.Tasks = tasks;
            ViewBag.AllProjects = projects;
            ViewBag.UserRole = role;
            return View(project);
        }
    }
}
