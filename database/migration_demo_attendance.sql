-- ============================================================================
-- migration_demo_attendance.sql
-- Chạy trên Neon SQL Editor (PostgreSQL).
-- Tạo dữ liệu demo điểm danh: HLV coach.lan có lớp Yoga, học viên vy.nguyen
-- đã đặt chỗ trong một buổi sắp tới → coach.lan điểm danh, vy.nguyen xem trạng thái trên UI.
-- Idempotent: chạy lại nhiều lần vẫn không lỗi, không trùng dữ liệu.
-- ============================================================================

DO $$
DECLARE
    v_coach_role_id  smallint;
    v_member_role_id smallint;
    v_coach_id       bigint;
    v_member_id      bigint;
    v_sport_id       int;
    v_room_id        int;
    v_class_id       int;
    v_plan_id        int;
    v_sub_id         bigint;
    v_session_id     bigint;
    v_now            timestamptz := now();
BEGIN
    -- ── Role IDs ─────────────────────────────────────────────────────────
    SELECT id INTO v_coach_role_id  FROM roles WHERE code = 'COACH';
    SELECT id INTO v_member_role_id FROM roles WHERE code = 'MEMBER';

    IF v_coach_role_id IS NULL OR v_member_role_id IS NULL THEN
        RAISE EXCEPTION 'Thiếu role COACH hoặc MEMBER trong bảng roles. Chạy schema trước.';
    END IF;

    -- ── Coach user: coach.lan@nexussport.vn (mật khẩu: Password@123) ─────
    INSERT INTO users (role_id, phone, email, password_hash, full_name, gender, status, created_at, updated_at)
    VALUES (
        v_coach_role_id,
        '0900000002',
        'coach.lan@nexussport.vn',
        '$2a$11$jayLPyf049M7G7OV6UDrRuMEkS5MAvFslqNdBR3NTbVgU59v1zhLi',
        'Phạm Ngọc Lan',
        'FEMALE',
        'ACTIVE',
        v_now,
        v_now
    )
    ON CONFLICT (email) DO UPDATE
        SET full_name = EXCLUDED.full_name,
            gender    = EXCLUDED.gender,
            status    = 'ACTIVE',
            updated_at = v_now;
    SELECT id INTO v_coach_id FROM users WHERE email = 'coach.lan@nexussport.vn';

    -- ── Member user: vy.nguyen@gmail.com (mật khẩu: Password@123) ────────
    INSERT INTO users (role_id, phone, email, password_hash, full_name, gender, status, created_at, updated_at)
    VALUES (
        v_member_role_id,
        '0899000001',
        'vy.nguyen@gmail.com',
        '$2a$11$jayLPyf049M7G7OV6UDrRuMEkS5MAvFslqNdBR3NTbVgU59v1zhLi',
        'Nguyễn Thị Vy',
        'FEMALE',
        'ACTIVE',
        v_now,
        v_now
    )
    ON CONFLICT (email) DO UPDATE
        SET full_name = EXCLUDED.full_name,
            gender    = EXCLUDED.gender,
            status    = 'ACTIVE',
            updated_at = v_now;
    SELECT id INTO v_member_id FROM users WHERE email = 'vy.nguyen@gmail.com';

    -- ── Hồ sơ hội viên cho Vy ────────────────────────────────────────────
    INSERT INTO member_profiles (user_id, member_code, fitness_goal, experience_level, ai_preferences, updated_at)
    VALUES (v_member_id, 'MEM' || lpad(v_member_id::text, 6, '0'), 'FLEXIBILITY', 'BEGINNER', '{}', v_now)
    ON CONFLICT (user_id) DO UPDATE
        SET member_code = EXCLUDED.member_code,
            updated_at = v_now;

    -- ── Chuyên môn HLV (idempotent) ──────────────────────────────────────
    INSERT INTO coach_profiles (user_id, bio, specialties, certifications, experience_years, updated_at)
    VALUES (v_coach_id, 'HLV Yoga & Pilates.', '["Yoga","Pilates"]', 'RYT-200', 3, v_now)
    ON CONFLICT (user_id) DO UPDATE
        SET specialties = EXCLUDED.specialties,
            updated_at = v_now;

    -- ── Môn thể thao Yoga ────────────────────────────────────────────────
    INSERT INTO sports (code, name, description, is_active, created_at)
    VALUES ('YOGA', 'Yoga', 'Yoga & Pilates', true, v_now)
    ON CONFLICT (code) DO UPDATE SET is_active = true;
    SELECT id INTO v_sport_id FROM sports WHERE code = 'YOGA';

    -- ── Phòng phòng tập ──────────────────────────────────────────────────
    INSERT INTO rooms (code, name, capacity, location, status, created_at)
    VALUES ('DEMO-P1', 'Phòng Demo 1', 20, 'Tầng 1', 'ACTIVE', v_now)
    ON CONFLICT (code) DO UPDATE SET status = 'ACTIVE';
    SELECT id INTO v_room_id FROM rooms WHERE code = 'DEMO-P1';

    -- ── Lớp Yoga Demo điểm danh ──────────────────────────────────────────
    INSERT INTO classes (code, sport_id, default_coach_id, default_room_id, name, level,
                         default_capacity, duration_minutes, schedule_pattern, description, status, created_at, updated_at)
    VALUES ('YOGA-DEMO', v_sport_id, v_coach_id, v_room_id, 'Yoga Demo điểm danh', 'ALL',
            20, 60, 'Demo', 'Lớp demo để thử điểm danh học viên.', 'ACTIVE', v_now, v_now)
    ON CONFLICT (code) DO UPDATE
        SET default_coach_id = EXCLUDED.default_coach_id,
            default_room_id  = EXCLUDED.default_room_id,
            name             = EXCLUDED.name,
            status           = 'ACTIVE',
            updated_at = v_now;
    SELECT id INTO v_class_id FROM classes WHERE code = 'YOGA-DEMO';

    -- ── Gói tập không giới hạn (dùng cho demo) ───────────────────────────
    INSERT INTO membership_plans (code, name, description, duration_days, max_classes, price, benefits, is_active, created_at, updated_at)
    VALUES ('DEMO-UNLIMITED', 'Gói Demo không giới hạn', 'Gói dùng cho tài khoản demo (không giới hạn buổi).',
            365, NULL, 0, '[]', true, v_now, v_now)
    ON CONFLICT (code) DO UPDATE SET is_active = true;
    SELECT id INTO v_plan_id FROM membership_plans WHERE code = 'DEMO-UNLIMITED';

    -- ── Buổi học sắp tới (now + 30 phút), do coach.lan dạy ───────────────
    -- Nếu đã có buổi demo chưa kết thúc thì dùng lại, không tạo trùng.
    SELECT id INTO v_session_id
    FROM class_sessions
    WHERE class_id = v_class_id AND notes = 'DEMO-ATTENDANCE' AND end_time > now()
    ORDER BY start_time
    LIMIT 1;

    IF v_session_id IS NULL THEN
        INSERT INTO class_sessions (class_id, coach_id, room_id, start_time, end_time,
                                    max_capacity, enrolled_count, status, notes, created_at, updated_at)
        VALUES (v_class_id, v_coach_id, v_room_id,
                v_now + interval '30 minutes',
                v_now + interval '90 minutes',
                20, 0, 'SCHEDULED', 'DEMO-ATTENDANCE', v_now, v_now)
        RETURNING id INTO v_session_id;
    END IF;

    -- ── Gói tập ACTIVE cho Vy ────────────────────────────────────────────
    SELECT id INTO v_sub_id
    FROM subscriptions
    WHERE member_id = v_member_id AND status = 'ACTIVE' AND end_date >= CURRENT_DATE
    ORDER BY end_date DESC
    LIMIT 1;

    IF v_sub_id IS NULL THEN
        INSERT INTO subscriptions (member_id, plan_id, start_date, end_date, remaining_classes,
                                   status, created_at, updated_at)
        VALUES (v_member_id, v_plan_id, CURRENT_DATE, CURRENT_DATE + interval '365 days',
                NULL, 'ACTIVE', v_now, v_now)
        RETURNING id INTO v_sub_id;
    END IF;

    -- ── Đặt chỗ (BOOKED) cho Vy vào buổi demo, nếu chưa có ───────────────
    SELECT id INTO v_booking_id
    FROM class_bookings
    WHERE session_id = v_session_id AND member_id = v_member_id AND status <> 'CANCELLED'
    LIMIT 1;

    IF v_booking_id IS NULL THEN
        INSERT INTO class_bookings (session_id, member_id, subscription_id, booked_by, status, booked_at)
        VALUES (v_session_id, v_member_id, v_sub_id, v_coach_id, 'BOOKED', v_now)
        RETURNING id INTO v_booking_id;
    END IF;

    -- Cập nhật sĩ số buổi học
    UPDATE class_sessions
    SET enrolled_count = (
        SELECT count(*) FROM class_bookings
        WHERE session_id = v_session_id AND status <> 'CANCELLED'
    ),
        updated_at = v_now
    WHERE id = v_session_id;

    RAISE NOTICE 'Demo attendance ready: coach_id=%, member_id=%, session_id=%, booking_id=%',
        v_coach_id, v_member_id, v_session_id, v_booking_id;
END $$;

-- ============================================================================
-- Kết quả mong đợi sau khi chạy:
-- 1. Đăng nhập coach.lan@nexussport.vn / Password@123 → Lịch dạy / Điểm danh & kết quả
--    → thấy buổi "Yoga Demo điểm danh" → bấm Điểm danh → chọn Nguyễn Thị Vy → Có mặt / Vắng.
-- 2. Đăng nhập vy.nguyen@gmail.com / Password@123 → Lịch lớp → mục "Lịch đã đặt & điểm danh"
--    → thấy badge "Đã điểm danh" hoặc "Vắng mặt" tùy vào coach.lan đã chọn.
-- ============================================================================
