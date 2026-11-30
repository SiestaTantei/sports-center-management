-- ============================================================================
-- DỮ LIỆU MẪU CHUẨN NGHIỆP VỤ (SEED DATA) — NEXUS SPORTS CENTER
-- Chạy ngay sau file schema.sql trên PostgreSQL 15+
-- Mật khẩu mẫu giả lập bcrypt cho toàn bộ tài khoản demo: Password@123
-- ============================================================================

BEGIN;

-- 1. ROLES & RBAC PERMISSIONS
INSERT INTO roles (id, code, name, description, permissions) VALUES
(1, 'CENTER_MANAGER', 'Quản lý Trung tâm', 'Toàn quyền cấu hình trung tâm, nhân sự, gói tập, lịch học và xem báo cáo',
 '["user:read","user:write","rbac:manage","plan:manage","class:manage","session:manage","booking:manage","payment:read","report:view","audit:view"]'::jsonb),
(2, 'RECEPTIONIST', 'Nhân viên Lễ tân', 'Nghiệp vụ quầy: tạo hội viên, đăng ký/gia hạn gói, thu tiền, in hóa đơn, hỗ trợ đặt/hủy lớp',
 '["member:read","member:write","subscription:write","booking:manage","payment:write","invoice:print"]'::jsonb),
(3, 'COACH', 'Huấn luyện viên', 'Xem lịch dạy, danh sách lớp phụ trách và hồ sơ mục tiêu tập luyện của học viên',
 '["schedule:read_own","roster:read","member_fitness:read"]'::jsonb),
(4, 'MEMBER', 'Học viên / Thành viên', 'Tự quản lý hồ sơ, mua/gia hạn gói tập, đặt/hủy lớp học và xem hóa đơn cá nhân',
 '["profile:manage_own","plan:read","subscription:create_own","booking:manage_own","invoice:read_own"]'::jsonb);

-- 2. USERS (1 Manager, 2 Receptionists, 3 Coaches, 4 Members)
INSERT INTO users (id, role_id, phone, email, password_hash, full_name, gender, date_of_birth, status) VALUES
-- Quản lý
(1, 1, '0901000001', 'manager@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Nguyễn Minh Quân', 'MALE', '1988-04-12', 'ACTIVE'),
-- Lễ tân
(2, 2, '0901000002', 'reception1@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Trần Thu Hà', 'FEMALE', '1999-08-20', 'ACTIVE'),
(3, 2, '0901000003', 'reception2@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Lê Quốc Bảo', 'MALE', '2000-01-15', 'ACTIVE'),
-- Huấn luyện viên (Coach)
(4, 3, '0902000001', 'coach.lan@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Phạm Ngọc Lan', 'FEMALE', '1994-05-10', 'ACTIVE'),
(5, 3, '0902000002', 'coach.tuan@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Hoàng Anh Tuấn', 'MALE', '1992-11-03', 'ACTIVE'),
(6, 3, '0902000003', 'coach.khoa@nexussport.vn', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Đặng Đăng Khoa', 'MALE', '1995-07-22', 'ACTIVE'),
-- Hội viên (Member)
(7, 4, '0913000001', 'vy.nguyen@gmail.com', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Nguyễn Thảo Vy', 'FEMALE', '1998-03-18', 'ACTIVE'),
(8, 4, '0913000002', 'hung.pham@gmail.com', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Phạm Gia Hưng', 'MALE', '1996-09-25', 'ACTIVE'),
(9, 4, '0913000003', 'mai.le@gmail.com', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Lê Phương Mai', 'FEMALE', '2001-12-05', 'ACTIVE'),
(10, 4, '0913000004', 'nam.vu@gmail.com', '$2b$10$N9qo8uLOickgx2ZMRZoMyeIjZAgcfl7p92ldGxad68LJZdL17lhWy', 'Vũ Hải Nam', 'MALE', '1990-06-30', 'ACTIVE');

-- 3. COACH PROFILES
INSERT INTO coach_profiles (user_id, bio, specialties, certifications, experience_years) VALUES
(4, 'Chuyên gia Yoga phục hồi và Pilates định hình tư thế.', '["Yoga","Pilates","Mobility"]'::jsonb, 'RYT-500 Yoga Alliance, Stott Pilates Level 2', 7),
(5, 'HLV thể lực cường độ cao, giảm mỡ và tăng sức bền tim mạch.', '["HIIT","Functional Training","Strength"]'::jsonb, 'NASM-CPT, CrossFit Level 1', 8),
(6, 'Cựu VĐV Boxing bán chuyên, chuyên dạy kỹ thuật đấm bốc và phản xạ.', '["Boxing","Kickfit","Cardio Conditioning"]'::jsonb, 'Chứng chỉ HLV Liên đoàn Quyền Anh VN', 5);

-- 4. MEMBER PROFILES (Bao gồm dữ liệu đầu vào giàu ngữ cảnh cho AI Flow 5 & 6)
INSERT INTO member_profiles (user_id, member_code, fitness_goal, experience_level, height_cm, weight_kg, medical_notes, ai_preferences, emergency_contact) VALUES
(7, 'MEM-2026-0001', 'WEIGHT_LOSS', 'BEGINNER', 160.00, 62.50, 'Đau mỏi cổ vai gáy nhẹ do ngồi văn phòng nhiều',
 '{"preferred_days":["MON","WED","FRI"],"preferred_time":"EVENING","avoid_high_impact_knee":false,"target_weight_kg":54}'::jsonb, 'Nguyễn Văn Bình (Bố) - 0909123456'),
(8, 'MEM-2026-0002', 'MUSCLE_GAIN', 'INTERMEDIATE', 175.00, 68.00, 'Không có tiền sử chấn thương',
 '{"preferred_days":["TUE","THU","SAT"],"preferred_time":"MORNING","equipment_access":"FULL_GYM","target_weight_kg":74}'::jsonb, 'Phạm Thị Hoa (Vợ) - 0909234567'),
(9, 'MEM-2026-0003', 'REHAB', 'BEGINNER', 158.00, 50.00, 'Căng cơ lưng dưới nhẹ, cần tránh bài gập lưng nặng',
 '{"preferred_days":["TUE","THU","SUN"],"preferred_time":"EVENING","avoid_exercises":["Deadlift","Heavy Barbell Squat"]}'::jsonb, 'Lê Minh Tâm (Anh) - 0909345678'),
(10, 'MEM-2026-0004', 'ENDURANCE', 'ADVANCED', 172.00, 70.50, 'Sức khỏe tốt, đang chuẩn bị giải chạy Half Marathon',
 '{"preferred_days":["MON","WED","FRI","SAT"],"preferred_time":"MORNING","cardio_focus":true}'::jsonb, 'Vũ Thu Trang (Chị) - 0909456789');

-- 5. MEMBERSHIP PLANS
INSERT INTO membership_plans (id, code, name, description, duration_days, max_classes, price, benefits, is_active) VALUES
(1, 'BASIC-1M-12S', 'Gói Cơ Bản 1 Tháng (12 Buổi)', 'Phù hợp người mới bắt đầu, tham gia tối đa 12 buổi lớp nhóm trong 30 ngày.',
 30, 12, 900000.00,
 '["Tối đa 12 buổi lớp học nhóm","Sử dụng tủ đồ tiêu chuẩn","Miễn phí nước lọc tại quầy"]'::jsonb, TRUE),
(2, 'UNLIMITED-1M', 'Gói Không Giới Hạn 1 Tháng', 'Tập luyện và đặt mọi lớp học không giới hạn số buổi trong 30 ngày.',
 30, NULL, 1400000.00,
 '["Đặt lớp không giới hạn số buổi","Tất cả bộ môn Yoga, HIIT, Boxing, Pilates","Khăn tập miễn phí mỗi buổi"]'::jsonb, TRUE),
(3, 'GOLD-3M', 'Gói Vàng 3 Tháng (Unlimited)', 'Tiết kiệm 20% chi phí, không giới hạn lớp học trong 90 ngày.',
 90, NULL, 3360000.00,
 '["Đặt lớp không giới hạn 90 ngày","Đo chỉ số InBody miễn phí hàng tháng","Ưu tiên giữ chỗ lớp khung giờ vàng"]'::jsonb, TRUE),
(4, 'DIAMOND-12M', 'Gói Kim Cương 12 Tháng VIP', 'Trải nghiệm trọn năm toàn bộ dịch vụ trung tâm kèm tủ đồ cá nhân.',
 365, NULL, 10800000.00,
 '["Không giới hạn toàn bộ lớp học 365 ngày","Tủ đồ VIP cố định","Tặng 2 buổi tư vấn lộ trình 1-1 cùng HLV trưởng"]'::jsonb, TRUE);

-- 6. SUBSCRIPTIONS (Bao gồm gói đã hết hạn, gói gia hạn nối tiếp, gói đang active, gói chờ thanh toán)
INSERT INTO subscriptions (id, member_id, plan_id, source_subscription_id, start_date, end_date, remaining_classes, status, created_by, created_at) VALUES
-- Member 7 (Thảo Vy): Gói tháng 10 đã hết hạn -> Gia hạn lên gói GOLD-3M đang ACTIVE
(1, 7, 1, NULL, '2026-10-25', '2026-11-23', 0, 'EXPIRED', 2, '2026-10-25 09:00:00+07'),
(2, 7, 3, 1,    '2026-11-24', '2027-02-21', NULL, 'ACTIVE', 7, '2026-11-23 20:15:00+07'),
-- Member 8 (Gia Hưng): Gói BASIC 12 buổi đang ACTIVE (còn 10 buổi sau khi đã đặt 2 buổi)
(3, 8, 1, NULL, '2026-11-15', '2026-12-14', 10, 'ACTIVE', 2, '2026-11-15 10:30:00+07'),
-- Member 9 (Phương Mai): Gói cũ đã EXPIRED (dùng để test kịch bản chặn đặt lớp do hết hạn gói!)
(4, 9, 1, NULL, '2026-10-01', '2026-10-30', 3, 'EXPIRED', 3, '2026-10-01 17:00:00+07'),
-- Member 10 (Hải Nam): Vừa tạo đơn mua gói UNLIMITED-1M online, đang PENDING_PAYMENT
(5, 10, 2, NULL, '2026-11-30', '2026-12-29', NULL, 'PENDING_PAYMENT', 10, '2026-11-30 08:00:00+07');

-- 7. SPORTS
INSERT INTO sports (id, code, name, description, is_active) VALUES
(1, 'YOGA', 'Yoga & Thiền Phục Hồi', 'Cân bằng hơi thở, tăng độ dẻo dai và giảm căng thẳng cơ xương khớp.', TRUE),
(2, 'HIIT', 'HIIT & Functional Fitness', 'Đốt mỡ cường độ cao ngắt quãng và phát triển sức mạnh toàn thân.', TRUE),
(3, 'BOXING', 'Boxing & Kickfit', 'Rèn luyện phản xạ, sức bền tim mạch và giải tỏa năng lượng.', TRUE),
(4, 'PILATES', 'Core Pilates', 'Tập trung nhóm cơ lõi (core), cải thiện tư thế và bảo vệ cột sống.', TRUE);

-- 8. ROOMS
INSERT INTO rooms (id, code, name, capacity, location, status) VALUES
(1, 'STUDIO-A', 'Studio Yoga Ánh Dương', 20, 'Tầng 2 - Khu Đông', 'ACTIVE'),
(2, 'FUNC-B', 'Khu Functional & HIIT Arena', 25, 'Tầng 1 - Khu Trung Tâm', 'ACTIVE'),
(3, 'RING-C', 'Sàn Boxing Pro', 16, 'Tầng 1 - Khu Tây', 'ACTIVE'),
(4, 'PILATES-D', 'Phòng Pilates Reformer', 12, 'Tầng 3 - Khu Yên Tĩnh', 'ACTIVE');

-- 9. CLASSES (Lớp học mẫu)
INSERT INTO classes (id, code, sport_id, default_coach_id, default_room_id, name, level, default_capacity, duration_minutes, schedule_pattern, description, status) VALUES
(1, 'YOGA-MORN-BEG', 1, 4, 1, 'Hatha Yoga Sáng Cơ Bản', 'BEGINNER', 20, 60, 'T2, T4, T6 - 06:30', 'Khởi động ngày mới nhẹ nhàng, mở khớp vai và lưng.', 'ACTIVE'),
(2, 'HIIT-BURN-INT', 2, 5, 2, 'HIIT Đốt Mỡ Toàn Thân', 'INTERMEDIATE', 20, 45, 'T2, T4, T6 - 18:00', 'Chuỗi bài tập Tabata & Kettlebell đốt 500-700 kcal/buổi.', 'ACTIVE'),
(3, 'BOX-FUND-ALL', 3, 6, 3, 'Boxing Phản Xạ & Đỡ Đòn', 'ALL', 14, 60, 'T3, T5, T7 - 18:30', 'Kỹ thuật di chuyển chân (footwork), đòn thẳng và bao cát.', 'ACTIVE'),
(4, 'PILA-CORE-BEG', 4, 4, 4, 'Pilates Phục Hồi Cột Sống', 'BEGINNER', 10, 60, 'T3, T5 - 17:30', 'Tăng sức mạnh cơ bụng sâu, giảm đau mỏi thắt lưng.', 'ACTIVE');

-- 10. CLASS SESSIONS (Lịch buổi học cụ thể quanh mốc thời gian hiện tại 30/11/2026 - đầu tháng 12/2026)
INSERT INTO class_sessions (id, class_id, coach_id, room_id, start_time, end_time, max_capacity, enrolled_count, status, notes) VALUES
-- Buổi đã hoàn thành hôm qua (phục vụ báo cáo tỷ lệ lấp đầy lịch sử)
(1, 1, 4, 1, '2026-11-27 06:30:00+07', '2026-11-27 07:30:00+07', 20, 2, 'COMPLETED', 'Lớp sáng thứ 6 diễn ra tốt'),
(2, 2, 5, 2, '2026-11-27 18:00:00+07', '2026-11-27 18:45:00+07', 20, 1, 'COMPLETED', 'Bài tập mạch vòng 6 trạm'),
-- Buổi tối nay & các ngày tới (SCHEDULED)
(3, 2, 5, 2, '2026-11-30 18:00:00+07', '2026-11-30 18:45:00+07', 20, 2, 'SCHEDULED', 'Nhắc học viên mang giày đế bằng'),
(4, 3, 6, 3, '2026-12-01 18:30:00+07', '2026-12-01 19:30:00+07', 14, 1, 'SCHEDULED', 'Có găng mượn tại quầy lễ tân'),
(5, 4, 4, 4, '2026-12-01 17:30:00+07', '2026-12-01 18:30:00+07', 10, 1, 'SCHEDULED', 'Ưu tiên học viên mới tập core'),
(6, 1, 4, 1, '2026-12-02 06:30:00+07', '2026-12-02 07:30:00+07', 20, 0, 'SCHEDULED', 'Buổi sáng thứ 4'),
-- Buổi đã hủy do bảo trì đột xuất (minh họa trạng thái CANCELLED không khóa phòng)
(7, 3, 6, 3, '2026-12-03 18:30:00+07', '2026-12-03 19:30:00+07', 14, 0, 'CANCELLED', 'Tạm nghỉ vệ sinh thảm sàn Boxing');

-- 11. CLASS BOOKINGS
INSERT INTO class_bookings (id, session_id, member_id, subscription_id, booked_by, status, booked_at, cancelled_at, cancel_reason, checked_in_at) VALUES
-- Buổi quá khứ (COMPLETED)
(1, 1, 7, 2, 7, 'ATTENDED', '2026-11-26 20:00:00+07', NULL, NULL, '2026-11-27 06:22:00+07'),
(2, 1, 8, 3, 2, 'ATTENDED', '2026-11-26 15:00:00+07', NULL, NULL, '2026-11-27 06:25:00+07'),
(3, 2, 7, 2, 7, 'ATTENDED', '2026-11-26 21:00:00+07', NULL, NULL, '2026-11-27 17:50:00+07'),
-- Buổi sắp tới (BOOKED)
(4, 3, 7, 2, 7, 'BOOKED',   '2026-11-29 09:30:00+07', NULL, NULL, NULL),
-- Lễ tân Trần Thu Hà (id=2) đặt hộ tại quầy cho hội viên Gia Hưng (id=8)
(5, 3, 8, 3, 2, 'BOOKED',   '2026-11-29 14:10:00+07', NULL, NULL, NULL),
(6, 4, 8, 3, 8, 'BOOKED',   '2026-11-29 16:00:00+07', NULL, NULL, NULL),
-- Kịch bản thực tế: Thảo Vy từng hủy lớp Pilates (id=7) rồi đặt lại thành công (id=8) nhờ Partial Unique Index!
(7, 5, 7, 2, 7, 'CANCELLED','2026-11-28 10:00:00+07', '2026-11-28 18:00:00+07', 'Bận họp đột xuất công ty', NULL),
(8, 5, 7, 2, 7, 'BOOKED',   '2026-11-29 19:00:00+07', NULL, NULL, NULL);

-- 12. PAYMENTS
INSERT INTO payments (id, payment_code, subscription_id, member_id, recorded_by, amount, payment_method, status, gateway_ref, paid_at, note, created_at) VALUES
(1, 'PAY-202610-0001', 1, 7, 2,    900000.00,  'CASH',           'PAID',    NULL,             '2026-10-25 09:05:00+07', 'Thu tiền mặt tại quầy Lễ tân 1', '2026-10-25 09:00:00+07'),
(2, 'PAY-202611-0002', 2, 7, NULL, 3360000.00, 'ONLINE_GATEWAY', 'PAID',    'VNPAY-88392011', '2026-11-23 20:17:12+07', 'Gia hạn online qua cổng thanh toán', '2026-11-23 20:15:00+07'),
(3, 'PAY-202611-0003', 3, 8, 2,    900000.00,  'CARD_POS',       'PAID',    'POS-VCB-551209', '2026-11-15 10:33:00+07', 'Quẹt thẻ tại quầy', '2026-11-15 10:30:00+07'),
(4, 'PAY-202610-0004', 4, 9, 3,    900000.00,  'BANK_TRANSFER',  'PAID',    'FT26274910234',  '2026-10-01 17:04:00+07', 'Chuyển khoản QR tại quầy', '2026-10-01 17:00:00+07'),
(5, 'PAY-202611-0005', 5, 10, NULL,1400000.00, 'ONLINE_GATEWAY', 'PENDING', NULL,             NULL,                     'Đang chờ hội viên quét QR thanh toán', '2026-11-30 08:00:00+07');

-- 13. INVOICES (Chỉ phát hành cho các giao dịch đã PAID)
INSERT INTO invoices (id, invoice_number, payment_id, member_id, issued_by, customer_snapshot, line_items, subtotal, discount_amount, total_amount, issued_at) VALUES
(1, 'INV-202610-0001', 1, 7, 2,
 '{"full_name":"Nguyễn Thảo Vy","phone":"0913000001","member_code":"MEM-2026-0001"}'::jsonb,
 '[{"plan_code":"BASIC-1M-12S","plan_name":"Gói Cơ Bản 1 Tháng (12 Buổi)","duration_days":30,"unit_price":900000,"qty":1}]'::jsonb,
 900000.00, 0.00, 900000.00, '2026-10-25 09:05:05+07'),
(2, 'INV-202611-0002', 2, 7, NULL,
 '{"full_name":"Nguyễn Thảo Vy","phone":"0913000001","member_code":"MEM-2026-0001"}'::jsonb,
 '[{"plan_code":"GOLD-3M","plan_name":"Gói Vàng 3 Tháng (Unlimited)","duration_days":90,"unit_price":3360000,"qty":1}]'::jsonb,
 3360000.00, 0.00, 3360000.00, '2026-11-23 20:17:15+07'),
(3, 'INV-202611-0003', 3, 8, 2,
 '{"full_name":"Phạm Gia Hưng","phone":"0913000002","member_code":"MEM-2026-0002"}'::jsonb,
 '[{"plan_code":"BASIC-1M-12S","plan_name":"Gói Cơ Bản 1 Tháng (12 Buổi)","duration_days":30,"unit_price":900000,"qty":1}]'::jsonb,
 900000.00, 0.00, 900000.00, '2026-11-15 10:33:10+07'),
(4, 'INV-202610-0004', 4, 9, 3,
 '{"full_name":"Lê Phương Mai","phone":"0913000003","member_code":"MEM-2026-0003"}'::jsonb,
 '[{"plan_code":"BASIC-1M-12S","plan_name":"Gói Cơ Bản 1 Tháng (12 Buổi)","duration_days":30,"unit_price":900000,"qty":1}]'::jsonb,
 900000.00, 0.00, 900000.00, '2026-10-01 17:04:10+07');

-- 14. AUDIT LOGS
INSERT INTO audit_logs (id, actor_id, action, entity_type, entity_id, old_values, new_values, ip_address, created_at) VALUES
(1, 1, 'PLAN_PRICE_CONFIGURED', 'membership_plans', '3',
 '{"price":3600000}'::jsonb, '{"price":3360000,"note":"Ưu đãi gói Quý"}'::jsonb, '10.0.1.10', '2026-11-01 08:30:00+07'),
(2, 2, 'COUNTER_PAYMENT_CONFIRMED', 'payments', '3',
 '{"status":"PENDING"}'::jsonb, '{"status":"PAID","payment_method":"CARD_POS","invoice":"INV-202611-0003"}'::jsonb, '10.0.1.25', '2026-11-15 10:33:10+07'),
(3, 7, 'ONLINE_PAYMENT_CONFIRMED', 'payments', '2',
 '{"status":"PENDING"}'::jsonb, '{"status":"PAID","gateway_ref":"VNPAY-88392011"}'::jsonb, '113.161.72.18', '2026-11-23 20:17:15+07'),
(4, 2, 'COUNTER_BOOKING_CREATED', 'class_bookings', '5',
 NULL, '{"session_id":3,"member_id":8,"booked_by_receptionist":2}'::jsonb, '10.0.1.25', '2026-11-29 14:10:00+07'),
(5, 1, 'CLASS_SESSION_CANCELLED', 'class_sessions', '7',
 '{"status":"SCHEDULED"}'::jsonb, '{"status":"CANCELLED","reason":"Vệ sinh thảm sàn Boxing"}'::jsonb, '10.0.1.10', '2026-11-29 17:00:00+07');

-- ============================================================================
-- ĐỒNG BỘ LẠI SEQUENCE CHO TOÀN BỘ BẢNG DÙNG SERIAL / BIGSERIAL
-- (Đảm bảo khi Backend gọi INSERT mới không bị lỗi duplicate key PK!)
-- ============================================================================
SELECT setval(pg_get_serial_sequence('roles', 'id'), COALESCE((SELECT MAX(id) FROM roles), 1));
SELECT setval(pg_get_serial_sequence('users', 'id'), COALESCE((SELECT MAX(id) FROM users), 1));
SELECT setval(pg_get_serial_sequence('membership_plans', 'id'), COALESCE((SELECT MAX(id) FROM membership_plans), 1));
SELECT setval(pg_get_serial_sequence('subscriptions', 'id'), COALESCE((SELECT MAX(id) FROM subscriptions), 1));
SELECT setval(pg_get_serial_sequence('sports', 'id'), COALESCE((SELECT MAX(id) FROM sports), 1));
SELECT setval(pg_get_serial_sequence('rooms', 'id'), COALESCE((SELECT MAX(id) FROM rooms), 1));
SELECT setval(pg_get_serial_sequence('classes', 'id'), COALESCE((SELECT MAX(id) FROM classes), 1));
SELECT setval(pg_get_serial_sequence('class_sessions', 'id'), COALESCE((SELECT MAX(id) FROM class_sessions), 1));
SELECT setval(pg_get_serial_sequence('class_bookings', 'id'), COALESCE((SELECT MAX(id) FROM class_bookings), 1));
SELECT setval(pg_get_serial_sequence('payments', 'id'), COALESCE((SELECT MAX(id) FROM payments), 1));
SELECT setval(pg_get_serial_sequence('invoices', 'id'), COALESCE((SELECT MAX(id) FROM invoices), 1));
SELECT setval(pg_get_serial_sequence('audit_logs', 'id'), COALESCE((SELECT MAX(id) FROM audit_logs), 1));

COMMIT;
