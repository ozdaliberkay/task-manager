using Microsoft.AspNetCore.Mvc;
using TaskManagerApp.Services;
using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.ViewComponents
{
    /// <summary>
    /// TaskStatsViewComponent — Görev istatistiklerini gösteren ViewComponent.
    /// Dashboard ve Görev Listesi sayfasında kullanılır.
    /// </summary>
    public class TaskStatsViewComponent : ViewComponent
    {
        public IViewComponentResult Invoke(int? projectId = null)
        {
            var allTasks = MockDataService.GetTasks();

            // Belirli bir projeye filtrele (opsiyonel)
            var tasks = projectId.HasValue
                ? allTasks.Where(t => t.ProjectId == projectId.Value).ToList()
                : allTasks;

            var model = new TaskStatsModel
            {
                Total      = tasks.Count,
                Todo       = tasks.Count(t => t.Status == TaskStatus.Todo),
                InProgress = tasks.Count(t => t.Status == TaskStatus.InProgress),
                Review     = tasks.Count(t => t.Status == TaskStatus.Review),
                Done       = tasks.Count(t => t.Status == TaskStatus.Done),
                ProjectId  = projectId
            };

            return View(model);
        }
    }

    public class TaskStatsModel
    {
        public int Total { get; set; }
        public int Todo { get; set; }
        public int InProgress { get; set; }
        public int Review { get; set; }
        public int Done { get; set; }
        public int? ProjectId { get; set; }

        public double DonePercent => Total > 0 ? Math.Round((double)Done / Total * 100, 1) : 0;
    }
}
