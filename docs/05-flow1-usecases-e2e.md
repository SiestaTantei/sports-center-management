# Flow 1 — User & Membership & Coach năng lực: Use Cases & End-to-End Tests

> Phạm vi: Flow 1 (Auth, RBAC, User, Membership Plan) + năng lực mới của **Coach** (xem roster buổi học, xem hồ sơ/mục tiêu học viên).
> Mã nguồn: `src/SportsCenterManagement.API/Controllers/CoachController.cs`, `src/SportsCenterManagement.Application/Services/Implementations/CoachService.cs`, `tests/SportsCenterManagement.Tests/Services/CoachServiceTests.cs`.

---

## 1. Tác nhân & quyền

| Actor | RoleCode | Endpoint mới (Coach) |
|---|---|---|
| Center Manager | `CENTER_MANAGER` | xem roster mọi buổi (qua `RequireStaffOrCoach`) |
| Receptionist | `RECEPTIONIST` | xem roster mọi buổi |
| Coach | `COACH` | xem roster buổi mình phụ trách; xem hồ sơ học viên thuộc lớp mình |
| Member | `MEMBER` | — |

---

## 2. Flow 1 — 10 use case (tóm tắt)

| Mã | Use case | Endpoint | Đầu vào ngắn gọn | Đầu ra thành công |
|---|---|---|---|---|
| UC-F1-01 | Đăng ký hội viên | `POST /api/v1/auth/register` | email, password, fullName, phone, gender, dob | `AuthResponse` (access+refresh token) |
| UC-F1-02 | Đăng nhập | `POST /api/v1/auth/login` | email, password | `AuthResponse` |
| UC-F1-03 | Đăng nhập Google | `POST /api/v1/auth/google` | idToken | `AuthResponse` |
| UC-F1-04 | Refresh / Logout | `POST /api/v1/auth/refresh`, `/logout` | refreshToken | access token mới / `204` |
| UC-F1-05 | Xem/cập nhật hồ sơ cá nhân | `GET/PUT /api/v1/users/me` | fullName, email... | `UserResponse` |
| UC-F1-06 | Cập nhật hồ sơ tập luyện | `PUT /api/v1/users/me/member-profile` | fitnessGoal, experienceLevel, heightCm... | `UserResponse` |
| UC-F1-07 | Đổi mật khẩu | `POST /api/v1/users/me/change-password` | currentPassword, newPassword | `204` |
| UC-F1-08 | Nhân viên tạo & tra cứu | `POST/GET /api/v1/users`, `GET /api/v1/users/{id}` | roleCode, phone, email, password... | `UserResponse` (+ `201` + Location header) |
| UC-F1-09 | Vô hiệu hoá tài khoản | `DELETE /api/v1/users/{id}` | userId | `204` (tài khoản bị `INACTIVE`, không đăng nhập được) |
| UC-F1-10 | Quản lý gói thành viên | `POST/PUT/GET /api/v1/memberships/plans` | code, name, durationDays, maxClasses, price | `MembershipPlanResponse` (mã chuẩn in-hoá; trùng mã → 409 `CONFLICT`) |

**Phụ lục:** `GET /api/v1/audit-logs` — xem nhật ký thao tác quan trọng (CREATE_USER, DEACTIVATE_USER, ...).

---

## 3. Năng lực mới của Coach (theo spec hình ảnh)

Spec yêu cầu Coach: xem lịch dạy & danh sách học viên, xem thông tin cơ bản/mục tiêu tập luyện, tạo kế hoạch tập, ghi nhận kết quả buổi tập, đánh giá tiến độ, điểm danh, gửi thông báo, AI gợi ý.

Trong lần này tôi implement 2 năng lực có thể làm ngay **không thay đổi schema DB** (dùng lại `class_sessions`, `class_bookings`, `users`, `member_profiles`):

### UC-C-01 — Xem danh sách học viên của một buổi học (roster)

- **Actor:** Coach (buổi mình phụ trách) / Nhân viên & Quản lý (mọi buổi).
- **RBAC:** `RequireStaffOrCoach`.
- **Endpoint:** `GET /api/v1/coach/sessions/{sessionId}/roster`
- **Đầu vào:** `sessionId` (path), người dùng đã xác thực (`CurrentUserId`, `CurrentRoleCode`).
- **Các bước:**
  1. Load buổi học (`GetByIdWithBookingsAsync`). Nếu không có → `404 SessionNotFound`.
  2. Nếu actor là Coach và `session.CoachId != CurrentUserId` → `403 Forbidden`.
  3. Lọc booking không phải `CANCELLED`, tra cứu tên học viên qua `userRepo`.
  4. Trả về `SessionRosterResponse` (class, giờ bắt đầu/kết thúc, sức chứa, số đã đăng ký, danh sách học viên: bookingId, memberId, tên, trạng thái, giờ check-in).
- **Đầu ra (200 OK):**

```json
{
  "sessionId": 100,
  "className": "Yoga Sáng",
  "startTime": "2026-12-04T07:00:00Z",
  "endTime": "2026-12-04T08:00:00Z",
  "maxCapacity": 20,
  "enrolledCount": 3,
  "members": [
    { "bookingId": 1, "memberId": 7, "memberName": "Nguyễn Thị Lan", "status": "BOOKED", "checkedInAt": null },
    { "bookingId": 2, "memberId": 8, "memberName": "Trần Văn Nam", "status": "ATTENDED", "checkedInAt": "2026-12-04T06:50:00Z" }
  ]
}
```

- **Lỗi:** `SESSION_NOT_FOUND` (404), `FORBIDDEN` (403 — coach xem buổi không phải mình phụ trách).

### UC-C-02 — Xem hồ sơ & mục tiêu tập luyện học viên

- **Actor:** Coach. **RBAC:** `RequireCoach`.
- **Endpoint:** `GET /api/v1/coach/members/{memberId}/profile`
- **Đầu vào:** `memberId` (path).
- **Các bước:**
  1. Kiểm tra `HasMemberInCoachSessionsAsync(CoachId, memberId)` — học viên phải có ít nhất một lần đặt chỗ trong lớp do coach phụ trách. Không có → `403 Forbidden`.
  2. Load `GetByIdWithProfileAsync(memberId)`. Không có → `404 UserNotFound`.
  3. Trả về `UserResponse` (kèm `MemberProfile`: mã học viên, mục tiêu tập luyện, cấp độ, chiều cao, cân nặng, ghi chú y tế, liên hệ khẩn cấp).
- **Đầu ra (200 OK):** `UserResponse` có `MemberProfile`.
- **Lỗi:** `FORBIDDEN` (403 — học viên không thuộc lớp coach), `USER_NOT_FOUND` (404).

---

## 4. Test end-to-end / đơn vị cho Coach

Vị trí: `tests/SportsCenterManagement.Tests/Services/CoachServiceTests.cs` (4 case, chạy bằng `dotnet test`).

| Test | Mục tiêu | Kết quả |
|---|---|---|
| `GetSessionRoster_CoachOfSession_ReturnsMembers` | Coach xem roster buổi mình phụ trách, loại booking đã huỷ, tra cứu đúng tên | ✅ Pass |
| `GetSessionRoster_CoachOfAnotherSession_ReturnsForbidden` | Coach xem roster buổi người khác phụ trách → 403 | ✅ Pass |
| `GetMemberProfileForCoach_MemberInCoachClass_ReturnsProfile` | Xem hồ sơ+mục tiêu học viên trong lớp mình | ✅ Pass |
| `GetMemberProfileForCoach_MemberNotInCoachClass_ReturnsForbidden` | Xem hồ sơ học viên không thuộc lớp mình → 403 | ✅ Pass |

Cách chạy:

```powershell
dotnet test tests/SportsCenterManagement.Tests/SportsCenterManagement.Tests.csproj -v minimal
```

Kết quả cuối cùng: **16/16 pass, 0 fail** (bao gồm 4 test Coach mới). Toàn solution build 0 warning, 0 error.

---

## 5. Ghi hạn chế

- `IClassBookingRepository` / `BookingService` hiện đang **comment trong DI** (dự án đang refactor Flow 2), nên năng lực Coach được xây dựng độc lập trên `IClassSessionRepository` + `IUserRepository` (cả hai đã có implementation).
- Các năng lực còn lại của Coach trong spec (tạo kế hoạch tập, ghi nhận kết quả buổi tập, đánh giá tiến độ, thông báo, AI gợi ý) **cần thêm entity/migration DB**, sẽ triển khai khi cần.
- Diagrams & ERD chi tiết xem `docs/01-diagrams.md`, `docs/02-erd-hooks.md`.

---

## 6. Bổ sung: 3 năng lực Coach còn lại (đã implement)

Đã triển khai đầy đủ (trừ AI). Mỗi tính năng có entity + EF config + repository + service + controller + test.

### Bảng entity mới (EF config sẵn, **cần chạy migration** để tạo bảng)

| Entity | Bảng | Cột chính |
|---|---|---|
| `WorkoutPlan` | `workout_plans` | id, coach_id, member_id?, class_id?, title, description, exercises (jsonb), start_date, end_date, status, created_at, updated_at |
| `SessionResult` | `session_results` | id, session_id, member_id, coach_id, attendance_status, performance_score, coach_feedback, progress_note, created_at, updated_at (unique session_id+member_id) |
| `Notification` | `notifications` | id, user_id, created_by?, title, message, type, related_url, is_read, created_at, read_at |

> Trạng thái kế hoạch: `DRAFT | ACTIVE | COMPLETED | ARCHIVED`. Loại thông báo: `GENERAL | REMINDER | SCHEDULE_CHANGE`.

### 6.1. Kế hoạch tập luyện (`IWorkoutPlanService`)

| Endpoint | Quyền | Mô tả |
|---|---|---|
| `POST /api/v1/coach/workout-plans` | RequireCoach | Tạo kế hoạch (cho học viên qua `memberId` hoặc cho lớp qua `classId`) |
| `GET /api/v1/coach/workout-plans` | RequireCoach | Danh sách kế hoạch HLV đã tạo |
| `GET /api/v1/coach/workout-plans/{id}` | RequireCoach | Chi tiết (chỉ kế hoạch của mình) |
| `PUT /api/v1/coach/workout-plans/{id}` | RequireCoach | Cập nhật title/description/exercises/status |
| `GET /api/v1/coach/members/{memberId}/workout-plans` | StaffOrCoach | Xem kế hoạch của một học viên |
| `GET /api/v1/coach/me/workout-plans` | Authorize | Học viên xem kế hoạch được giao cho mình |

- **Input tạo:** `{ memberId?, classId?, title, description?, startDate?, endDate?, exercises:[{dayOfWeek?, exerciseName, sets?, reps?, durationMinutes?, notes?}] }`
- **Steps:** validate title + (member hoặc class) → serialize exercises (jsonb) → status `DRAFT` → lưu.
- **Output:** `WorkoutPlanResponse` (kèm exercises đã parse).
- **Lỗi:** `VALIDATION_ERROR` (thiếu title / không chọn học viên-lớp), `WORKOUT_PLAN_NOT_FOUND`/`FORBIDDEN` (kế hoạch của HLV khác).

### 6.2. Kết quả & đánh giá buổi tập (`ISessionResultService`)

| Endpoint | Quyền | Mô tả |
|---|---|---|
| `POST /api/v1/coach/sessions/{sessionId}/results` | RequireCoach | Ghi nhận kết quả cho một học viên (upsert theo session+member) |
| `GET /api/v1/coach/sessions/{sessionId}/results` | StaffOrCoach | Danh sách kết quả của buổi |
| `GET /api/v1/coach/members/{memberId}/results` | StaffOrCoach | Lịch sử kết quả của học viên |
| `GET /api/v1/coach/me/results` | Authorize | Học viên xem kết quả của mình |

- **Input:** `{ memberId, attendanceStatus?, performanceScore?(1-5), coachFeedback?, progressNote? }`
- **Steps:** xác minh buổi học tồn tại & `session.CoachId == coach` → upsert `SessionResult` → lưu.
- **Output:** `SessionResultResponse` (kèm tên học viên).
- **Lỗi:** `SESSION_RESULT_NOT_FOUND` (không có buổi), `FORBIDDEN` (buổi của HLV khác), `VALIDATION_ERROR` (điểm ngoài 1-5).

### 6.3. Thông báo / lời nhắc (`INotificationService`)

| Endpoint | Quyền | Mô tả |
|---|---|---|
| `POST /api/v1/coach/notifications` | RequireCoach | Gửi thông báo đến `recipientUserId` |
| `GET /api/v1/coach/notifications/sent` | RequireCoach | Danh sách thông báo đã gửi |
| `GET /api/v1/coach/me/notifications` | Authorize | Hộp thư của bạn (phân trang) |
| `GET /api/v1/coach/me/notifications/unread-count` | Authorize | Đếm số chưa đọc |
| `PUT /api/v1/coach/me/notifications/{id}/read` | Authorize | Đánh dấu đã đọc |

- **Input gửi:** `{ recipientUserId, title, message, type?, relatedUrl? }`
- **Steps:** kiểm tra người nhận tồn tại → tạo `Notification` (is_read=false) → lưu.
- **Output:** `NotificationResponse`.
- **Lỗi:** `USER_NOT_FOUND` (người nhận), `NOTIFICATION_NOT_FOUND` (id sai), `FORBIDDEN` (đọc thông báo người khác).

### 6.4. Test

`tests/SportsCenterManagement.Tests/Services/CoachFeatureServicesTests.cs` — 8 test (tạo kế hoạch, validate, phân quyền; ghi kết quả + phân quyền; gửi thông báo + người nhận; đánh dấu đọc + phân quyền). Toàn bộ suite: **25/25 pass**, build 0 warning 0 error.

### 6.5. Việc cần làm để chạy thật trên DB

```powershell
dotnet ef migrations add AddCoachWorkspace --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.API
dotnet ef database update --project src/SportsCenterManagement.Infrastructure --startup-project src/SportsCenterManagement.API
```

(Code + EF configuration đã sẵn; hiện chưa apply migration vào DB Neon theo lựa chọn "code_only".)
