# Bộ Use Case Kiểm Thử Thủ Công (Manual Test) — Sports Center Management

> Mục tiêu: hướng dẫn tester kiểm tra **toàn bộ chức năng theo từng vai trò**, có hệ thống, tái lập được và ghi nhận kết quả rõ ràng.
> Phạm vi: sau khi merge nhánh `dev` (module Lễ tân: điểm danh, đặt lớp, bảo lưu, hỗ trợ) vào `test` (Booking/Điểm danh + Coach + Thông báo).
> Phiên bản tài liệu: 1.0 — dùng cho vòng test hồi quy sau merge.

---

## 0. Chuẩn bị môi trường

### 0.1. Khởi động hệ thống

```powershell
# 1) Backend (API + Swagger)
Get-Process SportsCenterManagement.API -ErrorAction SilentlyContinue | Stop-Process -Force
dotnet build SportsCenterManagement.sln -c Debug
dotnet run --project src/SportsCenterManagement.API -c Debug

# 2) Frontend (cửa sổ khác)
cd frontend
npm install
npm run dev
```

| Thành phần | URL |
|---|---|
| Frontend | http://localhost:5173 |
| API | http://localhost:5158/api/v1 |
| Swagger (test API trực tiếp) | http://localhost:5158/swagger |
| Health check | http://localhost:5158/api/v1/health |

> **Lưu ý DB:** API tự chạy `ReceptionistSchemaInitializer` khi khởi động để bảo đảm có bảng `member_checkins`, `support_requests`. Nếu DB trống, nạp dữ liệu mẫu: `psql -U postgres -d sports_center_db -f database/seed.sql`.

### 0.2. Tài khoản demo (mật khẩu chung: `Password@123`)

| Vai trò | Email đăng nhập | Tên | Dùng để test |
|---|---|---|---|
| Center Manager | `manager@nexussport.vn` | Nguyễn Minh Quân | Quản trị, báo cáo, phân quyền |
| Receptionist | `reception1@nexussport.vn` | Trần Thu Hà | Nghiệp vụ quầy |
| Receptionist | `reception2@nexussport.vn` | Lê Quốc Bảo | (tài khoản phụ) |
| Coach | `coach.lan@nexussport.vn` | Phạm Ngọc Lan | Lịch dạy, roster, kế hoạch tập |
| Coach | `coach.tuan@nexussport.vn` | Hoàng Anh Tuấn | (tài khoản phụ) |
| Member | `vy.nguyen@gmail.com` | Nguyễn Thảo Vy | MEM-2026-0001 · đặt/huỷ lớp |
| Member | `hung.pham@gmail.com` | Phạm Gia Hưng | MEM-2026-0002 |
| Member | `mai.le@gmail.com` | Lê Phương Mai | MEM-2026-0003 |

> Đăng nhập bằng **email**. Mỗi vai trò vào đúng "nhà" mặc định: Member → `/app`, Lễ tân/Quản lý → `/desk`|`/admin`, Coach → `/coach`.

### 0.3. Dữ liệu nền cần có sẵn
- Gói tập đang bán (Membership Plans) — ít nhất 1 gói **giới hạn buổi** và 1 gói **không giới hạn**.
- Bộ môn, phòng tập, lớp học mẫu và **các buổi học trong tuần hiện tại** (Class Sessions) có `StartTime` > hiện tại.
- Một số hội viên đã có **gói ACTIVE còn lượt**.

---

## 1. Quy ước ghi nhận kết quả (để test "khoa học")

- **ID test:** `UC-<VAI TRÒ>-<STT>` (ví dụ `UC-MEM-06`).
- **Ưu tiên:** P0 = chặn phát hành, P1 = quan trọng, P2 = phụ.
- **Trạng thái:** `PASS` / `FAIL` / `BLOCKED` (bị chặn bởi lỗi khác) / `N/A` (không áp dụng).
- Mỗi lần chạy ghi lại: **môi trường (local/staging), trình duyệt, thời điểm, người test**.
- Khi `FAIL`: ghi **bước tái hiện tối thiểu**, ảnh chụp màn hình, **mã lỗi** hiển thị (vd `ALREADY_BOOKED`), và Console/Network (mã HTTP).
- Dùng Swagger để **đối chiếu mã lỗi backend** khi UI không hiển thị rõ.

### Mẫu bảng kết quả (copy cho mỗi nhóm)

| ID | Ưu tiên | Kết quả mong đợi | Thực tế | Trạng thái | Ghi chú |
|---|---|---|---|---|---|
| UC-XXX-01 | P0 | ... |  |  |  |

---

## 2. Ma trận bao phủ (Traceability Matrix)

| Vai trò | Nhóm chức năng (theo spec đề bài) | Dải UC |
|---|---|---|
| Chung | Đăng ký/đăng nhập/đăng xuất, RBAC | UC-AUTH |
| Hội viên (Member) | Hồ sơ, gói, xem lớp, đặt/huỷ, lịch cá nhân, kế hoạch & phản hồi, thông báo | UC-MEM |
| Lễ tân (Receptionist) | Tra cứu, tạo hội viên, gói/bảo lưu, đặt/huỷ lớp hộ, điểm danh, thu tiền, in hoá đơn/hoàn tiền, hỗ trợ | UC-RCP |
| HLV (Coach) | Lịch dạy, roster, hồ sơ/mục tiêu HV, kế hoạch tập, kết quả buổi tập, thông báo, điểm danh | UC-COA |
| Quản lý (Center Manager) | Nhân sự, gói, lớp/lịch, báo cáo doanh thu, báo cáo lấp đầy, phân quyền, nhật ký | UC-MGR |
| Bảo mật/Phân quyền | Kiểm soát truy cập, phạm vi dữ liệu | UC-SEC |

---

## 3. Chi tiết Use Case theo vai trò

### 3.1. UC-AUTH — Chung & Xác thực

| ID | Ưu tiên | Tiền điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|
| UC-AUTH-01 | P0 | Tài khoản ACTIVE | Mở `/login`, nhập `manager@nexussport.vn` / `Password@123` → Đăng nhập | Vào `/admin` (Dashboard). Không lỗi. |
| UC-AUTH-02 | P0 | — | Đăng nhập lần lượt `reception1@…`, `coach.lan@…`, `vy.nguyen@…` | Điều hướng đúng: `/desk`, `/coach`, `/app`. Menu hiển thị đúng quyền. |
| UC-AUTH-03 | P1 | — | Nhập sai mật khẩu | Báo lỗi `INVALID_CREDENTIALS`, không vào được. |
| UC-AUTH-04 | P1 | Tài khoản bị INACTIVE (xem UC-MGR-03) | Đăng nhập tài khoản đó | Báo `ACCOUNT_INACTIVE`, chặn đăng nhập. |
| UC-AUTH-05 | P1 | — | `/register` tạo hội viên mới (email/SĐT/mật khẩu) | Tạo thành công, tự đăng nhập, vào `/app`. |
| UC-AUTH-06 | P1 | Đã đăng nhập | Bấm Đăng xuất | Về `/login`; token xoá; back lại không vào được khu vực bảo vệ. |
| UC-AUTH-07 | P1 | — | Đăng ký trùng email/SĐT | Lỗi `EMAIL_TAKEN` / `PHONE_TAKEN`. |

### 3.2. UC-MEM — Hội viên (Member)

| ID | Ưu tiên | Tiền điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|
| UC-MEM-01 | P1 | Đăng nhập member | Vào `/app` (Trang chủ) | Thấy thông tin gói hiện tại, buổi sắp tới, số lượt còn lại (nếu gói giới hạn buổi). |
| UC-MEM-02 | P1 | — | `/app/profile` → sửa Họ tên/Email/Ngày sinh + Hồ sơ tập (mục tiêu, chiều cao, cân nặng, ghi chú y tế) → Lưu | Lưu thành công, dữ liệu hiển thị lại đúng. |
| UC-MEM-03 | P1 | — | `/app/profile` → Đổi mật khẩu (đúng mật khẩu cũ) | Đổi thành công; mật khẩu mới dùng để đăng nhập lại được. |
| UC-MEM-04 | P0 | Có gói đang bán | `/app/plans` → chọn gói → Thanh toán | Tạo giao dịch `PENDING`, hiện trang/QR (Mock). Hoàn tất mock → gói `ACTIVE` (xem hoá đơn). |
| UC-MEM-05 | P0 | Đăng nhập member | `/app/schedule` (Lịch lớp) | Hiện buổi học theo tuần, lọc theo bộ môn; số chỗ còn trống đúng. |
| UC-MEM-06 | P0 | Có gói ACTIVE còn hiệu lực & còn lượt; buổi `SCHEDULED` chưa bắt đầu, còn chỗ | Bấm **Đặt chỗ** ở 1 buổi | Thành công: hiện "Đã đặt"/badge; buổi xuất hiện trong "Lịch đã đặt"; gói giới hạn buổi **giảm 1 lượt**. |
| UC-MEM-07 | P1 | Member **không** có gói ACTIVE | Xem lịch lớp | Nút đặt bị chặn + cảnh báo "Cần gói tập đang hoạt động"; link chọn gói. |
| UC-MEM-08 | P0 | Đã đặt 1 buổi | Đặt lại đúng buổi đó | Lỗi `ALREADY_BOOKED` (409). |
| UC-MEM-09 | P1 | Đã đặt buổi A cùng khung giờ | Đặt buổi B trùng giờ | Lỗi `SCHEDULE_CONFLICT`. |
| UC-MEM-10 | P1 | Buổi đã đủ chỗ | Đặt buổi đó | Nút "Hết chỗ"/lỗi `SESSION_FULL`. |
| UC-MEM-11 | P0 | Đã đặt, trước giờ học | Huỷ chỗ (trên SessionBoard hoặc "Lịch đã đặt") | Trạng thái `CANCELLED`; gói giới hạn buổi **hoàn lại 1 lượt**; có thể đặt lại. |
| UC-MEM-12 | P1 | Buổi đã bắt đầu | Huỷ chỗ | Bị chặn `SESSION_STARTED`. |
| UC-MEM-13 | P1 | Có nhiều lượt đặt | Vào "Lịch đã đặt" / lịch sử | Hiển thị đúng buổi sắp tới + trạng thái (BOOKED/ATTENDED/NO_SHOW/CANCELLED). |
| UC-MEM-14 | P0 | Coach đã gửi thông báo (UC-COA-07) | Xem menu "Thông báo" | Badge đỏ + số chưa đọc (tự cập nhật ~20s). Mở `/app/notifications`, bấm "Đã đọc" → số giảm. |
| UC-MEM-15 | P1 | Coach đã giao kế hoạch tập | (màn kế hoạch/`/coach/me/workout-plans`) | Xem được kế hoạch được giao cho mình. |
| UC-MEM-16 | P2 | Coach đã ghi kết quả buổi tập | Xem phản hồi/kết quả | Hiển thị điểm/feedback của HLV cho mình. |
| UC-MEM-17 | P1 | Có giao dịch | `/app/payments` + `/app/invoices/:id` | Danh sách thanh toán + hoá đơn cá nhân đúng. |
| UC-MEM-18 | P2 | — | (nếu có) Member gửi yêu cầu hỗ trợ | **Kỳ vọng theo thiết kế hiện tại:** API `POST /support-requests` yêu cầu `RequireStaff` ⇒ Member bị `403`. Ghi nhận là **khoảng trống chức năng** nếu spec yêu cầu HV tự gửi. |

### 3.3. UC-RCP — Lễ tân (Receptionist)

| ID | Ưu tiên | Tiền điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|
| UC-RCP-01 | P0 | Đăng nhập lễ tân | `/desk/members` → tra cứu theo mã/SĐT/email | Hiện đúng hồ sơ + gói của hội viên. |
| UC-RCP-02 | P0 | — | Tạo **hội viên walk-in** (họ tên, SĐT bắt buộc) | Tạo thành công, hồ sơ + mã hội viên sinh ra; đăng nhập được (nếu có mật khẩu). |
| UC-RCP-03 | P1 | Hội viên có gói ACTIVE | Bảo lưu gói (freeze) với ngày/ lý do; sau đó mở bảo lưu (unfreeze) | Trạng thái `FROZEN` rồi về `ACTIVE`; ngày kết thúc được cộng dồn số ngày bảo lưu. |
| UC-RCP-04 | P0 | Chọn hội viên + gói | `/desk` (Thu tiền tại quầy) → chọn phương thức (Tiền mặt/Thẻ/CK) → nhận tiền → Xác nhận | Tạo payment + hoá đơn; hiện màn "Thu tiền thành công", tiền thừa (nếu có), in được hoá đơn. |
| UC-RCP-05 | P1 | Có giao dịch PAID | `/desk/payments` → chọn giao dịch → Hoàn tiền (lý do) | Trạng thái `REFUNDED`; gói liên quan cập nhật/huỷ phù hợp. |
| UC-RCP-06 | P0 | Hội viên có gói hợp lệ | `/desk/checkin` → nhập mã/SĐT → (chọn buổi đã đặt nếu có) → **Check-in** | Tạo bản ghi check-in `ALLOWED` (hoặc `WARNING` nếu sắp hết hạn/0 lượt còn lại); buổi học chuyển `ATTENDED` nếu đính kèm booking. |
| UC-RCP-07 | P1 | Vừa check-in < 15 phút | Check-in lại cùng hội viên | Lỗi `DUPLICATE_CHECKIN_CONFLICT`. |
| UC-RCP-08 | P1 | Có check-in chưa checkout hôm nay | Bấm **Check-out** | Ghi nhận `CheckedOutAt`; danh sách cập nhật. |
| UC-RCP-09 | P1 | — | `/desk/checkin` xem danh sách hôm nay, lọc theo từ khóa/trạng thái | Danh sách đúng, có tổng số & số cảnh báo. |
| UC-RCP-10 | P0 | Buổi còn chỗ, HV có gói | `/desk/schedule` → "Đặt hộ" → chọn hội viên → xác nhận | Tạo booking hộ thành công (status BOOKED); sĩ số +1; gói HV trừ lượt. |
| UC-RCP-11 | P1 | Có booking của HV | Huỷ đặt hộ tại quầy | Booking `CANCELLED`; sĩ số −1; hoàn lượt cho gói giới hạn. |
| UC-RCP-12 | P1 | Buổi có học viên đã đặt | Mở "Học viên" (roster) → điểm danh/noshow từng người | Booking chuyển `ATTENDED` / `NO_SHOW`; hiển thị đúng. |
| UC-RCP-13 | P0 | — | `/desk/support` → tạo yêu cầu (loại/ưu tiên/tiêu đề/nội dung) → lọc danh sách → cập nhật `PENDING→IN_PROGRESS→RESOLVED` (kèm ghi chú) | Tạo & cập nhật thành công; **giải quyết mà thiếu ghi chú → lỗi VALIDATION**. |
| UC-RCP-14 | P1 | Đã thu tiền | `/desk/payments` xem danh sách giao dịch đã thu | Đúng thông tin, lọc theo trạng thái/phương thức/ngày. |

### 3.4. UC-COA — Huấn luyện viên (Coach)

| ID | Ưu tiên | Tiền điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|
| UC-COA-01 | P0 | Đăng nhập coach | `/coach` | Hiện lịch dạy của chính mình theo tuần. |
| UC-COA-02 | P0 | Buổi do coach phụ trách có học viên | Mở roster 1 buổi | Danh sách học viên (loại booking đã huỷ), trạng thái + giờ check-in. |
| UC-COA-03 | P1 | — | Xem hồ sơ/mục tiêu 1 học viên thuộc lớp mình | Hiển thị hồ sơ + mục tiêu tập. **HV ngoài lớp → 403.** |
| UC-COA-04 | P0 | — | `/coach/workout-plans` → tạo kế hoạch (chọn HV/lớp, tiêu đề, bài tập) | Tạo thành công, trạng thái `DRAFT`. Thiếu tiêu đề / không chọn HV-lớp → VALIDATION. |
| UC-COA-05 | P1 | Có kế hoạch | Sửa nội dung/trạng thái (`ACTIVE/COMPLETED/ARCHIVED`) | Cập nhật đúng; chỉ sửa kế hoạch của mình (kế hoạch HLV khác → 403). |
| UC-COA-06 | P0 | Buổi do coach dạy | Ghi kết quả: `attendanceStatus`, `performanceScore` (1–5), feedback, progress | Lưu (upsert theo buổi+học viên). Điểm ngoài 1–5 → VALIDATION. |
| UC-COA-07 | P0 | — | `/coach/notifications` → chọn nhiều HV / theo lớp / tất cả → Gửi | Gửi 1 lượt (bulk/broadcast); học viên nhận được (UC-MEM-14). |
| UC-COA-08 | P1 | Buổi do coach dạy | Điểm danh học viên (checkin/noshow) trong roster/lớp mình | Cập nhật trạng thái đúng; buổi của HLV khác → 403. |
| UC-COA-09 | P2 | Đã có kết quả | Xem lịch sử kết quả/tiến độ học viên | Hiển thị danh sách kết quả theo thời gian. |
| UC-COA-10 | P2 | — | AI gợi ý bài tập (nếu có) | **Hiện chưa triển khai** — ghi `N/A`/khoảng trống nếu spec yêu cầu. |

### 3.5. UC-MGR — Quản lý trung tâm (Center Manager)

| ID | Ưu tiên | Tiền điều kiện | Các bước | Kết quả mong đợi |
|---|---|---|---|---|
| UC-MGR-01 | P0 | Đăng nhập manager | `/admin` (Dashboard) | Hiển thị doanh thu hôm nay/tháng, giao dịch, gói đang hoạt động, hội viên, sắp hết hạn. |
| UC-MGR-02 | P0 | — | Tạo tài khoản nhân viên (Coach/Lễ tân/Quản lý) | Tạo thành công (201, có Location); đăng nhập được. |
| UC-MGR-03 | P0 | Có tài khoản nhân viên | Vô hiệu hoá tài khoản (`DELETE /users/{id}`) | Tài khoản chuyển `INACTIVE`; đăng nhập bị chặn (UC-AUTH-04). |
| UC-MGR-04 | P1 | — | Quản lý gói tập: tạo/sửa gói (mã, thời hạn, số buổi, giá) | Lưu thành công; **trùng mã → 409 CONFLICT** (mã in hoá đơn). |
| UC-MGR-05 | P1 | — | `/admin/classes` quản lý sân/bộ môn/lớp & lịch, mở roster | CRUD lớp/lịch hoạt động; xem & điểm danh roster được. |
| UC-MGR-06 | P0 | Có giao dịch trong kỳ | Báo cáo doanh thu theo ngày & phương thức | Số liệu khớp tổng giao dịch PAID. |
| UC-MGR-07 | P1 | Có buổi học | Báo cáo lấp đầy lớp (occupancy/fill rate) | Tỷ lệ lấp đầy = enrolled/maxCapacity đúng. |
| UC-MGR-08 | P1 | — | Báo cáo gói thành viên (active/expired/pending) | Số liệu khớp DB. |
| UC-MGR-09 | P1 | Sau khi có thao tác quan trọng | Xem nhật ký (audit logs) | Thấy các bản ghi như CREATE_USER, DEACTIVATE_USER, ... |
| UC-MGR-10 | P1 | Đã đăng nhập quản lý ở `/admin` | Vào `/desk/*` (dùng chung staff layout) | Được phép dùng các màn nghiệp vụ (nếu policy cho phép) hoặc ghi nhận chặn — kiểm theo hành vi thực tế. |

### 3.6. UC-SEC — Bảo mật & Phân quyền (cross-cutting)

| ID | Ưu tiên | Các bước | Kết quả mong đợi |
|---|---|---|---|
| UC-SEC-01 | P0 | Member gọi API staff (vd `GET /support-requests`, `GET /checkins/today`) | `403 Forbidden`. |
| UC-SEC-02 | P0 | Coach/Lễ tân gọi API riêng của Manager (vd tạo user) | `403` (trừ khi thiết kế cho phép). |
| UC-SEC-03 | P0 | Coach xem hồ sơ học viên **không** thuộc lớp mình | `403`. |
| UC-SEC-04 | P1 | Dùng access token hết hạn | `401`/tự refresh; hết hạn hoàn toàn → về `/login`. |
| UC-SEC-05 | P0 | Member gọi `GET /bookings` (không phải `/me`) | Chỉ trả booking **của chính mình** (server ép `MemberId = CurrentUserId`). |
| UC-SEC-06 | P0 | Coach gọi `GET /bookings` | Chỉ thấy booking thuộc **buổi mình dạy** (ép `CoachId = CurrentUserId`). |
| UC-SEC-07 | P1 | Truy cập URL sai vai trò (vd Member mở `/admin`) | Redirect/chặn về trang phù hợp (`RequireRole`). |

---

## 4. Kịch bản End-to-End liên vai trò (E2E)

> Mục đích: kiểm tra luồng dữ liệu xuyên vai trò (không chỉ từng màn rời rạc).

### E2E-01 — Đăng ký gói → đặt lớp → điểm danh → báo cáo
1. **Member** (`vy.nguyen`): mua/gia hạn gói → `ACTIVE`.
2. **Member**: đặt chỗ 1 buổi sắp tới → `BOOKED` (trừ lượt).
3. **Lễ tân** (`/desk/schedule`): thấy sĩ số +1; nếu cần đặt hộ thêm 1 HV khác.
4. **Coach** (`/coach/teaching`): roster buổi có đủ HV; **điểm danh** HV đã tới → `ATTENDED`.
5. **Lễ tân** (`/desk/checkin`): check-in HV tại quầy (nếu HV tới trực tiếp) — kiểm tra cảnh báo gói.
6. **Manager** (`/admin`): báo cáo doanh thu & occupancy phản ánh đúng (gói đã bán, buổi đã lấp đầy).

Kỳ vọng: dữ liệu nhất quán giữa các màn; trạng thái booking/gói/doanh thu khớp nhau.

### E2E-02 — Bảo lưu & hoàn lượt
1. **Lễ tân**: bảo lưu gói của `hung.pham` (FROZEN) → thử check-in ⇒ `SUBSCRIPTION_FROZEN`.
2. **Lễ tân**: mở bảo lưu (unfreeze) → ngày kết thúc + số ngày bảo lưu.
3. **Member** `hung.pham`: đặt lớp lại được; huỷ ⇒ hoàn lượt.

### E2E-03 — Thông báo từ Coach tới nhiều học viên
1. **Coach**: gửi thông báo theo lớp (nhiều HV).
2. **Member** (các HV trong lớp): badge đỏ + số; mở đọc; đánh dấu đã đọc ⇒ số giảm.
3. Kiểm tra HV **không** thuộc lớp không nhận được.

### E2E-04 — Yêu cầu hỗ trợ
1. **Lễ tân**: tạo ticket (ưu tiên `URGENT`).
2. Cập nhật `IN_PROGRESS` → `RESOLVED` kèm ghi chú.
3. Thử `RESOLVED` không ghi chú ⇒ VALIDATION.

---

## 5. Checklist hồi quy sau merge (Regression)

| # | Kiểm tra | UC liên quan | Kết quả |
|---|---|---|---|
| 1 | Member → Lịch lớp không còn "Yêu cầu không hợp lệ"; hiện buổi & đặt chỗ được | UC-MEM-05/06 | |
| 2 | Member xem chỗ đã đặt & huỷ được | UC-MEM-11/13 | |
| 3 | Member → Thông báo: badge đỏ + số; "Đã đọc" giảm số | UC-MEM-14 | |
| 4 | Coach gửi thông báo nhiều người / theo lớp / tất cả | UC-COA-07 | |
| 5 | Coach/Lễ tân điểm danh: checkin / no-show | UC-RCP-12, UC-COA-08 | |
| 6 | Lễ tân: tạo hội viên, thu tiền, in hoá đơn, hoàn tiền | UC-RCP-02/04/05 | |
| 7 | Lễ tân: check-in/check-out + chống trùng 15' | UC-RCP-06/07/08 | |
| 8 | Lễ tân: bảo lưu/mở bảo lưu gói | UC-RCP-03 | |
| 9 | Yêu cầu hỗ trợ: tạo/lọc/cập nhật + validate ghi chú | UC-RCP-13 | |
| 10 | Manager: Dashboard, tạo/vô hiệu hoá nhân viên, báo cáo | UC-MGR-01/02/03/06 | |
| 11 | RBAC: chặn truy cập chéo vai trò | UC-SEC-* | |

---

## 6. Mẫu báo cáo tổng hợp cuối vòng

```
Vòng test:        (vd Merge dev→test, ngày ...)
Người test:       ...
Môi trường:       local | staging (DB: ...)
Trình duyệt:      Chrome/Edge version ...

Tổng số UC:       ___
PASS:             ___
FAIL:             ___   (liệt kê ID + mã lỗi + severity)
BLOCKED:          ___
N/A:              ___

Lỗi nghiêm trọng (S1/S2): ...
Ghi chú/khoảng trống chức năng: (vd Member tự gửi yêu cầu hỗ trợ; AI gợi ý)
Kết luận:         GO / NO-GO
```

---

## 7. Ghi chú các "khoảng trống" đã biết (để không tính là bug)
- **Member tự gửi yêu cầu hỗ trợ:** controller `SupportRequests` yêu cầu `RequireStaff` ⇒ Member nhận `403`. Nếu spec bắt buộc HV tự gửi, cần bổ sung policy cho Member.
- **AI gợi ý (Flow 5/6):** chưa triển khai — đánh `N/A`.
- **Cảnh báo gói khi check-in:** trạng thái `WARNING` chỉ hiển thị, không chặn; `DENIED` khi gói hết hạn/bảo lưu/không có.
