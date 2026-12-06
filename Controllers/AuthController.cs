using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Controllers
{
    public class AuthController : Controller
    {
        Context c = new Context();

        // GET: /Auth/Login
        public IActionResult Login()
        {
            if (HttpContext.Session.GetInt32("UserId").HasValue)
                return RedirectToAction("Dashboard", "Project");

            ViewData["Title"] = "Giriş Yap";
            return View();
        }

        // POST: /Auth/Login
        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            var user = c.AppUsers.FirstOrDefault(u =>
                u.Username.ToLower() == (username ?? "").ToLower() &&
                u.Password == (password ?? ""));

            if (user != null)
            {
                HttpContext.Session.SetInt32("UserId", user.Id);
                HttpContext.Session.SetString("UserFullName", user.FullName);
                HttpContext.Session.SetString("UserRole", user.Role.ToString());
                HttpContext.Session.SetString("UserInitials", user.AvatarInitials);
                HttpContext.Session.SetString("UserAvatarColor", user.AvatarColor);

                TempData["SuccessMessage"] = $"Hoş geldin, {user.FullName}! 👋";
                return RedirectToAction("Dashboard", "Project");
            }

            ViewData["Title"] = "Giriş Yap";
            ViewData["LoginError"] = "Kullanıcı adı veya şifre hatalı!";
            return View();
        }

        // GET: /Auth/Logout
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData["SuccessMessage"] = "Başarıyla çıkış yapıldı. Görüşmek üzere! 👋";
            return RedirectToAction("Login");
        }

        // GET: /Auth/Profile/{id}
        public IActionResult Profile(int id = 0)
        {
            var sessionUserId = HttpContext.Session.GetInt32("UserId");
            if (!sessionUserId.HasValue)
                return RedirectToAction("Login");

            if (id == 0) id = sessionUserId.Value;

            var user = c.AppUsers
                .Include(u => u.DepartmentEntity)
                .FirstOrDefault(u => u.Id == id);
            if (user == null) return NotFound();

            var userTasks = c.Tasks
                .Include(t => t.Project)
                .Where(t => t.AssigneeUserId == user.Id)
                .ToList();

            foreach (var t in userTasks)
            {
                t.Assignee = user.FullName;
                t.AssigneeAvatar = user.AvatarInitials;
                t.ProjectName = t.Project?.Name ?? "";
            }

            user.Department = user.DepartmentEntity?.Name ?? "";
            user.TasksCompleted = userTasks.Count(t => t.Status == TaskStatus.Done);
            user.TasksInProgress = userTasks.Count(t => t.Status == TaskStatus.InProgress);

            ViewData["Title"] = $"{user.FullName} - Profil";
            ViewBag.UserTasks = userTasks;
            ViewBag.AllUsers = c.AppUsers.OrderBy(u => u.Id).ToList();
            ViewBag.IsOwnProfile = (id == sessionUserId.Value);
            return View(user);
        }
    }
}
