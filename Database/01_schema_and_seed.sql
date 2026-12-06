-- ============================================================================
-- TaskManagerApp - PostgreSQL Veritabanı Şeması ve Başlangıç Verileri
-- Ders: Veritabanı Yönetimi + İleri Web Programlama
-- Kapsam: 8 Varlık (3NF), Constraint'ler, Index'ler, 5 View, 2+ UDF,
--         3 Stored Procedure, Yetkilendirme & Veri Maskeleme, Seed Data
-- ============================================================================

-- Temiz kurulum için (sırayla drop)
DROP VIEW IF EXISTS vw_masked_users CASCADE;
DROP VIEW IF EXISTS vw_overdue_tasks CASCADE;
DROP VIEW IF EXISTS vw_user_workload CASCADE;
DROP VIEW IF EXISTS vw_project_summary CASCADE;
DROP VIEW IF EXISTS vw_task_details CASCADE;

DROP PROCEDURE IF EXISTS sp_delete_task(INT, VARCHAR);
DROP PROCEDURE IF EXISTS sp_update_task_status(INT, VARCHAR, VARCHAR);
DROP PROCEDURE IF EXISTS sp_create_task(VARCHAR, TEXT, INT, VARCHAR, VARCHAR, INT, TIMESTAMP, INT, VARCHAR, INT);

DROP FUNCTION IF EXISTS fn_project_completion_rate(INT);
DROP FUNCTION IF EXISTS fn_mask_email(TEXT);

DROP TABLE IF EXISTS activity_logs CASCADE;
DROP TABLE IF EXISTS project_notes CASCADE;
DROP TABLE IF EXISTS task_notes CASCADE;
DROP TABLE IF EXISTS tasks CASCADE;
DROP TABLE IF EXISTS project_members CASCADE;
DROP TABLE IF EXISTS projects CASCADE;
DROP TABLE IF EXISTS app_users CASCADE;
DROP TABLE IF EXISTS departments CASCADE;

-- ============================================================================
-- 1. VARLIKLAR (8 Adet Tablo - 3NF Normalizasyon)
-- ============================================================================

-- Varlık 1: Departmanlar (1NF-3NF için kullanıcı departmanları normalize edildi)
CREATE TABLE departments (
    id          SERIAL PRIMARY KEY,
    name        VARCHAR(80) NOT NULL UNIQUE,
    description VARCHAR(250) NOT NULL DEFAULT ''
);

-- Varlık 2: Kullanıcılar
CREATE TABLE app_users (
    id              SERIAL PRIMARY KEY,
    full_name       VARCHAR(120) NOT NULL,
    username        VARCHAR(60)  NOT NULL UNIQUE,
    email           VARCHAR(150) NOT NULL UNIQUE,
    password_hash   VARCHAR(200) NOT NULL,
    role            VARCHAR(30)  NOT NULL DEFAULT 'Developer',
    avatar_initials VARCHAR(5)   NOT NULL DEFAULT 'UU',
    avatar_color    VARCHAR(20)  NOT NULL DEFAULT '#7C3AED',
    department_id   INT          NOT NULL REFERENCES departments(id) ON DELETE RESTRICT,
    joined_date     TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    is_online       BOOLEAN      NOT NULL DEFAULT FALSE,

    CONSTRAINT chk_user_role CHECK (role IN ('Admin', 'ProjectManager', 'Developer', 'Designer', 'Viewer')),
    CONSTRAINT chk_user_email CHECK (email LIKE '%@%.%')
);

-- Varlık 3: Projeler
CREATE TABLE projects (
    id            SERIAL PRIMARY KEY,
    name          VARCHAR(150) NOT NULL UNIQUE,
    description   TEXT         NOT NULL DEFAULT '',
    color         VARCHAR(20)  NOT NULL DEFAULT '#7C3AED',
    icon          VARCHAR(16)  NOT NULL DEFAULT '📁',
    owner_user_id INT          NOT NULL REFERENCES app_users(id) ON DELETE RESTRICT,
    start_date    TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    end_date      TIMESTAMP    NOT NULL,

    CONSTRAINT chk_project_dates CHECK (end_date >= start_date)
);

-- Varlık 4: Proje Üyeleri (N:M ilişki tablosu)
CREATE TABLE project_members (
    id         SERIAL PRIMARY KEY,
    project_id INT NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
    user_id    INT NOT NULL REFERENCES app_users(id) ON DELETE CASCADE,
    joined_at  TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT uq_project_member UNIQUE (project_id, user_id)
);

-- Varlık 5: Görevler
CREATE TABLE tasks (
    id               SERIAL PRIMARY KEY,
    title            VARCHAR(200) NOT NULL,
    description      TEXT         NOT NULL DEFAULT '',
    assignee_user_id INT          NULL REFERENCES app_users(id) ON DELETE SET NULL,
    status           VARCHAR(20)  NOT NULL DEFAULT 'Todo',
    priority         VARCHAR(20)  NOT NULL DEFAULT 'Medium',
    progress         INT          NOT NULL DEFAULT 0,
    due_date         TIMESTAMP    NOT NULL,
    created_at       TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    project_id       INT          NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
    tags             VARCHAR(250) NOT NULL DEFAULT '',
    estimated_hours  INT          NOT NULL DEFAULT 0,
    logged_hours     INT          NOT NULL DEFAULT 0,

    CONSTRAINT chk_task_status   CHECK (status IN ('Todo', 'InProgress', 'Review', 'Done')),
    CONSTRAINT chk_task_priority CHECK (priority IN ('Low', 'Medium', 'High', 'Urgent')),
    CONSTRAINT chk_task_progress CHECK (progress BETWEEN 0 AND 100),
    CONSTRAINT chk_task_hours    CHECK (estimated_hours >= 0 AND logged_hours >= 0)
);

-- Varlık 6: Görev Notları
CREATE TABLE task_notes (
    id             SERIAL PRIMARY KEY,
    task_id        INT          NOT NULL REFERENCES tasks(id) ON DELETE CASCADE,
    author_user_id INT          NULL REFERENCES app_users(id) ON DELETE SET NULL,
    author_name    VARCHAR(120) NOT NULL,
    content        TEXT         NOT NULL,
    created_at     TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT chk_task_note_len CHECK (char_length(trim(content)) >= 1)
);

-- Varlık 7: Proje Notları
CREATE TABLE project_notes (
    id             SERIAL PRIMARY KEY,
    project_id     INT          NOT NULL REFERENCES projects(id) ON DELETE CASCADE,
    author_user_id INT          NULL REFERENCES app_users(id) ON DELETE SET NULL,
    author_name    VARCHAR(120) NOT NULL,
    title          VARCHAR(150) NOT NULL,
    content        TEXT         NOT NULL,
    category       VARCHAR(50)  NOT NULL DEFAULT 'General',
    created_at     TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- Varlık 8: Canlı İşlem Logları (Ekleme / Güncelleme / Silme denetim tablosu)
CREATE TABLE activity_logs (
    id          SERIAL PRIMARY KEY,
    entity_type VARCHAR(40)  NOT NULL,
    entity_id   INT          NOT NULL,
    action_type VARCHAR(20)  NOT NULL,
    actor_name  VARCHAR(120) NOT NULL,
    summary     TEXT         NOT NULL,
    created_at  TIMESTAMP    NOT NULL DEFAULT CURRENT_TIMESTAMP,

    CONSTRAINT chk_log_action CHECK (action_type IN ('INSERT', 'UPDATE', 'DELETE'))
);

-- ============================================================================
-- 2. SORGU PERFORMANSI İÇİN INDEX STRATEJİLERİ
-- ============================================================================
CREATE INDEX idx_tasks_project_id   ON tasks(project_id);
CREATE INDEX idx_tasks_assignee_id  ON tasks(assignee_user_id);
CREATE INDEX idx_tasks_status       ON tasks(status);
CREATE INDEX idx_tasks_due_date     ON tasks(due_date);
CREATE INDEX idx_task_notes_task_id ON task_notes(task_id);
CREATE INDEX idx_logs_created_at    ON activity_logs(created_at DESC);

-- Partial Index: Sadece tamamlanmamış acil/yüksek öncelikli görevleri hızlı bulmak için
CREATE INDEX idx_tasks_active_priority
    ON tasks(priority, due_date)
    WHERE status <> 'Done';

-- ============================================================================
-- 3. KULLANICI TANIMLI FONKSİYONLAR (UDF - 2 Adet)
-- ============================================================================

-- Fonksiyon 1: E-posta Maskeleme (Veri Gizliliği & Maskeleme)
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

-- Fonksiyon 2: Proje Tamamlanma Yüzdesi Hesaplama
CREATE OR REPLACE FUNCTION fn_project_completion_rate(p_project_id INT)
RETURNS NUMERIC(5,2)
LANGUAGE plpgsql
STABLE
AS $$
DECLARE
    v_total INT;
    v_done  INT;
BEGIN
    SELECT COUNT(*), COUNT(*) FILTER (WHERE status = 'Done')
      INTO v_total, v_done
      FROM tasks
     WHERE project_id = p_project_id;

    IF v_total = 0 THEN
        RETURN 0.00;
    END IF;

    RETURN ROUND((v_done::NUMERIC / v_total::NUMERIC) * 100, 2);
END;
$$;

-- ============================================================================
-- 4. VIEW'LAR (5 Adet)
-- ============================================================================

-- View 1: Görevlerin proje ve atanan kişi bilgileriyle birleşik görünümü
CREATE OR REPLACE VIEW vw_task_details AS
SELECT
    t.id,
    t.title,
    t.description,
    t.assignee_user_id,
    COALESCE(u.full_name, 'Atanmamış') AS assignee_name,
    COALESCE(u.avatar_initials, '--')  AS assignee_avatar,
    t.status,
    t.priority,
    t.progress,
    t.due_date,
    t.created_at,
    t.project_id,
    p.name AS project_name,
    t.tags,
    t.estimated_hours,
    t.logged_hours
FROM tasks t
JOIN projects p ON p.id = t.project_id
LEFT JOIN app_users u ON u.id = t.assignee_user_id;

-- View 2: Proje bazlı görev ve tamamlanma özeti
CREATE OR REPLACE VIEW vw_project_summary AS
SELECT
    p.id,
    p.name,
    p.description,
    p.color,
    p.icon,
    owner_u.full_name AS owner_name,
    p.start_date,
    p.end_date,
    COUNT(DISTINCT t.id) AS total_tasks,
    COUNT(DISTINCT t.id) FILTER (WHERE t.status = 'Done') AS completed_tasks,
    COUNT(DISTINCT pm.user_id) AS member_count,
    fn_project_completion_rate(p.id) AS completion_rate
FROM projects p
JOIN app_users owner_u ON owner_u.id = p.owner_user_id
LEFT JOIN tasks t ON t.project_id = p.id
LEFT JOIN project_members pm ON pm.project_id = p.id
GROUP BY p.id, owner_u.full_name;

-- View 3: Kullanıcı iş yükü ve performans istatistikleri
CREATE OR REPLACE VIEW vw_user_workload AS
SELECT
    u.id,
    u.full_name,
    u.username,
    u.role,
    d.name AS department_name,
    u.is_online,
    COUNT(t.id) FILTER (WHERE t.status = 'Done') AS tasks_completed,
    COUNT(t.id) FILTER (WHERE t.status = 'InProgress') AS tasks_in_progress,
    COALESCE(SUM(t.logged_hours), 0) AS total_logged_hours
FROM app_users u
JOIN departments d ON d.id = u.department_id
LEFT JOIN tasks t ON t.assignee_user_id = u.id
GROUP BY u.id, d.name;

-- View 4: Gecikmiş veya acil aktif görevler
CREATE OR REPLACE VIEW vw_overdue_tasks AS
SELECT
    t.id,
    t.title,
    p.name AS project_name,
    COALESCE(u.full_name, 'Atanmamış') AS assignee_name,
    t.status,
    t.priority,
    t.due_date
FROM tasks t
JOIN projects p ON p.id = t.project_id
LEFT JOIN app_users u ON u.id = t.assignee_user_id
WHERE t.status <> 'Done'
  AND (t.due_date < CURRENT_TIMESTAMP OR t.priority = 'Urgent');

-- View 5: Maskelenmiş kullanıcı görünümü (Hassas veri koruması)
CREATE OR REPLACE VIEW vw_masked_users AS
SELECT
    u.id,
    u.full_name,
    u.username,
    fn_mask_email(u.email) AS masked_email,
    u.role,
    d.name AS department_name,
    u.avatar_initials,
    u.avatar_color,
    u.joined_date,
    u.is_online
FROM app_users u
JOIN departments d ON d.id = u.department_id;

-- ============================================================================
-- 5. STORED PROCEDURE'LER (3 Adet)
-- ============================================================================

-- SP 1: Yeni Görev Ekleme + Loglama
CREATE OR REPLACE PROCEDURE sp_create_task(
    p_title           VARCHAR,
    p_description     TEXT,
    p_assignee_id     INT,
    p_status          VARCHAR,
    p_priority        VARCHAR,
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
    INSERT INTO tasks (
        title, description, assignee_user_id, status, priority,
        progress, due_date, project_id, tags, estimated_hours, logged_hours
    )
    VALUES (
        p_title, COALESCE(p_description, ''), NULLIF(p_assignee_id, 0),
        COALESCE(p_status, 'Todo'), COALESCE(p_priority, 'Medium'),
        COALESCE(p_progress, 0), p_due_date, p_project_id,
        COALESCE(p_tags, ''), COALESCE(p_estimated_hours, 0), 0
    )
    RETURNING id INTO p_new_id;

    INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary)
    VALUES ('Task', p_new_id, 'INSERT', p_actor_name, 'Yeni görev eklendi: ' || p_title);
END;
$$;

-- SP 2: Görev Durumu Güncelleme + Otomatik Not + Loglama
CREATE OR REPLACE PROCEDURE sp_update_task_status(
    p_task_id    INT,
    p_new_status VARCHAR,
    p_updated_by VARCHAR
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_old_status VARCHAR;
    v_title      VARCHAR;
BEGIN
    SELECT status, title INTO v_old_status, v_title
      FROM tasks
     WHERE id = p_task_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Görev bulunamadı (ID: %)', p_task_id;
    END IF;

    UPDATE tasks
       SET status = p_new_status,
           progress = CASE WHEN p_new_status = 'Done' THEN 100 ELSE progress END
     WHERE id = p_task_id;

    INSERT INTO task_notes (task_id, author_name, content)
    VALUES (p_task_id, p_updated_by, 'Durum güncellendi: ' || v_old_status || ' -> ' || p_new_status);

    INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary)
    VALUES ('Task', p_task_id, 'UPDATE', p_updated_by,
            'Görev durumu güncellendi (' || v_title || '): ' || v_old_status || ' -> ' || p_new_status);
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
    SELECT title INTO v_title FROM tasks WHERE id = p_task_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Silinecek görev bulunamadı (ID: %)', p_task_id;
    END IF;

    INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary)
    VALUES ('Task', p_task_id, 'DELETE', p_deleted_by, 'Görev silindi: ' || v_title);

    DELETE FROM tasks WHERE id = p_task_id;
END;
$$;

-- ============================================================================
-- 6. YETKİLENDİRME VE ROL TANIMLARI
-- ============================================================================
DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tm_app_reader') THEN
        CREATE ROLE tm_app_reader NOLOGIN;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'tm_app_writer') THEN
        CREATE ROLE tm_app_writer NOLOGIN;
    END IF;
END $$;

-- Okuyucu rolü sadece maskelenmiş kullanıcı görünümüne ve genel görünümlere erişir
GRANT SELECT ON vw_masked_users, vw_task_details, vw_project_summary, vw_user_workload, vw_overdue_tasks TO tm_app_reader;

-- Yazıcı rolü tüm tablolarda CRUD ve procedure çalıştırma yetkisine sahiptir
GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO tm_app_writer;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO tm_app_writer;
GRANT EXECUTE ON ALL PROCEDURES IN SCHEMA public TO tm_app_writer;
GRANT EXECUTE ON ALL FUNCTIONS IN SCHEMA public TO tm_app_writer;

-- ============================================================================
-- 7. BAŞLANGIÇ VERİLERİ (SEED DATA)
-- ============================================================================
INSERT INTO departments (id, name, description) VALUES
(1, 'Engineering', 'Yazılım geliştirme ve altyapı ekibi'),
(2, 'Product',     'Ürün yönetimi ve iş analizi ekibi'),
(3, 'Design',      'UI/UX ve görsel tasarım ekibi');

INSERT INTO app_users (id, full_name, username, email, password_hash, role, avatar_initials, avatar_color, department_id, joined_date, is_online) VALUES
(1, 'Berkay Özdalı', 'berkay', 'berkay@taskmanager.io', 'admin123', 'Admin',          'BÖ', '#7C3AED', 1, '2024-01-10', TRUE),
(2, 'Ayşe Kara',     'ayse',   'ayse@taskmanager.io',   'user123',  'ProjectManager', 'AK', '#EC4899', 2, '2024-02-15', TRUE),
(3, 'Can Demir',     'can',    'can@taskmanager.io',    'user123',  'Developer',      'CD', '#06B6D4', 1, '2024-03-20', FALSE),
(4, 'Zeynep Arslan', 'zeynep', 'zeynep@taskmanager.io', 'user123',  'Designer',       'ZA', '#F59E0B', 3, '2024-04-05', TRUE);

INSERT INTO projects (id, name, description, color, icon, owner_user_id, start_date, end_date) VALUES
(1, 'TaskManager UI Redesign', 'Tam kapsamlı UI/UX yenileme projesi',   '#7C3AED', '🎨', 1, '2026-09-01', '2026-12-31'),
(2, 'E-Commerce Backend',      'Yüksek performanslı backend servisleri', '#06B6D4', '⚡', 3, '2026-08-15', '2027-02-28'),
(3, 'Mobile App v2',           'iOS ve Android için yeni sürüm',         '#F59E0B', '📱', 4, '2026-10-01', '2027-03-31');

INSERT INTO project_members (project_id, user_id) VALUES
(1, 1), (1, 2), (1, 3), (1, 4),
(2, 3), (2, 1), (2, 2),
(3, 4), (3, 1), (3, 2);

INSERT INTO tasks (id, title, description, assignee_user_id, status, priority, progress, due_date, created_at, project_id, tags, estimated_hours, logged_hours) VALUES
(1, 'Login sayfası tasarımı',    'Kullanıcı dostu, modern ve şık bir giriş ekranı tasarla.',                   4, 'Done',       'High',   100, '2026-10-05', '2026-09-10', 1, 'Design,UI',             8,  7),
(2, 'Dashboard bileşenleri',     'İstatistik kartları, grafik alanları ve proje özet widget''larını oluştur.', 3, 'InProgress', 'High',   65,  '2026-10-20', '2026-09-15', 1, 'Frontend,Components',   16, 10),
(3, 'API endpoint''leri yaz',    'Task CRUD, proje yönetim ve kullanıcı yetkilendirme endpoint''leri.',        1, 'InProgress', 'Urgent', 50,  '2026-10-25', '2026-09-20', 2, 'Backend,API',           24, 12),
(4, 'Responsive test & QA',      'Tüm ekran boyutlarında (320px - 4K) responsive testler yap.',                2, 'Review',     'Medium', 80,  '2026-10-15', '2026-09-25', 1, 'QA,Testing',            12, 9),
(5, 'Veritabanı şeması tasarımı','PostgreSQL için normalize edilmiş veritabanı şeması ve migration''lar.',    3, 'Done',       'High',   100, '2026-09-30', '2026-09-01', 2, 'Database,Backend',      10, 11),
(6, 'Mobile wireframes',         'iOS ve Android için temel ekran wireframe''leri hazırla.',                   4, 'InProgress', 'Medium', 35,  '2026-11-10', '2026-10-02', 3, 'Design,Mobile',         20, 7),
(7, 'Performans optimizasyonu',  'Sayfa yükleme sürelerini azalt, lazy loading ve caching uygula.',           1, 'Todo',       'Low',    0,   '2026-11-30', '2026-10-08', 1, 'Performance,Frontend',  8,  0),
(8, 'Kullanıcı bildirim sistemi','E-posta ve uygulama içi bildirimler için altyapı kur.',                      2, 'Todo',       'Medium', 0,   '2026-11-15', '2026-10-08', 2, 'Backend,Notifications', 14, 0);

INSERT INTO task_notes (id, task_id, author_user_id, author_name, content, created_at) VALUES
(1, 1, 4, 'Zeynep Arslan', 'Figma prototype hazır, onay bekleniyor.', '2026-09-12'),
(2, 2, 3, 'Can Demir',     'Sidebar tamamlandı, içerik alanı üzerinde çalışılıyor.', '2026-10-01'),
(3, 3, 1, 'Berkay Özdalı', 'Auth ve Task endpoint''leri tamam, Project endpoint''leri yazılıyor.', '2026-10-05');

INSERT INTO project_notes (id, project_id, author_user_id, author_name, title, content, category, created_at) VALUES
(1, 1, 1, 'Berkay Özdalı', 'Tasarım Kararları', 'Dark mode öncelikli olacak. Accent rengi #7C3AED olarak belirlendi.', 'Design', '2026-09-05'),
(2, 1, 2, 'Ayşe Kara',     'Sprint 1 Notları',  'Login sayfası, sidebar ve dashboard tamamlandı.', 'Sprint', '2026-09-20'),
(3, 1, 3, 'Can Demir',     'Teknik Borçlar',    'PostgreSQL entegrasyonu tamamlandı.', 'Technical', '2026-10-01'),
(4, 2, 3, 'Can Demir',     'Mimari Karar',      '.NET 10 ve PostgreSQL kullanılacak. Index ve View stratejileri uygulandı.', 'Technical', '2026-08-20');

INSERT INTO activity_logs (entity_type, entity_id, action_type, actor_name, summary) VALUES
('System', 0, 'INSERT', 'Sistem', 'PostgreSQL veritabanı ve başlangıç verileri oluşturuldu.');

-- Sequence'leri mevcut max ID'lere eşitle
SELECT setval('departments_id_seq',   (SELECT COALESCE(MAX(id), 1) FROM departments));
SELECT setval('app_users_id_seq',     (SELECT COALESCE(MAX(id), 1) FROM app_users));
SELECT setval('projects_id_seq',      (SELECT COALESCE(MAX(id), 1) FROM projects));
SELECT setval('project_members_id_seq',(SELECT COALESCE(MAX(id), 1) FROM project_members));
SELECT setval('tasks_id_seq',         (SELECT COALESCE(MAX(id), 1) FROM tasks));
SELECT setval('task_notes_id_seq',    (SELECT COALESCE(MAX(id), 1) FROM task_notes));
SELECT setval('project_notes_id_seq', (SELECT COALESCE(MAX(id), 1) FROM project_notes));
SELECT setval('activity_logs_id_seq', (SELECT COALESCE(MAX(id), 1) FROM activity_logs));
