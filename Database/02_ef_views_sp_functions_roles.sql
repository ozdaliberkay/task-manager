-- ============================================================================
-- TaskManagerApp - EF Core Tabloları Üzerine Veritabanı Yönetimi Nesneleri
-- Bu script EF Core Code First ile oluşturulmuş mevcut tablolara dokunmadan
-- (web projesini hiç bozmadan) aşağıdaki DB nesnelerini ekler:
--   * CHECK Constraint'ler (veri bütünlüğü)
--   * Partial Index (sorgu performansı)
--   * 2 Kullanıcı Tanımlı Fonksiyon (UDF)
--   * 5 View
--   * 3 Stored Procedure
--   * Yetkilendirme Rolleri ve Maskeleme (tm_app_reader / tm_app_writer)
-- ============================================================================

-- 1. CHECK CONSTRAINT'LER (Mevcut PK, FK, UNIQUE ve NOT NULL'a ek olarak)
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_tasks_progress') THEN
        ALTER TABLE "Tasks" ADD CONSTRAINT chk_tasks_progress CHECK ("Progress" BETWEEN 0 AND 100);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_tasks_hours') THEN
        ALTER TABLE "Tasks" ADD CONSTRAINT chk_tasks_hours CHECK ("EstimatedHours" >= 0 AND "LoggedHours" >= 0);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_tasks_status') THEN
        ALTER TABLE "Tasks" ADD CONSTRAINT chk_tasks_status CHECK ("Status" IN (0, 1, 2, 3));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_tasks_priority') THEN
        ALTER TABLE "Tasks" ADD CONSTRAINT chk_tasks_priority CHECK ("Priority" IN (0, 1, 2, 3));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_projects_dates') THEN
        ALTER TABLE "Projects" ADD CONSTRAINT chk_projects_dates CHECK ("EndDate" >= "StartDate");
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_activitylogs_action') THEN
        ALTER TABLE "ActivityLogs" ADD CONSTRAINT chk_activitylogs_action CHECK ("ActionType" IN ('INSERT', 'UPDATE', 'DELETE'));
    END IF;
END $$;

-- 2. SORGU PERFORMANSI İÇİN EK PARTIAL INDEX
CREATE INDEX IF NOT EXISTS idx_tasks_active_priority
    ON "Tasks" ("Priority", "DueDate")
    WHERE "Status" <> 3; -- 3 = Done

-- 3. KULLANICI TANIMLI FONKSİYONLAR (UDF - 2 Adet)

-- UDF 1: E-posta Maskeleme (Örn: berkay@taskmanager.io -> be****@taskmanager.io)
CREATE OR REPLACE FUNCTION fn_mask_email(p_email TEXT)
RETURNS TEXT
LANGUAGE plpgsql
IMMUTABLE
AS $$
DECLARE
    at_pos INT;
    local_part TEXT;
    domain_part TEXT;
BEGIN
    IF p_email IS NULL OR position('@' IN p_email) = 0 THEN
        RETURN '***';
    END IF;

    at_pos := position('@' IN p_email);
    local_part := substring(p_email FROM 1 FOR at_pos - 1);
    domain_part := substring(p_email FROM at_pos);

    IF char_length(local_part) <= 2 THEN
        RETURN left(local_part, 1) || '***' || domain_part;
    END IF;

    RETURN left(local_part, 2) || repeat('*', GREATEST(char_length(local_part) - 2, 3)) || domain_part;
END;
$$;

-- UDF 2: Proje Tamamlanma Yüzdesi Hesaplama
CREATE OR REPLACE FUNCTION fn_project_completion_rate(p_project_id INT)
RETURNS NUMERIC(5,2)
LANGUAGE plpgsql
STABLE
AS $$
DECLARE
    v_total INT;
    v_done  INT;
BEGIN
    SELECT COUNT(*), COUNT(*) FILTER (WHERE "Status" = 3)
      INTO v_total, v_done
      FROM "Tasks"
     WHERE "ProjectId" = p_project_id;

    IF v_total = 0 THEN
        RETURN 0.00;
    END IF;

    RETURN ROUND((v_done::NUMERIC / v_total::NUMERIC) * 100, 2);
END;
$$;

-- 4. VIEW'LAR (5 Adet)

-- View 1: Görevlerin proje ve atanan kişi bilgileriyle birleşik görünümü
CREATE OR REPLACE VIEW vw_task_details AS
SELECT
    t."Id",
    t."Title",
    t."Description",
    t."AssigneeUserId",
    COALESCE(u."FullName", 'Atanmamış') AS "AssigneeName",
    COALESCE(u."AvatarInitials", '--')  AS "AssigneeAvatar",
    CASE t."Status"
        WHEN 0 THEN 'Todo'
        WHEN 1 THEN 'InProgress'
        WHEN 2 THEN 'Review'
        WHEN 3 THEN 'Done'
        ELSE 'Unknown'
    END AS "StatusName",
    CASE t."Priority"
        WHEN 0 THEN 'Low'
        WHEN 1 THEN 'Medium'
        WHEN 2 THEN 'High'
        WHEN 3 THEN 'Urgent'
        ELSE 'Unknown'
    END AS "PriorityName",
    t."Progress",
    t."DueDate",
    t."CreatedAt",
    t."ProjectId",
    p."Name" AS "ProjectName",
    t."Tags",
    t."EstimatedHours",
    t."LoggedHours"
FROM "Tasks" t
JOIN "Projects" p ON p."Id" = t."ProjectId"
LEFT JOIN "AppUsers" u ON u."Id" = t."AssigneeUserId";

-- View 2: Proje bazlı görev ve tamamlanma özeti
CREATE OR REPLACE VIEW vw_project_summary AS
SELECT
    p."Id",
    p."Name",
    p."Description",
    owner_u."FullName" AS "OwnerName",
    p."StartDate",
    p."EndDate",
    COUNT(t."Id") AS "TotalTasks",
    COUNT(t."Id") FILTER (WHERE t."Status" = 3) AS "CompletedTasks",
    fn_project_completion_rate(p."Id") AS "CompletionRate"
FROM "Projects" p
JOIN "AppUsers" owner_u ON owner_u."Id" = p."OwnerUserId"
LEFT JOIN "Tasks" t ON t."ProjectId" = p."Id"
GROUP BY p."Id", owner_u."FullName";

-- View 3: Kullanıcı iş yükü ve performans istatistikleri
CREATE OR REPLACE VIEW vw_user_workload AS
SELECT
    u."Id",
    u."FullName",
    u."Username",
    CASE u."Role"
        WHEN 0 THEN 'Admin'
        WHEN 1 THEN 'ProjectManager'
        WHEN 2 THEN 'Developer'
        WHEN 3 THEN 'Designer'
        ELSE 'Viewer'
    END AS "RoleName",
    d."Name" AS "DepartmentName",
    u."IsOnline",
    COUNT(t."Id") FILTER (WHERE t."Status" = 3) AS "TasksCompleted",
    COUNT(t."Id") FILTER (WHERE t."Status" = 1) AS "TasksInProgress",
    COALESCE(SUM(t."LoggedHours"), 0) AS "TotalLoggedHours"
FROM "AppUsers" u
JOIN "Departments" d ON d."Id" = u."DepartmentId"
LEFT JOIN "Tasks" t ON t."AssigneeUserId" = u."Id"
GROUP BY u."Id", d."Name";

-- View 4: Gecikmiş veya acil aktif görevler
CREATE OR REPLACE VIEW vw_overdue_tasks AS
SELECT
    t."Id",
    t."Title",
    p."Name" AS "ProjectName",
    COALESCE(u."FullName", 'Atanmamış') AS "AssigneeName",
    t."Status",
    t."Priority",
    t."DueDate"
FROM "Tasks" t
JOIN "Projects" p ON p."Id" = t."ProjectId"
LEFT JOIN "AppUsers" u ON u."Id" = t."AssigneeUserId"
WHERE t."Status" <> 3
  AND (t."DueDate" < CURRENT_TIMESTAMP OR t."Priority" = 3);

-- View 5: Maskelenmiş kullanıcı görünümü (Hassas veri koruması - E-posta maskeli)
CREATE OR REPLACE VIEW vw_masked_users AS
SELECT
    u."Id",
    u."FullName",
    u."Username",
    fn_mask_email(u."Email") AS "MaskedEmail",
    CASE u."Role"
        WHEN 0 THEN 'Admin'
        WHEN 1 THEN 'ProjectManager'
        WHEN 2 THEN 'Developer'
        WHEN 3 THEN 'Designer'
        ELSE 'Viewer'
    END AS "RoleName",
    d."Name" AS "DepartmentName",
    u."JoinedDate",
    u."IsOnline"
FROM "AppUsers" u
JOIN "Departments" d ON d."Id" = u."DepartmentId";

-- 5. STORED PROCEDURE'LER (3 Adet)

-- SP 1: Yeni Görev Ekleme + Loglama
CREATE OR REPLACE PROCEDURE sp_create_task(
    p_title           VARCHAR,
    p_description     TEXT,
    p_assignee_id     INT,
    p_status          INT,
    p_priority        INT,
    p_progress        INT,
    p_due_date        TIMESTAMP,
    p_project_id      INT,
    p_tags            VARCHAR,
    p_estimated_hours INT,
    p_actor_name      VARCHAR DEFAULT 'Sistem',
    INOUT p_new_id    INT DEFAULT NULL
)
LANGUAGE plpgsql
AS $$
BEGIN
    INSERT INTO "Tasks" (
        "Title", "Description", "AssigneeUserId", "Status", "Priority",
        "Progress", "DueDate", "CreatedAt", "ProjectId", "Tags", "EstimatedHours", "LoggedHours"
    )
    VALUES (
        p_title, COALESCE(p_description, ''), NULLIF(p_assignee_id, 0),
        COALESCE(p_status, 0), COALESCE(p_priority, 1),
        COALESCE(p_progress, 0), p_due_date, CURRENT_TIMESTAMP, p_project_id,
        COALESCE(p_tags, ''), COALESCE(p_estimated_hours, 0), 0
    )
    RETURNING "Id" INTO p_new_id;

    INSERT INTO "ActivityLogs" ("EntityType", "EntityId", "ActionType", "ActorName", "Summary", "CreatedAt")
    VALUES ('Task', p_new_id, 'INSERT', p_actor_name, 'SP ile yeni görev eklendi: ' || p_title, CURRENT_TIMESTAMP);
END;
$$;

-- SP 2: Görev Durumu Güncelleme + Otomatik Not + Loglama
CREATE OR REPLACE PROCEDURE sp_update_task_status(
    p_task_id    INT,
    p_new_status INT,
    p_updated_by VARCHAR
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_old_status INT;
    v_title      VARCHAR;
BEGIN
    SELECT "Status", "Title" INTO v_old_status, v_title
      FROM "Tasks"
     WHERE "Id" = p_task_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Görev bulunamadı (ID: %)', p_task_id;
    END IF;

    UPDATE "Tasks"
       SET "Status" = p_new_status,
           "Progress" = CASE WHEN p_new_status = 3 THEN 100 ELSE "Progress" END
     WHERE "Id" = p_task_id;

    INSERT INTO "TaskNotes" ("TaskId", "Author", "Content", "CreatedAt")
    VALUES (p_task_id, p_updated_by, 'Durum SP ile güncellendi: ' || v_old_status || ' -> ' || p_new_status, CURRENT_TIMESTAMP);

    INSERT INTO "ActivityLogs" ("EntityType", "EntityId", "ActionType", "ActorName", "Summary", "CreatedAt")
    VALUES ('Task', p_task_id, 'UPDATE', p_updated_by,
            'SP ile görev durumu güncellendi (' || v_title || '): ' || v_old_status || ' -> ' || p_new_status,
            CURRENT_TIMESTAMP);
END;
$$;

-- SP 3: Görev Silme + Denetim Logu
CREATE OR REPLACE PROCEDURE sp_delete_task(
    p_task_id    INT,
    p_deleted_by VARCHAR
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_title VARCHAR;
BEGIN
    SELECT "Title" INTO v_title FROM "Tasks" WHERE "Id" = p_task_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Silinecek görev bulunamadı (ID: %)', p_task_id;
    END IF;

    INSERT INTO "ActivityLogs" ("EntityType", "EntityId", "ActionType", "ActorName", "Summary", "CreatedAt")
    VALUES ('Task', p_task_id, 'DELETE', p_deleted_by, 'SP ile görev silindi: ' || v_title, CURRENT_TIMESTAMP);

    DELETE FROM "Tasks" WHERE "Id" = p_task_id;
END;
$$;

-- 6. YETKİLENDİRME VE MASKELEME ROLLERİ
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tm_app_reader') THEN
        CREATE ROLE tm_app_reader NOLOGIN;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tm_app_writer') THEN
        CREATE ROLE tm_app_writer NOLOGIN;
    END IF;
END $$;

-- Okuyucu rolü sadece maskelenmiş kullanıcı görünümüne ve özet View'lara erişir (AppUsers tablosuna doğrudan erişemez)
REVOKE ALL ON "AppUsers" FROM tm_app_reader;
GRANT SELECT ON vw_masked_users, vw_task_details, vw_project_summary, vw_user_workload, vw_overdue_tasks TO tm_app_reader;

-- Yazıcı rolü tüm tablolarda CRUD ve procedure/function çalıştırma yetkisine sahiptir
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO tm_app_writer;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO tm_app_writer;
GRANT EXECUTE ON ALL PROCEDURES IN SCHEMA public TO tm_app_writer;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO tm_app_writer;
