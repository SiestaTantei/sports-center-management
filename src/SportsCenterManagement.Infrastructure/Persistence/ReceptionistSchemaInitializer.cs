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

        -- Mua gói lần 2+: phân biệt gói đầu / gia hạn / nâng cấp + số buổi chuyển từ gói trước.
        ALTER TABLE subscriptions
            ADD COLUMN IF NOT EXISTS purchase_type VARCHAR(20)
                CHECK (purchase_type IS NULL OR purchase_type IN ('NEW', 'RENEW', 'UPGRADE')),
            ADD COLUMN IF NOT EXISTS carried_over_classes INT NOT NULL DEFAULT 0
                CHECK (carried_over_classes >= 0);

        -- Thông tin gói tại lúc mua: tiền khấu trừ khi nâng cấp / chuyển buổi tính theo giá trị đã bán,
        -- không theo giá hiện tại của gói (Quản lý đổi giá sau khi bán không làm sai số tiền).
        ALTER TABLE subscriptions
            ADD COLUMN IF NOT EXISTS plan_price         NUMERIC(12,2) CHECK (plan_price IS NULL OR plan_price >= 0),
            ADD COLUMN IF NOT EXISTS plan_max_classes   INT,
            ADD COLUMN IF NOT EXISTS plan_duration_days INT;

        -- Hoàn tiền theo phần chưa dùng: số tiền thực hoàn có thể nhỏ hơn số đã thanh toán.
        -- Giao dịch đã hoàn trước khi có cột này là hoàn đủ 100%.
        ALTER TABLE payments
            ADD COLUMN IF NOT EXISTS refunded_amount NUMERIC(12,2)
                CHECK (refunded_amount IS NULL OR (refunded_amount >= 0 AND refunded_amount <= amount));
        UPDATE payments SET refunded_amount = amount
         WHERE status = 'REFUNDED' AND refunded_amount IS NULL;

        -- Tổng số ngày đã bảo lưu của gói (giới hạn số ngày bảo lưu tối đa mỗi gói).
        ALTER TABLE subscriptions
            ADD COLUMN IF NOT EXISTS frozen_days_used INT NOT NULL DEFAULT 0 CHECK (frozen_days_used >= 0);

        -- Bù cho gói cũ từ hoá đơn (hoá đơn đã "đóng băng" giá, số buổi, số ngày lúc mua).
        UPDATE subscriptions s
           SET plan_price         = i.subtotal,
               plan_max_classes   = NULLIF(i.line_items -> 0 ->> 'max_classes', '')::INT,
               plan_duration_days = NULLIF(i.line_items -> 0 ->> 'duration_days', '')::INT
          FROM payments p
          JOIN invoices i ON i.payment_id = p.id
         WHERE p.subscription_id = s.id
           AND s.plan_price IS NULL;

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
            subscription_id     BIGINT REFERENCES subscriptions(id) ON DELETE SET NULL,
            payment_id          BIGINT REFERENCES payments(id) ON DELETE SET NULL,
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
        ALTER TABLE support_requests
            ADD COLUMN IF NOT EXISTS subscription_id BIGINT REFERENCES subscriptions(id) ON DELETE SET NULL,
            ADD COLUMN IF NOT EXISTS payment_id      BIGINT REFERENCES payments(id) ON DELETE SET NULL;

        -- Hành trình/timeline của đơn thanh toán (tạo đơn → thanh toán → hoàn/huỷ…).
        -- Dùng cho tra cứu lịch sử theo mã giao dịch (/payments/by-code/PAY-.../timeline).
        CREATE TABLE IF NOT EXISTS payment_events (
            id              BIGINT GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
            payment_id      BIGINT NOT NULL REFERENCES payments(id) ON DELETE CASCADE,
            previous_status VARCHAR(20),
            status          VARCHAR(20) NOT NULL,
            action          VARCHAR(60) NOT NULL,
            amount          NUMERIC(12,2),
            note            TEXT,
            actor_id        BIGINT,
            created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        CREATE INDEX IF NOT EXISTS idx_payment_events_payment ON payment_events (payment_id, created_at);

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

        ALTER TABLE users
            ADD COLUMN IF NOT EXISTS created_by BIGINT REFERENCES users(id) ON DELETE SET NULL;
        CREATE INDEX IF NOT EXISTS idx_users_created_by ON users(created_by);

        -- Bỏ vai trò ADMIN: Quản lý trung tâm là vai trò cao nhất. Tài khoản ADMIN cũ
        -- (VD admin@nexussport.vn) được chuyển thành CENTER_MANAGER để vẫn đăng nhập được.
        UPDATE users
           SET role_id    = (SELECT id FROM roles WHERE code = 'CENTER_MANAGER'),
               updated_at = NOW()
         WHERE role_id IN (SELECT id FROM roles WHERE code = 'ADMIN');
        DELETE FROM roles WHERE code = 'ADMIN';

        ALTER TABLE roles
            ADD CONSTRAINT roles_code_check
                CHECK (code IN ('CENTER_MANAGER', 'COACH', 'MEMBER', 'RECEPTIONIST'));
        """;

    public static async Task EnsureSchemaAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SportsCenterDbContext>();
        // Dùng overload nhận IEnumerable để EF không chạy String.Format trên câu SQL
        // (tránh lỗi khi SQL có ký tự { } ví dụ trong comment/JSON).
        await db.Database.ExecuteSqlRawAsync(Sql, Array.Empty<object>(), ct);
    }
}
