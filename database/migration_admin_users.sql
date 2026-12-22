-- ============================================================================
-- MIGRATION: CREATED_BY TỰ THAM CHIẾU & BỎ VAI TRÒ ADMIN
-- Quản lý trung tâm (CENTER_MANAGER) là vai trò cao nhất của hệ thống.
-- Idempotent script — an toàn khi chạy nhiều lần trên Neon / Local PostgreSQL
-- ============================================================================

BEGIN;

-- 1. Khóa ngoại tự tham chiếu created_by để truy vết người tạo tài khoản nội bộ
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS created_by BIGINT REFERENCES users(id) ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS idx_users_created_by ON users(created_by);

-- 2. Bỏ vai trò ADMIN: chuyển tài khoản ADMIN cũ thành CENTER_MANAGER rồi xoá role
ALTER TABLE roles DROP CONSTRAINT IF EXISTS roles_code_check;

UPDATE users
   SET role_id    = (SELECT id FROM roles WHERE code = 'CENTER_MANAGER'),
       updated_at = NOW()
 WHERE role_id IN (SELECT id FROM roles WHERE code = 'ADMIN');

DELETE FROM roles WHERE code = 'ADMIN';

ALTER TABLE roles
    ADD CONSTRAINT roles_code_check
        CHECK (code IN ('CENTER_MANAGER', 'COACH', 'MEMBER', 'RECEPTIONIST'));

COMMIT;
