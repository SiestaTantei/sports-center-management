# Tài liệu Sơ đồ Kiến trúc & Nghiệp vụ (Bước 1 — Flow 1 đến Flow 3)

Tài liệu này định nghĩa phạm vi chức năng 4 vai trò, luồng xử lý giao dịch nhạy cảm (chống race-condition) và vòng đời trạng thái thực thể cho **Tuần 1 (Core MVP)**.

---

## 1. Use Case / Scope Diagram (Phân tách 4 vai trò trong Flow 1–3)

```mermaid
flowchart LR
    CM["Center Manager (Quản lý)"]
    RC["Receptionist (Lễ tân)"]
    CO["Coach (Huấn luyện viên)"]
    MB["Member (Hội viên)"]

    subgraph F1["Flow 1: User & Membership Management"]
        UC1_1["Quản lý nhân sự, HLV, hội viên"]
        UC1_2["Cấu hình phân quyền RBAC 4 vai trò"]
        UC1_3["Quản lý gói thành viên (giá, hạn, quyền lợi)"]
        UC1_4["Xem Audit Log thao tác quan trọng"]
        UC1_5["Đăng ký tài khoản & cập nhật hồ sơ tập luyện"]
        UC1_6["Tìm kiếm hội viên & tạo tài khoản tại quầy"]
        UC1_7["Đăng ký / Gia hạn gói & kiểm tra hạn thẻ"]
    end

    subgraph F2["Flow 2: Class Booking & Schedule Management"]
        UC2_1["Quản lý bộ môn, phòng tập, lớp mẫu"]
        UC2_2["Lập lịch buổi học & phân công Coach"]
        UC2_3["Xem lịch dạy, danh sách lớp & mục tiêu học viên"]
        UC2_4["Xem lịch học, thông tin Coach & lịch cá nhân"]
        UC2_5["Đặt lớp / Hủy lớp (kiểm tra hạn gói & sĩ số)"]
        UC2_6["Đặt lớp / Hủy lớp hộ hội viên tại quầy"]
    end

    subgraph F3["Flow 3: Payment & Report Management"]
        UC3_1["Thanh toán online / Ghi nhận thu tiền tại quầy"]
        UC3_2["Quản lý giao dịch & xuất / in hóa đơn"]
        UC3_3["Báo cáo tăng trưởng hội viên"]
        UC3_4["Báo cáo tỷ lệ lấp đầy lớp học"]
        UC3_5["Báo cáo doanh thu theo thời gian & kênh thu"]
    end

    %% Center Manager
    CM --> UC1_1
    CM --> UC1_2
    CM --> UC1_3
    CM --> UC1_4
    CM --> UC2_1
    CM --> UC2_2
    CM --> UC3_3
    CM --> UC3_4
    CM --> UC3_5

    %% Receptionist
    RC --> UC1_6
    RC --> UC1_7
    RC --> UC2_6
    RC --> UC3_1
    RC --> UC3_2

    %% Coach
    CO --> UC2_3

    %% Member
    MB --> UC1_5
    MB --> UC1_7
    MB --> UC2_4
    MB --> UC2_5
    MB --> UC3_1
    MB --> UC3_2
```

---

## 2. Sequence Diagram — Các luồng dễ lỗi nhất

### 2a. Luồng Đặt lớp & Hủy lớp học (Kiểm tra hạn gói, chống đặt trùng & quá sĩ số)

Điểm cốt lõi kỹ thuật: Sử dụng **Pessimistic Row-Level Lock (`SELECT ... FOR UPDATE`)** trên `class_sessions` kết hợp `CHECK (enrolled_count <= max_capacity)` và **Partial Unique Index** trên `(session_id, member_id) WHERE status = 'BOOKED'`.

```mermaid
sequenceDiagram
    autonumber
    actor Actor as Member / Receptionist
    participant API as Booking Service (Backend)
    participant DB as PostgreSQL 15+

    rect rgb(235, 248, 255)
    Note over Actor,DB: LUỒNG A: ĐẶT LỚP HỌC (BOOK CLASS SESSION)
    Actor->>API: POST /bookings (session_id, member_id)
    API->>DB: BEGIN TRANSACTION
    API->>DB: SELECT session FOR UPDATE (khóa dòng buổi học)
    DB-->>API: session (status, start_time, enrolled_count, max_capacity)

    alt Buổi học không ở trạng thái SCHEDULED hoặc đã qua giờ bắt đầu
        API->>DB: ROLLBACK
        API-->>Actor: 400 Bad Request (Buổi học đã đóng hoặc bị hủy)
    else Đã đầy sĩ số (enrolled_count >= max_capacity)
        API->>DB: ROLLBACK
        API-->>Actor: 409 Conflict (Lớp đã đủ sĩ số tối đa)
    else Còn chỗ trống
        API->>DB: SELECT subscription FOR UPDATE (ACTIVE, phủ ngày học, còn buổi)
        alt Không có gói ACTIVE hợp lệ vào ngày diễn ra buổi học
            API->>DB: ROLLBACK
            API-->>Actor: 403 Forbidden (Gói tập hết hạn hoặc hết số buổi)
        else Có gói tập hợp lệ
            API->>DB: Kiểm tra đặt trùng session hoặc trùng khung giờ lớp khác của Member
            alt Đã đặt lớp này hoặc kẹt lịch lớp khác cùng khung giờ
                API->>DB: ROLLBACK
                API-->>Actor: 409 Conflict (Trùng lịch đặt lớp của hội viên)
            else Hợp lệ hoàn toàn
                API->>DB: INSERT INTO class_bookings (status = 'BOOKED', subscription_id)
                API->>DB: UPDATE class_sessions SET enrolled_count = enrolled_count + 1
                API->>DB: UPDATE subscriptions SET remaining_classes = remaining_classes - 1 (nếu gói giới hạn buổi)
                API->>DB: COMMIT
                API-->>Actor: 201 Created (Thông tin đặt lớp thành công)
            end
        end
    end
    end

    rect rgb(255, 245, 238)
    Note over Actor,DB: LUỒNG B: HỦY LỚP HỌC (CANCEL BOOKING)
    Actor->>API: POST /bookings/{id}/cancel (reason)
    API->>DB: BEGIN TRANSACTION
    API->>DB: SELECT booking, session FOR UPDATE
    alt Trạng thái khác BOOKED hoặc vi phạm thời hạn hủy (VD: sát giờ < 4 tiếng với Member)
        API->>DB: ROLLBACK
        API-->>Actor: 400 Bad Request (Không đủ điều kiện hủy lớp)
    else Đủ điều kiện hủy (hoặc Lễ tân hủy hỗ trợ kèm lý do)
        API->>DB: UPDATE class_bookings SET status = 'CANCELLED', cancelled_at = NOW()
        API->>DB: UPDATE class_sessions SET enrolled_count = enrolled_count - 1
        API->>DB: UPDATE subscriptions SET remaining_classes = remaining_classes + 1 (nếu gói giới hạn buổi)
        API->>DB: INSERT INTO audit_logs (nếu Lễ tân thao tác hộ tại quầy)
        API->>DB: COMMIT
        API-->>Actor: 200 OK (Hủy lớp & hoàn lượt thành công)
    end
    end
```

---

### 2b. Luồng Đăng ký / Gia hạn gói tập, Thanh toán & Xuất hóa đơn

Điểm cốt lõi kỹ thuật: Hỗ trợ đồng nhất cả **Thu trực tiếp tại quầy (Lễ tân)** và **Thanh toán Online (Member)**, tự động nối tiếp ngày hết hạn khi gia hạn sớm và đóng băng dữ liệu hóa đơn (`customer_snapshot`, `line_items`) để in lại bất kỳ lúc nào.

```mermaid
sequenceDiagram
    autonumber
    actor Actor as Member / Receptionist
    participant API as Membership & Billing Service
    participant GW as Payment Gateway (Online)
    participant DB as PostgreSQL 15+

    Actor->>API: Yêu cầu Đăng ký mới / Gia hạn gói (member_id, plan_id, payment_method)
    API->>DB: BEGIN TRANSACTION
    API->>DB: Đọc thông tin membership_plans (is_active = true) & gói ACTIVE hiện tại (nếu có)
    Note right of API: Đang có gói ACTIVE -> cộng nối tiếp end_date cũ + 1 ngày; chưa có -> tính từ CURRENT_DATE
    API->>DB: INSERT INTO subscriptions (status = 'PENDING_PAYMENT', start_date, end_date)
    API->>DB: INSERT INTO payments (status = 'PENDING', amount, payment_method)
    API->>DB: COMMIT

    alt Kênh 1: Thu trực tiếp tại quầy (CASH / CARD_POS / BANK_TRANSFER) bởi Lễ tân
        Actor->>API: Xác nhận đã thu tiền tại quầy (payment_id)
        API->>DB: BEGIN TRANSACTION
        API->>DB: SELECT payment, subscription FOR UPDATE
        API->>DB: UPDATE payments SET status = 'PAID', paid_at = NOW(), recorded_by = receptionist_id
        API->>DB: UPDATE subscriptions SET status = 'ACTIVE'
        API->>DB: INSERT INTO invoices (invoice_number, customer_snapshot, line_items, total_amount)
        API->>DB: INSERT INTO audit_logs (action = 'COUNTER_PAYMENT_CONFIRMED')
        API->>DB: COMMIT
        API-->>Actor: 200 OK (Trả dữ liệu Hóa đơn để in ngay tại quầy)
    else Kênh 2: Thanh toán Online bởi Member
        API-->>Actor: Trả URL / QR thanh toán từ Payment Gateway
        Actor->>GW: Thực hiện thanh toán trên cổng
        GW->>API: Webhook IPN (payment_code, gateway_ref, result)
        API->>DB: BEGIN TRANSACTION
        API->>DB: SELECT payment, subscription FOR UPDATE (Idempotency check: nếu đã PAID thì bỏ qua)
        alt Giao dịch thành công
            API->>DB: UPDATE payments SET status = 'PAID', gateway_ref, paid_at = NOW()
            API->>DB: UPDATE subscriptions SET status = 'ACTIVE'
            API->>DB: INSERT INTO invoices (invoice_number, customer_snapshot, line_items, total_amount)
            API->>DB: INSERT INTO audit_logs (action = 'ONLINE_PAYMENT_CONFIRMED')
            API->>DB: COMMIT
            API-->>GW: 200 OK (Ack Webhook)
        else Giao dịch thất bại / Hết hạn chờ
            API->>DB: UPDATE payments SET status = 'FAILED'
            API->>DB: UPDATE subscriptions SET status = 'CANCELLED'
            API->>DB: COMMIT
            API-->>GW: 200 OK (Ack Webhook)
        end
    end
```

---

## 3. State Diagrams — Vòng đời trạng thái

### 3a. Vòng đời `Subscription` (Gói thành viên)

```mermaid
stateDiagram-v2
    [*] --> PENDING_PAYMENT : Tạo đơn đăng ký hoặc gia hạn
    PENDING_PAYMENT --> ACTIVE : Thanh toán thành công PAID
    PENDING_PAYMENT --> CANCELLED : Quá hạn chờ hoặc hủy đơn
    ACTIVE --> EXPIRED : Qua ngày end_date hoặc hết số buổi
    ACTIVE --> CANCELLED : Quản lý hủy gói hoặc hoàn tiền
    EXPIRED --> [*]
    CANCELLED --> [*]
```

### 3b. Vòng đời `ClassBooking` (Lượt đặt lớp học)

> **Lưu ý kiến trúc:** Hai trạng thái `ATTENDED` và `NO_SHOW` được định nghĩa sẵn trong `CHECK` constraint ngay từ Tuần 1 để **Flow 4 (Điểm danh buổi tập)** ở Tuần 2 sử dụng trực tiếp mà không cần sửa cấu trúc bảng.

```mermaid
stateDiagram-v2
    [*] --> BOOKED : Đặt lớp hợp lệ giữ 1 chỗ
    BOOKED --> CANCELLED : Hủy trước giờ quy định hoàn chỗ
    BOOKED --> ATTENDED : Dự phòng Flow 4 Điểm danh có mặt
    BOOKED --> NO_SHOW : Dự phòng Flow 4 Vắng mặt không phép
    CANCELLED --> [*]
    ATTENDED --> [*]
    NO_SHOW --> [*]
```
