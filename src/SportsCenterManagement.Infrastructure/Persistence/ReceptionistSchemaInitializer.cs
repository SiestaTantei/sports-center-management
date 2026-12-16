using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace SportsCenterManagement.Infrastructure.Persistence;

/// <summary>
/// Tự động cập nhật idempotent các cột/bảng bổ sung của module Lễ tân (FROZEN, Check-in, Support Requests)
/// để cả môi trường Neon PostgreSQL dùng chung lẫn Docker volume cũ đều hoạt động ngay không cần chạy tay SQL.
/// </summary>
public static class ReceptionistSchemaInitializer
{
    private const string Sql = """
        ALTER TABLE subscriptions DROP CONSTRAINT IF EXISTS subscriptions_status_check;
        ALTER TABLE subscriptions
            ADD COLUMN IF NOT EXISTS frozen_at      DATE,
            ADD COLUMN IF NOT EXISTS frozen_until   DATE,
            ADD COLUMN IF NOT EXISTS freeze_reason  VARCHAR(255);
        ALTER TABLE subscriptions
            ADD CONSTRAINT subscriptions_status_check
                CHECK (status IN ('PENDING_PAYMENT', 'ACTIVE', 'FROZEN', 'EXPIRED', 'CANCELLED'));

        CREATE INDEX IF NOT EXISTS idx_member_profiles_code_lower
            ON member_profiles (LOWER(member_code));

        CREATE TABLE IF NOT EXISTS member_checkins (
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
        CREATE INDEX IF NOT EXISTS idx_member_checkins_checked_in_at ON member_checkins (checked_in_at DESC);
        CREATE INDEX IF NOT EXISTS idx_member_checkins_member_date ON member_checkins (member_id, checked_in_at DESC);

        CREATE TABLE IF NOT EXISTS support_requests (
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
        CREATE INDEX IF NOT EXISTS idx_support_requests_status_priority ON support_requests (status, priority, created_at DESC);
        CREATE INDEX IF NOT EXISTS idx_support_requests_member ON support_requests (member_id, created_at DESC);

        CREATE TABLE IF NOT EXISTS notifications (
            id          BIGSERIAL PRIMARY KEY,
            user_id     BIGINT NOT NULL REFERENCES users(id) ON DELETE CASCADE,
            created_by  BIGINT REFERENCES users(id) ON DELETE SET NULL,
            title       VARCHAR(200) NOT NULL,
            message     VARCHAR(1000) NOT NULL,
            type        VARCHAR(30) NOT NULL DEFAULT 'GENERAL',
            related_url VARCHAR(500),
            is_read     BOOLEAN NOT NULL DEFAULT FALSE,
            created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            read_at     TIMESTAMPTZ
        );
        CREATE INDEX IF NOT EXISTS idx_notifications_user_id ON notifications(user_id);
        CREATE INDEX IF NOT EXISTS idx_notifications_user_is_read ON notifications(user_id, is_read);

        CREATE TABLE IF NOT EXISTS workout_plans (
            id          BIGSERIAL PRIMARY KEY,
            coach_id    BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            member_id   BIGINT REFERENCES users(id) ON DELETE SET NULL,
            class_id    INT REFERENCES classes(id) ON DELETE SET NULL,
            title       VARCHAR(150) NOT NULL,
            description VARCHAR(1000),
            exercises   JSONB NOT NULL DEFAULT '[]'::jsonb,
            start_date  DATE,
            end_date    DATE,
            status      VARCHAR(20) NOT NULL DEFAULT 'DRAFT',
            created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            updated_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        CREATE INDEX IF NOT EXISTS idx_workout_plans_coach_id ON workout_plans(coach_id);
        CREATE INDEX IF NOT EXISTS idx_workout_plans_member_id ON workout_plans(member_id);
        CREATE INDEX IF NOT EXISTS idx_workout_plans_class_id ON workout_plans(class_id);
        CREATE INDEX IF NOT EXISTS idx_workout_plans_status ON workout_plans(status);

        CREATE TABLE IF NOT EXISTS session_results (
            id                BIGSERIAL PRIMARY KEY,
            session_id        BIGINT NOT NULL REFERENCES class_sessions(id) ON DELETE CASCADE,
            member_id         BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            coach_id          BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            attendance_status VARCHAR(20) NOT NULL DEFAULT 'ATTENDED',
            performance_score INT,
            coach_feedback    VARCHAR(1000),
            progress_note     VARCHAR(1000),
            created_at        TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            updated_at        TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        CREATE UNIQUE INDEX IF NOT EXISTS uq_session_results_session_member ON session_results(session_id, member_id);
        CREATE INDEX IF NOT EXISTS idx_session_results_member_id ON session_results(member_id);

        -- Điểm danh HLV theo buổi dạy. Bản nháp cũ (theo ngày, không có session_id) ⇒ bỏ để tạo lại đúng cấu trúc.
        DO $$
        BEGIN
            IF EXISTS (SELECT 1 FROM information_schema.tables WHERE table_name = 'coach_attendances')
               AND NOT EXISTS (SELECT 1 FROM information_schema.columns
                               WHERE table_name = 'coach_attendances' AND column_name = 'session_id') THEN
                DROP TABLE coach_attendances;
            END IF;
        END $$;

        CREATE TABLE IF NOT EXISTS coach_attendances (
            id            BIGSERIAL PRIMARY KEY,
            session_id    BIGINT NOT NULL REFERENCES class_sessions(id) ON DELETE CASCADE,
            coach_id      BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            status        VARCHAR(20) NOT NULL CHECK (status IN ('PRESENT', 'LATE', 'ABSENT')),
            checked_in_at TIMESTAMPTZ,
            recorded_by   BIGINT NOT NULL REFERENCES users(id) ON DELETE RESTRICT,
            note          VARCHAR(255),
            created_at    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
            updated_at    TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        CREATE UNIQUE INDEX IF NOT EXISTS uq_coach_attendances_session ON coach_attendances(session_id);
        CREATE INDEX IF NOT EXISTS idx_coach_attendances_coach_id ON coach_attendances(coach_id);

        ALTER TABLE roles DROP CONSTRAINT IF EXISTS roles_code_check;
        ALTER TABLE roles
            ADD CONSTRAINT roles_code_check
                CHECK (code IN ('ADMIN', 'CENTER_MANAGER', 'COACH', 'MEMBER', 'RECEPTIONIST'));

        ALTER TABLE users
            ADD COLUMN IF NOT EXISTS created_by BIGINT REFERENCES users(id) ON DELETE SET NULL;
        CREATE INDEX IF NOT EXISTS idx_users_created_by ON users(created_by);

        INSERT INTO roles (id, code, name, description, permissions)
        VALUES (
            5,
            'ADMIN',
            'Quản trị viên hệ thống',
            'Quản trị tối cao: tạo & quản lý tài khoản nội bộ (Admin, Manager, Coach, Receptionist) và phân quyền hệ thống',
            '["admin:users:read", "admin:users:create", "admin:users:status", "audit:read"]'::jsonb
        )
        ON CONFLICT (code) DO NOTHING;

        SELECT setval(pg_get_serial_sequence('roles', 'id'), GREATEST((SELECT MAX(id) FROM roles), 5));

        INSERT INTO users (role_id, phone, email, password_hash, full_name, gender, status, created_by)
        VALUES (
            (SELECT id FROM roles WHERE code = 'ADMIN'),
            '0900000000',
            'admin@nexussport.vn',
            '$2a$11$jayLPyf049M7G7OV6UDrRuMEkS5MAvFslqNdBR3NTbVgU59v1zhLi',
            'System Super Admin',
            'MALE',
            'ACTIVE',
            NULL
        )
        ON CONFLICT (email) DO NOTHING;
        """;

    public static async Task EnsureSchemaAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        await db.Database.ExecuteSqlRawAsync(Sql, ct);
    }
}
