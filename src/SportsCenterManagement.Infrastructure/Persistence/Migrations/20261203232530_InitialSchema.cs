using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportsCenterManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
-- ============================================================================
-- HỆ THỐNG QUẢN LÝ TRUNG TÂM THỂ THAO (SPORTS CENTER MANAGEMENT SYSTEM)
-- DBMS: PostgreSQL 15+
-- Phạm vi: Tuần 1 Core MVP (Flow 1, Flow 2, Flow 3) + Extension Hooks (Flow 4-6)
-- ============================================================================

-- Bật extension btree_gist để chống xếp trùng lịch Phòng tập và trùng lịch Coach ngay ở tầng CSDL
CREATE EXTENSION IF NOT EXISTS btree_gist;

-- Xóa các view và bảng theo thứ tự phụ thuộc nếu chạy lại từ đầu

DROP TABLE IF EXISTS support_requests CASCADE;
DROP TABLE IF EXISTS member_checkins CASCADE;
DROP TABLE IF EXISTS notifications CASCADE;
DROP TABLE IF EXISTS session_results CASCADE;
DROP TABLE IF EXISTS workout_plans CASCADE;
DROP TABLE IF EXISTS audit_logs CASCADE;
DROP TABLE IF EXISTS invoices CASCADE;
DROP TABLE IF EXISTS payments CASCADE;
DROP TABLE IF EXISTS class_bookings CASCADE;
DROP TABLE IF EXISTS class_sessions CASCADE;
DROP TABLE IF EXISTS classes CASCADE;
DROP TABLE IF EXISTS rooms CASCADE;
DROP TABLE IF EXISTS sports CASCADE;
DROP TABLE IF EXISTS subscriptions CASCADE;
DROP TABLE IF EXISTS membership_plans CASCADE;
DROP TABLE IF EXISTS coach_profiles CASCADE;
DROP TABLE IF EXISTS member_profiles CASCADE;
DROP TABLE IF EXISTS users CASCADE;
DROP TABLE IF EXISTS roles CASCADE;

-- ============================================================================
-- FLOW 1: USER, RBAC & MEMBERSHIP MANAGEMENT
-- ============================================================================

-- 1. Bảng vai trò & phân quyền RBAC tinh gọn
CREATE TABLE IF NOT EXISTS roles (
    id              SMALLSERIAL PRIMARY KEY,
    code            VARCHAR(30) NOT NULL UNIQUE
                    CHECK (code IN ('CENTER_MANAGER', 'COACH', 'MEMBER', 'RECEPTIONIST')),
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    permissions     JSONB NOT NULL DEFAULT '[]'::jsonb,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 2. Bảng tài khoản người dùng chung cho 4 vai trò
CREATE TABLE IF NOT EXISTS users (
    id              BIGSERIAL PRIMARY KEY,
    role_id         SMALLINT NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
    phone           VARCHAR(20) NOT NULL UNIQUE,
    email           VARCHAR(150) UNIQUE,
    password_hash   VARCHAR(255) NOT NULL,
    full_name       VARCHAR(120) NOT NULL,
    gender          VARCHAR(10) CHECK (gender IN ('MALE', 'FEMALE', 'OTHER')),
    date_of_birth   DATE,
    avatar_url      TEXT,
    -- NULL nếu tài khoản chưa liên kết Google Sign-In
    google_id       VARCHAR(128),
    status          VARCHAR(20) NOT NULL DEFAULT 'ACTIVE'
                    CHECK (status IN ('ACTIVE', 'INACTIVE', 'LOCKED')),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 3. Hồ sơ chuyên biệt của Hội viên (Chứa dữ liệu nền cho AI Flow 5 & 6)
CREATE TABLE IF NOT EXISTS member_profiles (
    user_id             BIGINT PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    member_code         VARCHAR(30) NOT NULL UNIQUE,
    fitness_goal        VARCHAR(50) NOT NULL DEFAULT 'GENERAL_FITNESS'
                        CHECK (fitness_goal IN ('WEIGHT_LOSS', 'MUSCLE_GAIN', 'ENDURANCE', 'FLEXIBILITY', 'REHAB', 'GENERAL_FITNESS')),
    experience_level    VARCHAR(20) NOT NULL DEFAULT 'BEGINNER'
                        CHECK (experience_level IN ('BEGINNER', 'INTERMEDIATE', 'ADVANCED')),
    height_cm           NUMERIC(5,2) CHECK (height_cm IS NULL OR (height_cm > 50 AND height_cm < 260)),
    weight_kg           NUMERIC(5,2) CHECK (weight_kg IS NULL OR (weight_kg > 20 AND weight_kg < 300)),
    medical_notes       TEXT,
    -- HOOK FLOW 5 & 6: Lưu lịch rảnh ưu tiên, giới hạn thiết bị, tóm tắt thể trạng cho AI
    ai_preferences      JSONB NOT NULL DEFAULT '{}'::jsonb,
    emergency_contact   VARCHAR(150),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 4. Hồ sơ chuyên môn của Huấn luyện viên (Coach)
CREATE TABLE IF NOT EXISTS coach_profiles (
    user_id             BIGINT PRIMARY KEY REFERENCES users(id) ON DELETE CASCADE,
    bio                 TEXT,
    specialties         JSONB NOT NULL DEFAULT '[]'::jsonb,
    certifications      TEXT,
    experience_years    SMALLINT NOT NULL DEFAULT 0 CHECK (experience_years >= 0),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 5. Danh mục Gói thành viên
CREATE TABLE IF NOT EXISTS membership_plans (
    id              SERIAL PRIMARY KEY,
    code            VARCHAR(30) NOT NULL UNIQUE,
    name            VARCHAR(120) NOT NULL,
    description     TEXT,
    duration_days   INT NOT NULL CHECK (duration_days > 0),
    -- NULL = Tập không giới hạn số buổi lớp trong thời hạn gói
    max_classes     INT CHECK (max_classes IS NULL OR max_classes > 0),
    price           NUMERIC(12,2) NOT NULL CHECK (price >= 0),
    -- HOOK FLOW 6: Danh sách quyền lợi có cấu trúc giúp AI Assistant tư vấn chính xác
    benefits        JSONB NOT NULL DEFAULT '[]'::jsonb,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 6. Hợp đồng / Lượt đăng ký & gia hạn gói tập của Hội viên
CREATE TABLE IF NOT EXISTS subscriptions (
    id                      BIGSERIAL PRIMARY KEY,
    member_id               BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    plan_id                 INT NOT NULL REFERENCES membership_plans(id) ON DELETE RESTRICT,
    source_subscription_id  BIGINT REFERENCES subscriptions(id) ON DELETE SET NULL,
    start_date              DATE NOT NULL,
    end_date                DATE NOT NULL,
    remaining_classes       INT CHECK (remaining_classes IS NULL OR remaining_classes >= 0),
    status                  VARCHAR(20) NOT NULL DEFAULT 'PENDING_PAYMENT'
                            CHECK (status IN ('PENDING_PAYMENT', 'ACTIVE', 'FROZEN', 'EXPIRED', 'CANCELLED')),
    frozen_at               DATE,
    frozen_until            DATE,
    freeze_reason           VARCHAR(255),
    created_by              BIGINT REFERENCES users(id) ON DELETE SET NULL,
    created_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_subscription_dates CHECK (end_date >= start_date)
);

-- ============================================================================
-- FLOW 2: CLASS BOOKING & SCHEDULE MANAGEMENT
-- ============================================================================

-- 7. Danh mục Bộ môn thể thao
CREATE TABLE IF NOT EXISTS sports (
    id              SERIAL PRIMARY KEY,
    code            VARCHAR(30) NOT NULL UNIQUE,
    name            VARCHAR(100) NOT NULL,
    description     TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 8. Danh mục Phòng tập / Khu vực tập luyện
CREATE TABLE IF NOT EXISTS rooms (
    id              SERIAL PRIMARY KEY,
    code            VARCHAR(30) NOT NULL UNIQUE,
    name            VARCHAR(100) NOT NULL,
    capacity        INT NOT NULL CHECK (capacity > 0),
    location        VARCHAR(150),
    status          VARCHAR(20) NOT NULL DEFAULT 'ACTIVE'
                    CHECK (status IN ('ACTIVE', 'MAINTENANCE', 'INACTIVE')),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 9. Lớp học mẫu (Class Template)
CREATE TABLE IF NOT EXISTS classes (
    id                  SERIAL PRIMARY KEY,
    code                VARCHAR(30) NOT NULL UNIQUE,
    sport_id            INT NOT NULL REFERENCES sports(id) ON DELETE RESTRICT,
    default_coach_id    BIGINT REFERENCES users(id) ON DELETE SET NULL,
    default_room_id     INT REFERENCES rooms(id) ON DELETE SET NULL,
    name                VARCHAR(150) NOT NULL,
    -- HOOK FLOW 5 & 6: Phân loại độ khó lớp để AI gợi ý đúng trình độ học viên
    level               VARCHAR(20) NOT NULL DEFAULT 'ALL'
                        CHECK (level IN ('BEGINNER', 'INTERMEDIATE', 'ADVANCED', 'ALL')),
    default_capacity    INT NOT NULL CHECK (default_capacity > 0),
    duration_minutes    INT NOT NULL CHECK (duration_minutes > 0 AND duration_minutes <= 300),
    schedule_pattern    VARCHAR(120),
    description         TEXT,
    status              VARCHAR(20) NOT NULL DEFAULT 'ACTIVE'
                        CHECK (status IN ('ACTIVE', 'INACTIVE')),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 10. Buổi học cụ thể trên lịch hoạt động (Class Session)
CREATE TABLE IF NOT EXISTS class_sessions (
    id                  BIGSERIAL PRIMARY KEY,
    class_id            INT NOT NULL REFERENCES classes(id) ON DELETE RESTRICT,
    coach_id            BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    room_id             INT NOT NULL REFERENCES rooms(id) ON DELETE RESTRICT,
    start_time          TIMESTAMPTZ NOT NULL,
    end_time            TIMESTAMPTZ NOT NULL,
    max_capacity        INT NOT NULL CHECK (max_capacity > 0),
    enrolled_count      INT NOT NULL DEFAULT 0,
    status              VARCHAR(20) NOT NULL DEFAULT 'SCHEDULED'
                        CHECK (status IN ('SCHEDULED', 'ONGOING', 'COMPLETED', 'CANCELLED')),
    -- HOOK FLOW 4 & 5: Trỏ tới giáo án buổi tập (workout_plans) ở Tuần 2 mà không cần sửa bảng
    workout_plan_id     BIGINT,
    notes               TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),

    CONSTRAINT chk_session_time CHECK (end_time > start_time),
    CONSTRAINT chk_session_capacity CHECK (enrolled_count >= 0 AND enrolled_count <= max_capacity),

    -- Chống xếp trùng phòng tập trong cùng khoảng thời gian (bỏ qua buổi đã CANCELLED)
    CONSTRAINT ex_room_schedule_overlap
        EXCLUDE USING gist (room_id WITH =, tstzrange(start_time, end_time, '[)') WITH &&)
        WHERE (status <> 'CANCELLED'),

    -- Chống xếp 1 Coach dạy 2 lớp trùng giờ nhau (bỏ qua buổi đã CANCELLED)
    CONSTRAINT ex_coach_schedule_overlap
        EXCLUDE USING gist (coach_id WITH =, tstzrange(start_time, end_time, '[)') WITH &&)
        WHERE (status <> 'CANCELLED')
);

-- 11. Lượt đặt lớp của Hội viên (Class Booking)
CREATE TABLE IF NOT EXISTS class_bookings (
    id                  BIGSERIAL PRIMARY KEY,
    session_id          BIGINT NOT NULL REFERENCES class_sessions(id) ON DELETE RESTRICT,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    subscription_id     BIGINT NOT NULL REFERENCES subscriptions(id) ON DELETE RESTRICT,
    -- Ghi nhận người thao tác đặt (chính Member hoặc Lễ tân đặt hộ tại quầy)
    booked_by           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    -- HOOK FLOW 4: ATTENDED & NO_SHOW sẵn sàng cho tính năng điểm danh buổi tập Tuần 2
    status              VARCHAR(20) NOT NULL DEFAULT 'BOOKED'
                        CHECK (status IN ('BOOKED', 'CANCELLED', 'ATTENDED', 'NO_SHOW')),
    booked_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    cancelled_at        TIMESTAMPTZ,
    cancel_reason       VARCHAR(255),
    -- HOOK FLOW 4: Thời điểm điểm danh thực tế tại lớp
    checked_in_at       TIMESTAMPTZ
);

-- Chặn đặt trùng 1 buổi học khi đang giữ chỗ, nhưng cho phép đặt lại nếu trước đó đã CANCELLED
CREATE UNIQUE INDEX IF NOT EXISTS uq_bookings_active_session_member
    ON class_bookings (session_id, member_id)
    WHERE status = 'BOOKED';

-- ============================================================================
-- FLOW 3: PAYMENT, INVOICE & REPORT MANAGEMENT
-- ============================================================================

-- 12. Giao dịch thanh toán
CREATE TABLE IF NOT EXISTS payments (
    id                  BIGSERIAL PRIMARY KEY,
    payment_code        VARCHAR(40) NOT NULL UNIQUE,
    subscription_id     BIGINT NOT NULL REFERENCES subscriptions(id) ON DELETE RESTRICT,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    -- NULL nếu thanh toán tự động qua cổng Online; lưu user_id của Lễ tân nếu thu tại quầy
    recorded_by         BIGINT REFERENCES users(id) ON DELETE SET NULL,
    amount              NUMERIC(12,2) NOT NULL CHECK (amount >= 0),
    payment_method      VARCHAR(20) NOT NULL
                        CHECK (payment_method IN ('CASH', 'BANK_TRANSFER', 'CARD_POS', 'ONLINE_GATEWAY')),
    status              VARCHAR(20) NOT NULL DEFAULT 'PENDING'
                        CHECK (status IN ('PENDING', 'PAID', 'FAILED', 'REFUNDED')),
    gateway_ref         VARCHAR(100),
    paid_at             TIMESTAMPTZ,
    note                TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 13. Hóa đơn (Đóng băng thông tin tại thời điểm xuất để phục vụ in/xuất PDF chuẩn kế toán)
CREATE TABLE IF NOT EXISTS invoices (
    id                  BIGSERIAL PRIMARY KEY,
    invoice_number      VARCHAR(40) NOT NULL UNIQUE,
    payment_id          BIGINT NOT NULL UNIQUE REFERENCES payments(id) ON DELETE RESTRICT,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    issued_by           BIGINT REFERENCES users(id) ON DELETE SET NULL,
    customer_snapshot   JSONB NOT NULL,
    line_items          JSONB NOT NULL,
    subtotal            NUMERIC(12,2) NOT NULL CHECK (subtotal >= 0),
    discount_amount     NUMERIC(12,2) NOT NULL DEFAULT 0 CHECK (discount_amount >= 0),
    total_amount        NUMERIC(12,2) NOT NULL CHECK (total_amount >= 0),
    issued_at           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT chk_invoice_total CHECK (total_amount = subtotal - discount_amount)
);

-- 14. Nhật ký thao tác hệ thống quan trọng (Audit Log cho Center Manager)
CREATE TABLE IF NOT EXISTS audit_logs (
    id                  BIGSERIAL PRIMARY KEY,
    actor_id            BIGINT REFERENCES users(id) ON DELETE SET NULL,
    action              VARCHAR(80) NOT NULL,
    entity_type         VARCHAR(50) NOT NULL,
    entity_id           VARCHAR(50) NOT NULL,
    old_values          JSONB,
    new_values          JSONB,
    ip_address          VARCHAR(45),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- 15. Điểm danh ra/vào trung tâm tại quầy Lễ tân (Member Check-in)
CREATE TABLE member_checkins (
    id                  BIGSERIAL PRIMARY KEY,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    subscription_id     BIGINT REFERENCES subscriptions(id) ON DELETE SET NULL,
    class_booking_id    BIGINT REFERENCES class_bookings(id) ON DELETE SET NULL,
    checked_in_by       BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    checkin_status      VARCHAR(20) NOT NULL DEFAULT 'ALLOWED'
                        CHECK (checkin_status IN ('ALLOWED', 'WARNING', 'DENIED')),
    warning_message     VARCHAR(255),
    checked_in_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    checked_out_at      TIMESTAMPTZ,
    note                VARCHAR(255)
);

-- 16. Yêu cầu hỗ trợ từ thành viên tại quầy (Support Requests)
CREATE TABLE support_requests (
    id                  BIGSERIAL PRIMARY KEY,
    ticket_code         VARCHAR(30) NOT NULL UNIQUE,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    created_by          BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    assigned_to         BIGINT REFERENCES users(id) ON DELETE SET NULL,
    category            VARCHAR(30) NOT NULL DEFAULT 'OTHER'
                        CHECK (category IN ('MEMBERSHIP', 'BOOKING', 'PAYMENT', 'FACILITY', 'COACH', 'OTHER')),
    priority            VARCHAR(15) NOT NULL DEFAULT 'NORMAL'
                        CHECK (priority IN ('LOW', 'NORMAL', 'HIGH', 'URGENT')),
    subject             VARCHAR(200) NOT NULL,
    description         TEXT NOT NULL,
    status              VARCHAR(20) NOT NULL DEFAULT 'PENDING'
                        CHECK (status IN ('PENDING', 'IN_PROGRESS', 'RESOLVED')),
    resolution_note     TEXT,
    resolved_at         TIMESTAMPTZ,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- ============================================================================
-- INDEXES TỐI ƯU TRA CỨU TẠI QUẦY, LỊCH HỌC & BÁO CÁO DOANH THU
-- ============================================================================

CREATE INDEX IF NOT EXISTS idx_users_role_status ON users(role_id, status);
CREATE INDEX IF NOT EXISTS idx_users_fullname_lower ON users(LOWER(full_name));
-- Unique không phân biệt hoa/thường cho email + tăng tốc truy vấn lower(email) khi đăng nhập
CREATE UNIQUE INDEX IF NOT EXISTS uq_users_email_lower ON users(LOWER(email)) WHERE email IS NOT NULL;
CREATE UNIQUE INDEX IF NOT EXISTS uq_users_google_id ON users(google_id) WHERE google_id IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_subscriptions_member_status_dates
    ON subscriptions(member_id, status, start_date, end_date);
CREATE INDEX IF NOT EXISTS idx_subscriptions_end_date_active
    ON subscriptions(end_date) WHERE status = 'ACTIVE';

CREATE INDEX IF NOT EXISTS idx_sessions_start_status ON class_sessions(start_time, status);
CREATE INDEX IF NOT EXISTS idx_sessions_coach_time ON class_sessions(coach_id, start_time);
CREATE INDEX IF NOT EXISTS idx_sessions_class_time ON class_sessions(class_id, start_time);

CREATE INDEX IF NOT EXISTS idx_bookings_member_status ON class_bookings(member_id, status, booked_at DESC);
CREATE INDEX IF NOT EXISTS idx_bookings_session_status ON class_bookings(session_id, status);

CREATE INDEX IF NOT EXISTS idx_payments_paid_at_status ON payments(paid_at, status) WHERE status = 'PAID';
CREATE INDEX IF NOT EXISTS idx_payments_member_created ON payments(member_id, created_at DESC);

CREATE INDEX IF NOT EXISTS idx_audit_logs_created_at ON audit_logs(created_at DESC);
CREATE INDEX IF NOT EXISTS idx_audit_logs_entity ON audit_logs(entity_type, entity_id);

CREATE INDEX idx_member_profiles_code_lower ON member_profiles(LOWER(member_code));
CREATE INDEX idx_member_checkins_checked_in_at ON member_checkins(checked_in_at DESC);
CREATE INDEX idx_member_checkins_member_date ON member_checkins(member_id, checked_in_at DESC);
CREATE INDEX idx_support_requests_status_priority ON support_requests(status, priority, created_at DESC);
CREATE INDEX idx_support_requests_member ON support_requests(member_id, created_at DESC);

-- ============================================================================
-- REPORTING VIEWS (DÙNG NGAY CHO DASHBOARD CỦA CENTER MANAGER Ở FLOW 3)
-- ============================================================================

-- View 1: Doanh thu theo ngày và phương thức thanh toán
CREATE OR REPLACE VIEW vw_daily_revenue AS
SELECT
    DATE(paid_at AT TIME ZONE 'Asia/Ho_Chi_Minh') AS report_date,
    payment_method,
    COUNT(id) AS transaction_count,
    SUM(amount) AS gross_revenue
FROM payments
WHERE status = 'PAID' AND paid_at IS NOT NULL
GROUP BY DATE(paid_at AT TIME ZONE 'Asia/Ho_Chi_Minh'), payment_method;

-- View 2: Tình trạng đăng ký lớp & Tỷ lệ lấp đầy (Fill Rate %)
CREATE OR REPLACE VIEW vw_class_occupancy AS
SELECT
    cs.id AS session_id,
    c.code AS class_code,
    c.name AS class_name,
    s.name AS sport_name,
    u.full_name AS coach_name,
    r.name AS room_name,
    cs.start_time,
    cs.end_time,
    cs.status AS session_status,
    cs.enrolled_count,
    cs.max_capacity,
    ROUND((cs.enrolled_count::numeric / cs.max_capacity) * 100, 2) AS fill_rate_percent
FROM class_sessions cs
JOIN classes c ON c.id = cs.class_id
JOIN sports s ON s.id = c.sport_id
JOIN users u ON u.id = cs.coach_id
JOIN rooms r ON r.id = cs.room_id;

-- View 3: Thống kê hội viên & gói thành viên đang hoạt động
CREATE OR REPLACE VIEW vw_membership_overview AS
SELECT
    mp.code AS plan_code,
    mp.name AS plan_name,
    COUNT(sub.id) FILTER (WHERE sub.status = 'ACTIVE') AS active_subscriptions,
    COUNT(sub.id) FILTER (WHERE sub.status = 'EXPIRED') AS expired_subscriptions,
    COUNT(sub.id) FILTER (WHERE sub.status = 'PENDING_PAYMENT') AS pending_subscriptions
FROM membership_plans mp
LEFT JOIN subscriptions sub ON sub.plan_id = mp.id
GROUP BY mp.id, mp.code, mp.name;

CREATE TABLE IF NOT EXISTS workout_plans (
    id              BIGSERIAL PRIMARY KEY,
    coach_id        BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    member_id       BIGINT REFERENCES users(id) ON DELETE SET NULL,
    class_id        INT REFERENCES classes(id) ON DELETE SET NULL,
    title           VARCHAR(150) NOT NULL,
    description     VARCHAR(1000),
    exercises       JSONB NOT NULL DEFAULT '[]'::jsonb,
    start_date      DATE,
    end_date        DATE,
    status          VARCHAR(20) NOT NULL DEFAULT 'DRAFT'
                    CHECK (status IN ('DRAFT', 'ACTIVE', 'COMPLETED', 'ARCHIVED')),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_workout_plans_coach_id  ON workout_plans (coach_id);
CREATE INDEX IF NOT EXISTS idx_workout_plans_member_id ON workout_plans (member_id);
CREATE INDEX IF NOT EXISTS idx_workout_plans_class_id  ON workout_plans (class_id);
CREATE INDEX IF NOT EXISTS idx_workout_plans_status    ON workout_plans (status);

CREATE TABLE IF NOT EXISTS session_results (
    id                  BIGSERIAL PRIMARY KEY,
    session_id          BIGINT NOT NULL REFERENCES class_sessions(id) ON DELETE CASCADE,
    member_id           BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    coach_id            BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
    attendance_status   VARCHAR(20) NOT NULL DEFAULT 'ATTENDED'
                        CHECK (attendance_status IN ('BOOKED', 'CANCELLED', 'ATTENDED', 'NO_SHOW')),
    performance_score   INT CHECK (performance_score IS NULL OR (performance_score BETWEEN 1 AND 5)),
    coach_feedback      VARCHAR(1000),
    progress_note       VARCHAR(1000),
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE UNIQUE INDEX IF NOT EXISTS uq_session_results_session_member ON session_results (session_id, member_id);
CREATE INDEX IF NOT EXISTS idx_session_results_member_id ON session_results (member_id);

CREATE TABLE IF NOT EXISTS notifications (
    id              BIGSERIAL PRIMARY KEY,
    user_id         BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    created_by      BIGINT REFERENCES users(id) ON DELETE SET NULL,
    title           VARCHAR(200) NOT NULL,
    message         VARCHAR(1000) NOT NULL,
    type            VARCHAR(30) NOT NULL DEFAULT 'GENERAL'
                    CHECK (type IN ('GENERAL', 'REMINDER', 'SCHEDULE_CHANGE')),
    related_url     VARCHAR(500),
    is_read         BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    read_at         TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS idx_notifications_user_id ON notifications (user_id);
CREATE INDEX IF NOT EXISTS idx_notifications_user_is_read ON notifications (user_id, is_read);
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP VIEW IF EXISTS vw_membership_overview;
DROP VIEW IF EXISTS vw_class_occupancy;
DROP VIEW IF EXISTS vw_daily_revenue;
DROP TABLE IF EXISTS notifications CASCADE;
DROP TABLE IF EXISTS session_results CASCADE;
DROP TABLE IF EXISTS workout_plans CASCADE;
DROP TABLE IF EXISTS audit_logs CASCADE;
DROP TABLE IF EXISTS invoices CASCADE;
DROP TABLE IF EXISTS payments CASCADE;
DROP TABLE IF EXISTS class_bookings CASCADE;
DROP TABLE IF EXISTS class_sessions CASCADE;
DROP TABLE IF EXISTS classes CASCADE;
DROP TABLE IF EXISTS rooms CASCADE;
DROP TABLE IF EXISTS sports CASCADE;
DROP TABLE IF EXISTS subscriptions CASCADE;
DROP TABLE IF EXISTS membership_plans CASCADE;
DROP TABLE IF EXISTS coach_profiles CASCADE;
DROP TABLE IF EXISTS member_profiles CASCADE;
DROP TABLE IF EXISTS users CASCADE;
DROP TABLE IF EXISTS roles CASCADE;
");
        }
    }
}
