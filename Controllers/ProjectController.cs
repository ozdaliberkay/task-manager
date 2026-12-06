using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Controllers
{
    public class ProjectController : Controller
    {
        Context c = new Context();

        private (int? UserId, string? Role, string? FullName) GetSessionUser()
        {
            return (
                HttpContext.Session.GetInt32("UserId"),
                HttpContext.Session.GetString("UserRole"),
                HttpContext.Session.GetString("UserFullName")
            );
        }

        private List<Project> GetHydratedProjects()
        {
            var users = c.AppUsers.ToList();
            var projects = c.Projects
                .Include(p => p.OwnerUser)
                .Include(p => p.Tasks)
                .Include(p => p.Notes)
                .OrderBy(p => p.Id)
                .ToList();

            foreach (var p in projects)
            {
                p.Owner = p.OwnerUser?.FullName ?? "Admin";
                p.TotalTasks = p.Tasks.Count;
                p.CompletedTasks = p.Tasks.Count(t => t.Status == TaskStatus.Done);
                p.TeamMembers = users.Select(u => u.AvatarInitials).ToList();
                p.Members = p.TeamMembers.Count;
            }

            return projects;
        }

        // GET: /Project/Dashboard
        public IActionResult Dashboard()
        {
            var (userId, role, fullName) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var projects = GetHydratedProjects();
            var tasks = c.Tasks
                .Include(t => t.AssigneeUser)
                .Include(t => t.Project)
                .OrderByDescending(t => t.CreatedAt)
                .ToList();

            foreach (var t in tasks)
            {
                t.Assignee = t.AssigneeUser?.FullName ?? "Atanmamış";
                t.AssigneeAvatar = t.AssigneeUser?.AvatarInitials ?? "--";
                t.ProjectName = t.Project?.Name ?? "";
            }

            var users = c.AppUsers.Include(u => u.DepartmentEntity).OrderBy(u => u.Id).ToList();
            foreach (var u in users)
            {
                u.Department = u.DepartmentEntity?.Name ?? "";
                u.TasksCompleted = tasks.Count(t => t.AssigneeUserId == u.Id && t.Status == TaskStatus.Done);
                u.TasksInProgress = tasks.Count(t => t.AssigneeUserId == u.Id && t.Status == TaskStatus.InProgress);
            }

            ViewData["Title"] = "Proje Panosu";
            ViewBag.TotalTasks = tasks.Count;
            ViewBag.CompletedTasks = tasks.Count(t => t.Status == TaskStatus.Done);
            ViewBag.InProgressTasks = tasks.Count(t => t.Status == TaskStatus.InProgress);
            ViewBag.TotalMembers = users.Count;
            ViewBag.RecentTasks = tasks.Take(5).ToList();
            ViewBag.Users = users;
            ViewBag.UserRole = role;
            return View(projects);
        }

        // GET: /Project/Notes/{id}
        public IActionResult Notes(int id = 1)
        {
            var (userId, role, _) = GetSessionUser();
            if (!userId.HasValue) return RedirectToAction("Login", "Auth");

            var projects = GetHydratedProjects();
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

            var projects = GetHydratedProjects();
            var project = projects.FirstOrDefault(p => p.Id == id);
            if (project == null) return NotFound();

            var tasks = c.Tasks
                .Include(t => t.AssigneeUser)
                .Where(t => t.ProjectId == id)
                .ToList();

            foreach (var t in tasks)
            {
                t.Assignee = t.AssigneeUser?.FullName ?? "Atanmamış";
                t.AssigneeAvatar = t.AssigneeUser?.AvatarInitials ?? "--";
                t.ProjectName = project.Name;
            }

            ViewData["Title"] = project.Name;
            ViewBag.Tasks = tasks;
            ViewBag.AllProjects = projects;
            ViewBag.UserRole = role;
            return View(project);
        }
    }
}
