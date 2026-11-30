# Sơ đồ Thực thể Liên kết (ERD) & Điểm nối Mở rộng Flow 4–6

## 1. Sơ đồ ERD Tổng thể (Tuần 1 — 14 Bảng Tinh gọn)

```mermaid
erDiagram
    ROLES ||--o{ USERS : "assigns"
    USERS ||--o| MEMBER_PROFILES : "has_member_detail"
    USERS ||--o| COACH_PROFILES : "has_coach_detail"
    USERS ||--o{ SUBSCRIPTIONS : "owns_as_member"
    MEMBERSHIP_PLANS ||--o{ SUBSCRIPTIONS : "defines_terms"
    SUBSCRIPTIONS |o--o{ SUBSCRIPTIONS : "renews_from"

    SPORTS ||--o{ CLASSES : "categorizes"
    ROOMS ||--o{ CLASSES : "default_venue"
    USERS ||--o{ CLASSES : "default_coach"

    CLASSES ||--o{ CLASS_SESSIONS : "schedules"
    ROOMS ||--o{ CLASS_SESSIONS : "hosts"
    USERS ||--o{ CLASS_SESSIONS : "teaches"

    CLASS_SESSIONS ||--o{ CLASS_BOOKINGS : "contains"
    USERS ||--o{ CLASS_BOOKINGS : "books_as_member"
    SUBSCRIPTIONS ||--o{ CLASS_BOOKINGS : "authorizes"

    SUBSCRIPTIONS ||--o{ PAYMENTS : "paid_via"
    USERS ||--o{ PAYMENTS : "pays_as_member"
    PAYMENTS ||--o| INVOICES : "generates"
    USERS ||--o{ AUDIT_LOGS : "triggers"

    ROLES {
        smallint id PK
        varchar code UK "CENTER_MANAGER | COACH | MEMBER | RECEPTIONIST"
        varchar name
        jsonb permissions "Danh sach quyen RBAC dong"
        timestamptz updated_at
    }

    USERS {
        bigint id PK
        smallint role_id FK
        varchar phone UK
        varchar email UK
        varchar password_hash
        varchar full_name
        varchar gender
        date date_of_birth
        varchar status "ACTIVE | INACTIVE | LOCKED"
        timestamptz created_at
        timestamptz updated_at
    }

    MEMBER_PROFILES {
        bigint user_id PK "FK -> users.id (1-1)"
        varchar member_code UK "Ma the check-in tai quay / QR"
        varchar fitness_goal "HOOK_AI: WEIGHT_LOSS | MUSCLE_GAIN | ENDURANCE | REHAB"
        varchar experience_level "HOOK_AI: BEGINNER | INTERMEDIATE | ADVANCED"
        numeric height_cm "HOOK_AI"
        numeric weight_kg "HOOK_AI"
        text medical_notes "HOOK_AI: Chan thuong / Luu y suc khoe"
        jsonb ai_preferences "HOOK_FLOW_5_6: Lich ranh, dung cu, tom tat lich su AI"
        varchar emergency_contact
        timestamptz updated_at
    }

    COACH_PROFILES {
        bigint user_id PK "FK -> users.id (1-1)"
        text bio
        jsonb specialties "Chuyen mon HLV"
        text certifications
        smallint experience_years
        timestamptz updated_at
    }

    MEMBERSHIP_PLANS {
        int id PK
        varchar code UK
        varchar name
        text description
        int duration_days
        int max_classes "NULL = Khong gioi han so buoi"
        numeric price
        jsonb benefits "HOOK_FLOW_6: Du lieu quyen loi co cau truc cho AI tra loi"
        boolean is_active
        timestamptz created_at
    }

    SUBSCRIPTIONS {
        bigint id PK
        bigint member_id FK
        int plan_id FK
        bigint source_subscription_id FK "Truy vet chuoi gia han"
        date start_date
        date end_date
        int remaining_classes "NULL neu khong gioi han"
        varchar status "PENDING_PAYMENT | ACTIVE | EXPIRED | CANCELLED"
        bigint created_by FK
        timestamptz created_at
    }

    SPORTS {
        int id PK
        varchar code UK
        varchar name
        text description
        boolean is_active
    }

    ROOMS {
        int id PK
        varchar code UK
        varchar name
        int capacity
        varchar location
        varchar status "ACTIVE | MAINTENANCE | INACTIVE"
    }

    CLASSES {
        int id PK
        varchar code UK
        int sport_id FK
        bigint default_coach_id FK
        int default_room_id FK
        varchar name
        varchar level "HOOK_FLOW_5_6: BEGINNER | INTERMEDIATE | ADVANCED | ALL"
        int default_capacity
        int duration_minutes
        varchar schedule_pattern
        varchar status "ACTIVE | INACTIVE"
    }

    CLASS_SESSIONS {
        bigint id PK
        int class_id FK
        bigint coach_id FK
        int room_id FK
        timestamptz start_time
        timestamptz end_time
        int max_capacity
        int enrolled_count "Chong qua si so bang CHECK + FOR UPDATE"
        varchar status "SCHEDULED | ONGOING | COMPLETED | CANCELLED"
        bigint workout_plan_id "HOOK_FLOW_4_5: Lien ket giao an buoi tap Tuan 2"
        text notes
    }

    CLASS_BOOKINGS {
        bigint id PK
        bigint session_id FK
        bigint member_id FK
        bigint subscription_id FK
        bigint booked_by FK "Member tu dat hoac Le tan dat ho"
        varchar status "BOOKED | CANCELLED | ATTENDED | NO_SHOW"
        timestamptz booked_at
        timestamptz cancelled_at
        varchar cancel_reason
        timestamptz checked_in_at "HOOK_FLOW_4: Thoi diem diem danh lop"
    }

    PAYMENTS {
        bigint id PK
        varchar payment_code UK
        bigint subscription_id FK
        bigint member_id FK
        bigint recorded_by FK "Le tan thu tai quay hoac NULL neu Online"
        numeric amount
        varchar payment_method "CASH | BANK_TRANSFER | CARD_POS | ONLINE_GATEWAY"
        varchar status "PENDING | PAID | FAILED | REFUNDED"
        varchar gateway_ref
        timestamptz paid_at
        timestamptz created_at
    }

    INVOICES {
        bigint id PK
        varchar invoice_number UK
        bigint payment_id FK "UNIQUE FK -> payments.id (1-1)"
        bigint member_id FK
        bigint issued_by FK
        jsonb customer_snapshot "Dong bang ten, SDT, ma hoi vien luc xuat"
        jsonb line_items "Dong bang chi tiet goi tap & don gia"
        numeric subtotal
        numeric discount_amount
        numeric total_amount
        timestamptz issued_at
    }

    AUDIT_LOGS {
        bigint id PK
        bigint actor_id FK
        varchar action
        varchar entity_type
        varchar entity_id
        jsonb old_values
        jsonb new_values
        varchar ip_address
        timestamptz created_at
    }
```

---

## 2. Bản đồ Điểm nối Mở rộng (Extension Hooks) cho Tuần 2–3

Thiết kế tuân thủ nguyên tắc **Open-Closed**: Tuần 2–3 chỉ cần `CREATE TABLE` bảng mới trỏ khóa ngoại vào bảng lõi Tuần 1, **không phải sửa đổi hay đập đi xây lại (`breaking migration`) bất kỳ bảng lõi nào**.

| Flow mở rộng (Tuần 2–3) | Điểm nối đã cài sẵn ở DB Tuần 1 | Cách ghép nối ở Tuần 2–3 (Zero Breaking Changes) |
| :--- | :--- | :--- |
| **Flow 4: Training & Attendance** (Điểm danh cổng/lớp, giáo án, kết quả tập, đánh giá, thông báo, ticket hỗ trợ) | - `member_profiles.member_code` (quét mã tại quầy)<br>- `class_bookings.status` đã có sẵn `'ATTENDED'`, `'NO_SHOW'` và cột `checked_in_at`<br>- `class_sessions.workout_plan_id` (nullable) | - Điểm danh lớp: cập nhật thẳng `class_bookings` (`status = 'ATTENDED'`, `checked_in_at = NOW()`).<br>- Điểm danh cổng lễ tân: thêm bảng `center_checkins(id, member_id, subscription_id, checked_in_by, checkin_time)`.<br>- Giáo án & kết quả: thêm bảng `workout_plans`, `session_logs(booking_id, metrics JSONB, coach_feedback)`, `notifications`, `support_tickets`. |
| **Flow 5: AI Workout Recommendation** (Coach dùng AI gợi ý bài tập cá nhân/lớp) | - `member_profiles`: `fitness_goal`, `experience_level`, `height_cm`, `weight_kg`, `medical_notes`, `ai_preferences JSONB`<br>- `classes.level` & lịch sử `class_bookings` (`status = 'ATTENDED'`) | - Gom context trực tiếp từ `member_profiles` + lịch sử buổi tập đã tham gia -> đưa vào Prompt / Structured Output LLM.<br>- Lưu bản nháp AI sinh ra vào bảng mới `ai_workout_suggestions(id, coach_id, target_member_id, target_class_id, prompt_context JSONB, suggested_plan JSONB, is_adopted)`. |
| **Flow 6: AI Assistant** (Member hỏi đáp lịch tập, gói tập, dịch vụ trung tâm) | - `membership_plans.benefits JSONB` & `description`<br>- `classes` + `class_sessions` + `sports` + `coach_profiles`<br>- PostgreSQL hỗ trợ sẵn extension `pgvector` ngay trên cùng DB | - Với câu hỏi cá nhân ("Lịch tập tuần này của tôi?", "Gói của tôi khi nào hết hạn?"): dùng **LLM Function Calling / Tool Use** truy vấn thẳng `subscriptions` và `class_bookings` của `member_id`.<br>- Với câu hỏi kiến thức/dịch vụ chung: bật `pgvector` thêm bảng `knowledge_embeddings` và `chat_messages` trên cùng PostgreSQL, không cần dựng thêm Vector DB rời. |
