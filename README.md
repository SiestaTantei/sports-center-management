# Sports Center Management System (SCMS) — Tài liệu Nền tảng Kiến trúc (Bước 1)

Dự án **Hệ thống Quản lý Trung tâm Thể thao** được thiết kế theo chiến lược **3 tuần tăng tốc**:
- **Tuần 1 (Core MVP — Bắt buộc):** Hoàn thiện 100% nghiệp vụ lõi gồm **Flow 1 (User & Membership)**, **Flow 2 (Class Booking & Schedule)** và **Flow 3 (Payment, Invoice & Report)** trên mô hình dữ liệu 14 bảng tinh gọn, chống lỗi đồng thời (concurrency-safe).
- **Tuần 2–3 (Expansion & AI):** Cắm thêm **Flow 4 (Training & Attendance)**, **Flow 5 (AI Workout Recommendation)** và **Flow 6 (AI Assistant)** thông qua các **Extension Hooks** đã chừa sẵn, cam kết **không phá vỡ (`Zero Breaking Migration`)** bảng lõi Tuần 1.

---

## 1. Cấu trúc Thư mục Tài liệu & Database

```text
sports-center-management/
├── README.md                        # Tổng quan dự án, quyết định kiến trúc & cách khởi chạy nhanh
├── docker-compose.yml               # Khởi tạo nhanh PostgreSQL 16 + tự động nạp Schema & Seed Data
├── docs/
│   ├── 01-diagrams.md               # Use Case Diagram, 2 Sequence Diagrams, 2 State Diagrams
│   └── 02-erd-hooks.md              # Sơ đồ ERD tổng thể & Bản đồ điểm nối mở rộng Flow 4–6
└── database/
    ├── README.md                    # Giải thích sâu thiết kế CSDL, Concurrency, Indexing & Views
    ├── schema.sql                   # PostgreSQL 15+ DDL (Tables, Constraints, GiST Overlap, Views)
    └── seed.sql                     # Dữ liệu mẫu thực tế hoàn chỉnh (4 vai trò, gói tập, lịch, hóa đơn)
```

---

## 2. Quyết định Hệ Quản trị CSDL: Vì sao chọn PostgreSQL 15+?

Trong thông số đầu vào, mục CSDL đang để mở — với vai trò Solution Architect, tôi chọn **PostgreSQL 16 (tương thích 15+)** làm nền tảng duy nhất cho cả 3 tuần vì 4 lý do thực chiến:

1. **Chống xếp trùng lịch tuyệt đối ở tầng Engine (`btree_gist`):** Dùng `EXCLUDE USING gist` chặn cứng việc xếp 1 Phòng tập hoặc 1 HLV vào 2 buổi học giao thời gian nhau, kể cả khi 2 quản lý bấm lưu cùng mili-giây.
2. **Partial Unique Index cho Đặt lớp:** Cho phép đánh `UNIQUE (session_id, member_id) WHERE status = 'BOOKED'` — chặn đặt trùng lớp tuyệt đối nhưng vẫn cho phép học viên hủy lớp rồi đặt lại chính buổi đó mà không vướng lỗi trùng khóa.
3. **`JSONB` tốc độ cao cho RBAC, Hóa đơn & Ngữ cảnh AI:** Lưu danh sách quyền `roles.permissions`, đóng băng thông tin hóa đơn `invoices.customer_snapshot` / `line_items`, và lưu `member_profiles.ai_preferences` linh hoạt mà không đẻ thêm hàng chục bảng phụ trong 7 ngày đầu.
4. **Sẵn sàng `pgvector` cho Tuần 3 (Flow 6 — AI Assistant):** Khi làm RAG chatbot tư vấn dịch vụ ở Tuần 3, chỉ cần bật `CREATE EXTENSION vector;` ngay trên cùng PostgreSQL, không tốn thời gian dựng thêm Qdrant/Pinecone/Milvus rời.

---

## 3. Hướng dẫn Chạy Thử Database Ngay (1 Lệnh)

### Cách 1: Dùng Docker Compose (Khuyến nghị cho cả team Backend)
```powershell
cd C:\Users\thinh\.gemini\antigravity\scratch\sports-center-management
docker compose up -d
```
Container `scms_postgres` sẽ tự chạy `01-schema.sql` rồi nạp `02-seed.sql` vào DB `sports_center_db` (cổng `5432`, user `scms_user`, password `scms_password`).

### Cách 2: Chạy trực tiếp bằng `psql` trên máy đã cài sẵn PostgreSQL 15+
```powershell
psql -U postgres -c "CREATE DATABASE sports_center_db;"
psql -U postgres -d sports_center_db -f database/schema.sql
psql -U postgres -d sports_center_db -f database/seed.sql
```

---

## 4. Phân chia Công việc Đề xuất cho Team trong 7 Ngày (Tuần 1)

Thiết kế 14 bảng được chia thành **3 bounded-modules độc lập**, cho phép 2–4 lập trình viên làm song song không đụng code:
- **Module A (Flow 1 — Auth, RBAC, User, Membership Plans, Audit Log):** Bảng `roles`, `users`, `member_profiles`, `coach_profiles`, `membership_plans`, `audit_logs`.
- **Module B (Flow 2 — Sports, Rooms, Classes, Sessions, Bookings):** Bảng `sports`, `rooms`, `classes`, `class_sessions`, `class_bookings`.
- **Module C (Flow 3 — Subscriptions, Payments, Invoices, Dashboard Reports):** Bảng `subscriptions`, `payments`, `invoices` + 3 SQL Views báo cáo (`vw_daily_revenue`, `vw_class_occupancy`, `vw_membership_overview`).
