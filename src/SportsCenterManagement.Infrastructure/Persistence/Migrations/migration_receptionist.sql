-- ============================================================================
-- MIGRATION: RECEPTIONIST MODULE (CHECK-IN, SUPPORT REQUESTS, SUBSCRIPTION FREEZE)
-- Idempotent script — an toàn khi chạy nhiều lần trên Neon / Local PostgreSQL
-- ============================================================================

BEGIN;

-- 1. Mở rộng bảng subscriptions: hỗ trợ trạng thái FROZEN (bảo lưu gói tập)
ALTER TABLE subscriptions
    DROP CONSTRAINT IF EXISTS subscriptions_status_check;

ALTER TABLE subscriptions
    ADD COLUMN IF NOT EXISTS frozen_at      DATE,
    ADD COLUMN IF NOT EXISTS frozen_until   DATE,
    ADD COLUMN IF NOT EXISTS freeze_reason  VARCHAR(255);

ALTER TABLE subscriptions
    ADD CONSTRAINT subscriptions_status_check
        CHECK (status IN ('PENDING_PAYMENT', 'ACTIVE', 'FROZEN', 'EXPIRED', 'CANCELLED'));

-- 2. Index tìm kiếm nhanh mã thành viên (member_code) không phân biệt hoa thường
CREATE INDEX IF NOT EXISTS idx_member_profiles_code_lower
    ON member_profiles (LOWER(member_code));

-- 3. Bảng điểm danh ra/vào trung tâm tại quầy Lễ tân (member_checkins)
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

CREATE INDEX IF NOT EXISTS idx_member_checkins_checked_in_at
    ON member_checkins (checked_in_at DESC);

CREATE INDEX IF NOT EXISTS idx_member_checkins_member_date
    ON member_checkins (member_id, checked_in_at DESC);

-- 4. Bảng yêu cầu hỗ trợ từ thành viên (support_requests)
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

CREATE INDEX IF NOT EXISTS idx_support_requests_status_priority
    ON support_requests (status, priority, created_at DESC);

CREATE INDEX IF NOT EXISTS idx_support_requests_member
    ON support_requests (member_id, created_at DESC);

COMMIT;
