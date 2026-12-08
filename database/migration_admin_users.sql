-- ============================================================================
-- MIGRATION: SYSTEM ADMIN ROLE, SELF-REFERENCING CREATED_BY & SUPER ADMIN SEED
-- Idempotent script — an toàn khi chạy nhiều lần trên Neon / Local PostgreSQL
-- ============================================================================

BEGIN;

-- 1. Mở rộng ràng buộc CHECK trên bảng roles để thêm vai trò 'ADMIN'
ALTER TABLE roles DROP CONSTRAINT IF EXISTS roles_code_check;
ALTER TABLE roles
    ADD CONSTRAINT roles_code_check
        CHECK (code IN ('ADMIN', 'CENTER_MANAGER', 'COACH', 'MEMBER', 'RECEPTIONIST'));

-- 2. Bổ sung khóa ngoại tự tham chiếu created_by trên bảng users để truy vết Admin khởi tạo
ALTER TABLE users
    ADD COLUMN IF NOT EXISTS created_by BIGINT REFERENCES users(id) ON DELETE SET NULL;

CREATE INDEX IF NOT EXISTS idx_users_created_by ON users(created_by);

-- 3. Seed vai trò ADMIN (id = 5)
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

-- 4. Seed tài khoản Super Admin gốc (Mật khẩu: Password@123, created_by = NULL)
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

COMMIT;
