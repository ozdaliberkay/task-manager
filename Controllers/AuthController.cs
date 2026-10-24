using Microsoft.AspNetCore.Mvc;
using TaskManagerApp.Models;
using TaskManagerApp.Services;

namespace TaskManagerApp.Controllers
{
    public class AuthController : Controller
    {
        // GET: /Auth/Login
        public IActionResult Login()
        {
            // Zaten giriş yapılmışsa dashboard'a yönlendir
            if (HttpContext.Session.GetInt32("UserId").HasValue)
                return RedirectToAction("Dashboard", "Project");

            ViewData["Title"] = "Giriş Yap";
            return View();
        }

        // POST: /Auth/Login
        [HttpPost]
        public IActionResult Login(string username, string password)
        {
            var user = MockDataService.Authenticate(username, password);

            if (user != null)
            {
                // Session'a kullanıcı bilgilerini kaydet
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
            // Giriş yapılmamışsa login'e yönlendir
            var sessionUserId = HttpContext.Session.GetInt32("UserId");
            if (!sessionUserId.HasValue)
                return RedirectToAction("Login");

            // id=0 ise kendi profilini göster
            if (id == 0) id = sessionUserId.Value;

            var user = MockDataService.GetUserById(id);
            if (user == null) return NotFound();

            var allTasks = MockDataService.GetTasks();
            var userTasks = allTasks.Where(t => t.Assignee == user.FullName).ToList();

            ViewData["Title"] = $"{user.FullName} - Profil";
            ViewBag.UserTasks = userTasks;
            ViewBag.AllUsers = MockDataService.GetUsers();
            ViewBag.IsOwnProfile = (id == sessionUserId.Value);
            return View(user);
        }
    }
}
