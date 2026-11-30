# Giải thích Chi tiết Thiết kế Cơ sở Dữ liệu (`database/README.md`)

Tài liệu này giải thích lý do đằng sau từng quyết định thiết kế bảng trong `schema.sql` để các thành viên Backend nắm vững cách truy vấn và xử lý giao dịch (transaction).

---

## 1. Tại sao chọn đúng 14 bảng cho Tuần 1?

Mục tiêu Tuần 1 là **code xong toàn bộ Flow 1–3 trong 7 ngày** nhưng kiến trúc phải vững như sản phẩm thật:

| Nhóm nghiệp vụ | Các bảng | Giải thích quyết định tinh gọn |
| :--- | :--- | :--- |
| **Định danh & Phân quyền** | `roles`, `users`, `member_profiles`, `coach_profiles` | - Gom chung đăng nhập (`phone`, `email`, `password_hash`) vào `users` để thống nhất JWT Auth.<br>- Tách `member_profiles` và `coach_profiles` (quan hệ 1–1) để bảng `users` không bị rác các cột `NULL` (cân nặng, chiều cao, chứng chỉ HLV).<br>- Dùng `roles.permissions` kiểu `JSONB` thay vì tách 3 bảng `permissions` / `role_permissions` rườm rà, vừa đáp ứng chức năng "Center Manager phân quyền truy cập từng vai trò" vừa tiết kiệm 1 ngày code CRUD. |
| **Gói thành viên** | `membership_plans`, `subscriptions` | - Hỗ trợ đồng thời **gói giới hạn buổi** (`max_classes = 12`) và **gói không giới hạn** (`max_classes IS NULL`).<br>- Cột tự tham chiếu `source_subscription_id` giúp truy vết mạch gia hạn của hội viên. |
| **Lịch lớp & Đặt chỗ** | `sports`, `rooms`, `classes`, `class_sessions`, `class_bookings` | - **Bắt buộc tách `classes` (lớp mẫu) và `class_sessions` (buổi học cụ thể theo ngày giờ)**: nhờ đó Lễ tân/Quản lý có thể đổi Coach dạy thay 1 buổi, nghỉ lễ 1 buổi, hội viên đặt đích danh buổi thứ Tư ngày 02/12, và Tuần 2 điểm danh theo từng buổi. |
| **Thanh toán, Hóa đơn & Kiểm toán** | `payments`, `invoices`, `audit_logs` | - Tách `payments` và `invoices` vì 1 gói tập có thể thanh toán lỗi (`FAILED`) vài lần online trước khi có 1 lần `PAID` sinh ra hóa đơn chính thức.<br>- `invoices` lưu snapshot `JSONB` tên khách và chi tiết gói lúc mua để 6 tháng sau Quản lý đổi giá gói thì in lại hóa đơn cũ vẫn đúng số tiền lịch sử. |

---

## 2. Cơ chế Chống Lỗi Nghiệp vụ Ngay ở Tầng Database

Không phó mặc toàn bộ cho code `if/else` ở tầng Backend (vốn dễ hở khi có nhiều request đồng thời):

1. **Chống xếp trùng Phòng tập (`ex_room_schedule_overlap`):**
   - Dùng `EXCLUDE USING gist (room_id WITH =, tstzrange(start_time, end_time, '[)') WITH &&) WHERE (status <> 'CANCELLED')`.
   - Hai buổi học nối tiếp nhau (VD: `17:00 - 18:00` và `18:00 - 19:00`) hoàn toàn hợp lệ nhờ khoảng nửa mở `'[)'`. Nếu lấn dù chỉ 1 phút (VD: `17:59`), PostgreSQL tự động chặn ngay lập tức.
2. **Chống xếp trùng lịch dạy của Coach (`ex_coach_schedule_overlap`):**
   - Tương tự, 1 Coach không bao giờ bị phân công nhầm vào 2 phòng cùng khung giờ.
3. **Chống quá sĩ số lớp (`chk_session_capacity`):**
   - `CHECK (enrolled_count >= 0 AND enrolled_count <= max_capacity)` kết hợp `SELECT ... FOR UPDATE` trong transaction đặt lớp đảm bảo không bao giờ vượt trần sĩ số dù 50 học viên bấm đặt chỗ cuối cùng cùng lúc.
4. **Chống đặt trùng nhưng cho phép Đặt lại sau khi Hủy (`uq_bookings_active_session_member`):**
   - Partial Unique Index `WHERE status = 'BOOKED'` cho phép lưu đầy đủ lịch sử các lần `CANCELLED` trước đó của cùng 1 học viên trong cùng 1 buổi học (đã có mẫu minh họa ở `class_bookings` ID `7` và `8` trong `seed.sql`).

---

## 3. Truy vấn Mẫu Kiểm chứng Sau khi Chạy Seed Data

Sau khi nạp `schema.sql` và `seed.sql`, có thể chạy ngay 3 câu lệnh sau để kiểm tra dữ liệu báo cáo Flow 3:

```sql
-- 1. Kiểm tra báo cáo doanh thu theo ngày & kênh thanh toán
SELECT * FROM vw_daily_revenue ORDER BY report_date DESC;

-- 2. Kiểm tra tỷ lệ lấp đầy các buổi học
SELECT session_id, class_name, coach_name, start_time, enrolled_count, max_capacity, fill_rate_percent
FROM vw_class_occupancy
ORDER BY start_time;

-- 3. Kiểm tra tổng quan số lượng gói tập theo trạng thái
SELECT * FROM vw_membership_overview;
```

---

## 4. Danh sách Tài khoản Demo trong `seed.sql`

Mọi tài khoản trong `seed.sql` đều dùng chung bcrypt mẫu tương ứng mật khẩu `Password@123`:

| ID | Vai trò | Họ tên | Số điện thoại | Email | Trạng thái nghiệp vụ mẫu |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `1` | `CENTER_MANAGER` | Nguyễn Minh Quân | `0901000001` | `manager@nexussport.vn` | Quản lý toàn trung tâm |
| `2` | `RECEPTIONIST` | Trần Thu Hà | `0901000002` | `reception1@nexussport.vn` | Lễ tân ca sáng |
| `4` | `COACH` | Phạm Ngọc Lan | `0902000001` | `coach.lan@nexussport.vn` | Phụ trách Yoga & Pilates |
| `5` | `COACH` | Hoàng Anh Tuấn | `0902000002` | `coach.tuan@nexussport.vn` | Phụ trách HIIT |
| `7` | `MEMBER` | Nguyễn Thảo Vy | `0913000001` | `vy.nguyen@gmail.com` | Đang có gói `GOLD-3M` (`ACTIVE`, Unlimited) |
| `8` | `MEMBER` | Phạm Gia Hưng | `0913000002` | `hung.pham@gmail.com` | Đang có gói `BASIC-1M-12S` (`ACTIVE`, còn 10 buổi) |
| `9` | `MEMBER` | Lê Phương Mai | `0913000003` | `mai.le@gmail.com` | Gói đã `EXPIRED` (test chặn đặt lớp) |
| `10` | `MEMBER` | Vũ Hải Nam | `0913000004` | `nam.vu@gmail.com` | Đơn mua gói đang `PENDING_PAYMENT` |
