using System.Data;
using Npgsql;
using TaskManagerApp.Models;
using TaskStatus = TaskManagerApp.Models.TaskStatus;

namespace TaskManagerApp.Services
{
    /// <summary>
    /// PostgreSQL veritabanı erişim katmanı (Npgsql).
    /// Tüm okuma, ekleme (INSERT), güncelleme (UPDATE) ve silme (DELETE)
    /// işlemlerini doğrudan canlı PostgreSQL veritabanı üzerinde gerçekleştirir.
    /// </summary>
    public static class PostgresDataService
    {
        private static string _connectionString = string.Empty;

        public static void Initialize(IConfiguration configuration)
        {
            _connectionString = configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection bulunamadı.");
        }

        private static NpgsqlConnection CreateConnection()
        {
            var conn = new NpgsqlConnection(_connectionString);
            conn.Open();
            return conn;
        }

        // ===================== HEALTH CHECK =====================
        public static bool TestConnection(out string statusMessage)
        {
            try
            {
                using var conn = CreateConnection();
                using var cmd = new NpgsqlCommand("SELECT version()", conn);
                var version = cmd.ExecuteScalar()?.ToString() ?? "PostgreSQL";
                statusMessage = version.Split(',')[0];
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = ex.Message;
                return false;
            }
        }

        // ===================== USERS =====================
        public static List<AppUser> GetUsers()
        {
            var list = new List<AppUser>();
            using var conn = CreateConnection();
            const string sql = @"
                SELECT u.id, u.full_name, u.username, u.email, u.password_hash, u.role,
                       u.avatar_initials, u.avatar_color, d.name AS department_name,
                       u.joined_date, u.is_online,
                       COALESCE(w.tasks_completed, 0) AS tasks_completed,
                       COALESCE(w.tasks_in_progress, 0) AS tasks_in_progress
                  FROM app_users u
                  JOIN departments d ON d.id = u.department_id
             LEFT JOIN vw_user_workload w ON w.id = u.id
              ORDER BY u.id;";

            using var cmd = new NpgsqlCommand(sql, conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(MapUser(reader));
            }
            return list;
        }

        public static AppUser? GetUserById(int id)
        {
            using var conn = CreateConnection();
            const string sql = @"
                SELECT u.id, u.full_name, u.username, u.email, u.password_hash, u.role,
                       u.avatar_initials, u.avatar_color, d.name AS department_name,
                       u.joined_date, u.is_online,
                       COALESCE(w.tasks_completed, 0) AS tasks_completed,
                       COALESCE(w.tasks_in_progress, 0) AS tasks_in_progress
                  FROM app_users u
                  JOIN departments d ON d.id = u.department_id
             LEFT JOIN vw_user_workload w ON w.id = u.id
                 WHERE u.id = @id;";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("id", id);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? MapUser(reader) : null;
        }

        public static AppUser? Authenticate(string username, string password)
        {
            using var conn = CreateConnection();
            const string sql = @"
                SELECT u.id, u.full_name, u.username, u.email, u.password_hash, u.role,
                       u.avatar_initials, u.avatar_color, d.name AS department_name,
                       u.joined_date, u.is_online,
                       0 AS tasks_completed, 0 AS tasks_in_progress
                  FROM app_users u
                  JOIN departments d ON d.id = u.department_id
                 WHERE LOWER(u.username) = LOWER(@username)
                   AND u.password_hash = @password;";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("username", username ?? string.Empty);
            cmd.Parameters.AddWithValue("password", password ?? string.Empty);
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? MapUser(reader) : null;
        }

        private static AppUser MapUser(NpgsqlDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("id")),
            FullName = r.GetString(r.GetOrdinal("full_name")),
            Username = r.GetString(r.GetOrdinal("username")),
            Email = r.GetString(r.GetOrdinal("email")),
            Password = r.GetString(r.GetOrdinal("password_hash")),
            Role = Enum.TryParse<UserRole>(r.GetString(r.GetOrdinal("role")), out var role) ? role : UserRole.Developer,
            AvatarInitials = r.GetString(r.GetOrdinal("avatar_initials")),
            AvatarColor = r.GetString(r.GetOrdinal("avatar_color")),
            Department = r.GetString(r.GetOrdinal("department_name")),
            JoinedDate = r.GetDateTime(r.GetOrdinal("joined_date")),
            IsOnline = r.GetBoolean(r.GetOrdinal("is_online")),
            TasksCompleted = Convert.ToInt32(r.GetValue(r.GetOrdinal("tasks_completed"))),
            TasksInProgress = Convert.ToInt32(r.GetValue(r.GetOrdinal("tasks_in_progress")))
        };

        // ===================== PROJECTS =====================
        public static List<Project> GetProjects()
        {
            var projects = new List<Project>();
            using var conn = CreateConnection();

            const string sql = @"
                SELECT id, name, description, color, icon, owner_name,
                       start_date, end_date, total_tasks, completed_tasks, member_count
                  FROM vw_project_summary
              ORDER BY id;";

            using (var cmd = new NpgsqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    projects.Add(new Project
                    {
                        Id = reader.GetInt32(reader.GetOrdinal("id")),
                        Name = reader.GetString(reader.GetOrdinal("name")),
                        Description = reader.GetString(reader.GetOrdinal("description")),
                        Color = reader.GetString(reader.GetOrdinal("color")),
                        Icon = reader.GetString(reader.GetOrdinal("icon")),
                        Owner = reader.GetString(reader.GetOrdinal("owner_name")),
                        StartDate = reader.GetDateTime(reader.GetOrdinal("start_date")),
                        EndDate = reader.GetDateTime(reader.GetOrdinal("end_date")),
                        TotalTasks = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("total_tasks"))),
                        CompletedTasks = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("completed_tasks"))),
                        Members = Convert.ToInt32(reader.GetValue(reader.GetOrdinal("member_count")))
                    });
                }
            }

            foreach (var p in projects)
            {
                p.TeamMembers = GetProjectMemberInitials(conn, p.Id);
                p.Notes = GetProjectNotes(conn, p.Id);
            }

            return projects;
        }

        public static Project? GetProjectById(int id)
        {
            return GetProjects().FirstOrDefault(p => p.Id == id);
        }

        private static List<string> GetProjectMemberInitials(NpgsqlConnection conn, int projectId)
        {
            var list = new List<string>();
            const string sql = @"
                SELECT u.avatar_initials
                  FROM project_members pm
                  JOIN app_users u ON u.id = pm.user_id
                 WHERE pm.project_id = @pid
              ORDER BY pm.id;";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("pid", projectId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) list.Add(reader.GetString(0));
            return list;
        }

        private static List<ProjectNote> GetProjectNotes(NpgsqlConnection conn, int projectId)
        {
            var list = new List<ProjectNote>();
            const string sql = @"
                SELECT id, title, content, author_name, created_at, category
                  FROM project_notes
                 WHERE project_id = @pid
              ORDER BY created_at DESC;";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("pid", projectId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                list.Add(new ProjectNote
                {
                    Id = reader.GetInt32(0),
                    Title = reader.GetString(1),
                    Content = reader.GetString(2),
                    Author = reader.GetString(3),
                    CreatedAt = reader.GetDateTime(4),
                    Category = reader.GetString(5)
                });
            }
            return list;
        }

        // ===================== TASKS (CRUD) =====================
        public static List<TaskItem> GetTasks()
        {
            var tasks = new List<TaskItem>();
            using var conn = CreateConnection();
            const string sql = @"
                SELECT id, title, description, assignee_user_id, assignee_name, assignee_avatar,
                       status, priority, progress, due_date, created_at, project_id, project_name,
                       tags, estimated_hours, logged_hours
                  FROM vw_task_details
              ORDER BY id DESC;";

            using (var cmd = new NpgsqlCommand(sql, conn))
            using (var reader = cmd.ExecuteReader())
            {
                while (reader.Read())
                {
                    tasks.Add(MapTask(reader));
                }
            }

            foreach (var t in tasks)
            {
                t.Notes = GetTaskNotes(conn, t.Id);
            }

            return tasks;
        }

        public static TaskItem? GetTaskById(int id)
        {
            using var conn = CreateConnection();
            const string sql = @"
                SELECT id, title, description, assignee_user_id, assignee_name, assignee_avatar,
                       status, priority, progress, due_date, created_at, project_id, project_name,
                       tags, estimated_hours, logged_hours
                  FROM vw_task_details
                 WHERE id = @id;";

            TaskItem? task = null;
            using (var cmd = new NpgsqlCommand(sql, conn))
            {
                cmd.Parameters.AddWithValue("id", id);
                using var reader = cmd.ExecuteReader();
                if (reader.Read()) task = MapTask(reader);
            }

            if (task != null)
            {
                task.Notes = GetTaskNotes(conn, task.Id);
            }
            return task;
        }

        private static TaskItem MapTask(NpgsqlDataReader r) => new()
        {
            Id = r.GetInt32(r.GetOrdinal("id")),
            Title = r.GetString(r.GetOrdinal("title")),
            Description = r.GetString(r.GetOrdinal("description")),
            AssigneeUserId = r.IsDBNull(r.GetOrdinal("assignee_user_id")) ? 0 : r.GetInt32(r.GetOrdinal("assignee_user_id")),
            Assignee = r.GetString(r.GetOrdinal("assignee_name")),
            AssigneeAvatar = r.GetString(r.GetOrdinal("assignee_avatar")),
            Status = Enum.TryParse<TaskStatus>(r.GetString(r.GetOrdinal("status")), out var st) ? st : TaskStatus.Todo,
            Priority = Enum.TryParse<TaskPriority>(r.GetString(r.GetOrdinal("priority")), out var pr) ? pr : TaskPriority.Medium,
            Progress = r.GetInt32(r.GetOrdinal("progress")),
            DueDate = r.GetDateTime(r.GetOrdinal("due_date")),
            CreatedAt = r.GetDateTime(r.GetOrdinal("created_at")),
            ProjectId = r.GetInt32(r.GetOrdinal("project_id")),
            ProjectName = r.GetString(r.GetOrdinal("project_name")),
            Tags = r.GetString(r.GetOrdinal("tags")),
            EstimatedHours = r.GetInt32(r.GetOrdinal("estimated_hours")),
            LoggedHours = r.GetInt32(r.GetOrdinal("logged_hours"))
        };

        private static List<TaskNote> GetTaskNotes(NpgsqlConnection conn, int taskId)
        {
            var notes = new List<TaskNote>();
            const string sql = @"
                SELECT id, author_name, content, created_at
                  FROM task_notes
                 WHERE task_id = @tid
              ORDER BY created_at ASC, id ASC;";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("tid", taskId);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                notes.Add(new TaskNote
                {
                    Id = reader.GetInt32(0),
                    Author = reader.GetString(1),
                    Content = reader.GetString(2),
                    CreatedAt = reader.GetDateTime(3)
                });
            }
            return notes;
        }

        // EKLEME (INSERT via Stored Procedure sp_create_task)
        public static TaskItem CreateTask(TaskItem task, string actorName = "Sistem")
        {
            using var conn = CreateConnection();
            const string sql = @"
                CALL sp_create_task(
                    @p_title, @p_description, @p_assignee_id, @p_status, @p_priority,
                    @p_progress, @p_due_date, @p_project_id, @p_tags, @p_estimated_hours,
                    @p_actor_name, @p_new_id
                );";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("p_title", task.Title);
            cmd.Parameters.AddWithValue("p_description", task.Description ?? string.Empty);
            cmd.Parameters.AddWithValue("p_assignee_id", task.AssigneeUserId);
            cmd.Parameters.AddWithValue("p_status", task.Status.ToString());
            cmd.Parameters.AddWithValue("p_priority", task.Priority.ToString());
            cmd.Parameters.AddWithValue("p_progress", task.Progress);
            cmd.Parameters.AddWithValue("p_due_date", task.DueDate == default ? DateTime.Now.AddDays(7) : task.DueDate);
            cmd.Parameters.AddWithValue("p_project_id", task.ProjectId);
            cmd.Parameters.AddWithValue("p_tags", task.Tags ?? string.Empty);
            cmd.Parameters.AddWithValue("p_estimated_hours", task.EstimatedHours);
            cmd.Parameters.AddWithValue("p_actor_name", actorName);

            var outParam = new NpgsqlParameter("p_new_id", NpgsqlTypes.NpgsqlDbType.Integer)
            {
                Direction = ParameterDirection.InputOutput,
                Value = DBNull.Value
            };
            cmd.Parameters.Add(outParam);
            cmd.ExecuteNonQuery();

            task.Id = Convert.ToInt32(outParam.Value);
            return GetTaskById(task.Id) ?? task;
        }

        // GÜNCELLEME (UPDATE tüm alanlar + activity_logs)
        public static bool UpdateTask(TaskItem task, string actorName)
        {
            using var conn = CreateConnection();
            using var tx = conn.BeginTransaction();

            const string sql = @"
                UPDATE tasks
                   SET title = @title,
                       description = @description,
                       assignee_user_id = NULLIF(@assignee_id, 0),
                       status = @status,
                       priority = @priority,
                       progress = CASE WHEN @status = 'Done' THEN 100 ELSE @progress END,
                       due_date = @due_date,
                       project_id = @project_id,
                       tags = @tags,
                       estimated_hours = @estimated_hours,
                       logged_hours = @logged_hours
                 WHERE id = @id;";

            using (var cmd = new NpgsqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", task.Id);
                cmd.Parameters.AddWithValue("title", task.Title);
                cmd.Parameters.AddWithValue("description", task.Description ?? string.Empty);
                cmd.Parameters.AddWithValue("assignee_id", task.AssigneeUserId);
                cmd.Parameters.AddWithValue("status", task.Status.ToString());
                cmd.Parameters.AddWithValue("priority", task.Priority.ToString());
                cmd.Parameters.AddWithValue("progress", Math.Clamp(task.Progress, 0, 100));
                cmd.Parameters.AddWithValue("due_date", task.DueDate);
                cmd.Parameters.AddWithValue("project_id", task.ProjectId);
                cmd.Parameters.AddWithValue("tags", task.Tags ?? string.Empty);
                cmd.Parameters.AddWithValue("estimated_hours", Math.Max(0, task.EstimatedHours));
                cmd.Parameters.AddWithValue("logged_hours", Math.Max(0, task.LoggedHours));

                if (cmd.ExecuteNonQuery() == 0)
                {
                    tx.Rollback();
                    return false;
                }
            }

            const string logSql = @"
                INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary)
                VALUES ('Task', @id, 'UPDATE', @actor, @summary);";
            using (var logCmd = new NpgsqlCommand(logSql, conn, tx))
            {
                logCmd.Parameters.AddWithValue("id", task.Id);
                logCmd.Parameters.AddWithValue("actor", actorName);
                logCmd.Parameters.AddWithValue("summary", $"Görev güncellendi: {task.Title}");
                logCmd.ExecuteNonQuery();
            }

            tx.Commit();
            return true;
        }

        // DURUM GÜNCELLEME (Stored Procedure sp_update_task_status)
        public static bool UpdateTaskStatus(int taskId, TaskStatus newStatus, string updatedBy)
        {
            using var conn = CreateConnection();
            const string sql = "CALL sp_update_task_status(@id, @status, @updated_by);";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("id", taskId);
            cmd.Parameters.AddWithValue("status", newStatus.ToString());
            cmd.Parameters.AddWithValue("updated_by", updatedBy);
            cmd.ExecuteNonQuery();
            return true;
        }

        // KİŞİ ATAMA (UPDATE)
        public static bool AssignTask(int taskId, int userId, string assignedBy)
        {
            var user = GetUserById(userId);
            if (user == null) return false;

            using var conn = CreateConnection();
            using var tx = conn.BeginTransaction();

            const string sql = "UPDATE tasks SET assignee_user_id = @uid WHERE id = @tid;";
            using (var cmd = new NpgsqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("uid", userId);
                cmd.Parameters.AddWithValue("tid", taskId);
                if (cmd.ExecuteNonQuery() == 0)
                {
                    tx.Rollback();
                    return false;
                }
            }

            const string noteSql = "INSERT INTO task_notes (task_id, author_name, content) VALUES (@tid, @author, @content);";
            using (var noteCmd = new NpgsqlCommand(noteSql, conn, tx))
            {
                noteCmd.Parameters.AddWithValue("tid", taskId);
                noteCmd.Parameters.AddWithValue("author", assignedBy);
                noteCmd.Parameters.AddWithValue("content", $"Görev {user.FullName} adlı kişiye atandı.");
                noteCmd.ExecuteNonQuery();
            }

            const string logSql = @"
                INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary)
                VALUES ('Task', @tid, 'UPDATE', @actor, @summary);";
            using (var logCmd = new NpgsqlCommand(logSql, conn, tx))
            {
                logCmd.Parameters.AddWithValue("tid", taskId);
                logCmd.Parameters.AddWithValue("actor", assignedBy);
                logCmd.Parameters.AddWithValue("summary", $"Görev ataması güncellendi -> {user.FullName}");
                logCmd.ExecuteNonQuery();
            }

            tx.Commit();
            return true;
        }

        // NOT EKLEME (INSERT)
        public static bool AddNote(int taskId, string content, string author, int? authorUserId = null)
        {
            if (string.IsNullOrWhiteSpace(content)) return false;

            using var conn = CreateConnection();
            const string sql = @"
                INSERT INTO task_notes (task_id, author_user_id, author_name, content)
                VALUES (@tid, @uid, @author, @content);";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("tid", taskId);
            cmd.Parameters.AddWithValue("uid", (object?)authorUserId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("author", author);
            cmd.Parameters.AddWithValue("content", content.Trim());
            return cmd.ExecuteNonQuery() > 0;
        }

        // SİLME (DELETE via Stored Procedure sp_delete_task)
        public static bool DeleteTask(int taskId, string deletedBy)
        {
            using var conn = CreateConnection();
            const string sql = "CALL sp_delete_task(@id, @deleted_by);";
            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("id", taskId);
            cmd.Parameters.AddWithValue("deleted_by", deletedBy);
            cmd.ExecuteNonQuery();
            return true;
        }

        // CANLI İŞLEM LOGLARI
        public static List<ActivityLog> GetRecentActivityLogs(int limit = 25)
        {
            var logs = new List<ActivityLog>();
            using var conn = CreateConnection();
            const string sql = @"
                SELECT id, entity_type, entity_id, action_type, actor_name, summary, created_at
                  FROM activity_logs
              ORDER BY created_at DESC, id DESC
                 LIMIT @lim;";

            using var cmd = new NpgsqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("lim", limit);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                logs.Add(new ActivityLog
                {
                    Id = reader.GetInt32(0),
                    EntityType = reader.GetString(1),
                    EntityId = reader.GetInt32(2),
                    ActionType = reader.GetString(3),
                    ActorName = reader.GetString(4),
                    Summary = reader.GetString(5),
                    CreatedAt = reader.GetDateTime(6)
                });
            }
            return logs;
        }
    }
}
