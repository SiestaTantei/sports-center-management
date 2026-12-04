# Tóm tắt thay đổi & kịch bản demo

> Nhánh: `feature/booking-attendance` · Ngày: 03/12/2026

---

## Phần 1 — Những gì đã sửa / thêm

### 1.1 Quản lý hội viên & huấn luyện viên (Manager)

**Backend (Flow 1 — Users)**

| Thay đổi | Chi tiết |
|---|---|
| Danh sách trả kèm hồ sơ | `GET /users` giờ có `memberProfile` / `coachProfile` (trước luôn `null`). **Ẩn** `medicalNotes`, `emergencyContact` ở danh sách — chỉ xem ở `GET /users/{id}`. |
| Siết quyền lễ tân | Lễ tân chỉ **tạo** và **sửa** tài khoản `MEMBER`. Tạo/sửa COACH, RECEPTIONIST, CENTER_MANAGER → 403. |
| Chặn tự khoá mình | Không ai tự vô hiệu hoá / đổi trạng thái tài khoản của chính mình. |
| API mới `PATCH /users/{id}/status` | Manager chuyển `ACTIVE` ↔ `INACTIVE` ↔ `LOCKED`, kèm lý do, ghi audit log. |
| API mới `PUT /users/{id}/coach-profile` | Manager sửa giới thiệu, chuyên môn, chứng chỉ, số năm kinh nghiệm của HLV. |

**Frontend** — 2 mục menu mới cho Manager: **Hội viên** (`/admin/members`), **Huấn luyện viên** (`/admin/coaches`)
- Bảng có tìm kiếm (tên / SĐT / email), lọc trạng thái, phân trang.
- Thêm tài khoản mới; xem chi tiết & sửa thông tin cơ bản.
- Hội viên: xem hồ sơ tập luyện đầy đủ + các gói tập gần đây.
- HLV: sửa hồ sơ chuyên môn (chuyên môn nhập cách nhau dấu phẩy).
- Vô hiệu hoá / khoá / kích hoạt lại, có xác nhận và ô lý do.

### 1.2 Tạo lớp & phân công HLV (Manager)

**Backend (Flow 2 — Classes)**
- API mới `POST /class-sessions/bulk` — xếp lịch **lặp lại hằng tuần** cho 1 lớp.
  - `dryRun: true` để xem trước, không ghi DB.
  - Buổi trùng phòng / trùng HLV / đã qua → tự bỏ qua, không chặn cả đợt.
  - Tối đa 100 buổi, ~6 tháng mỗi lần; ngày giờ theo giờ Việt Nam.
  - Ghi DB một lần — nếu có người xếp trùng đúng lúc đó thì không tạo buổi nào.
- Tạo/sửa lớp, đổi HLV buổi học dùng lại API sẵn có.

**Frontend** — trang **Lớp học & lịch** (`/admin/classes`)
- **Tạo / sửa lớp**: mã lớp tự gợi ý, HLV đúng chuyên môn lên đầu (★), chọn phòng → sức chứa tự điền, nút "Tạo & xếp lịch ngay".
- **Xếp lịch**: chọn lớp → tự điền HLV/phòng/thứ/giờ; chế độ *Lặp lại hằng tuần* hoặc *Một buổi*; tự kiểm tra trùng khi đang nhập; gợi ý HLV / phòng đang trống.
- **Đổi HLV**: bấm tên HLV ở bảng buổi học → chọn người rảnh; tuỳ chọn áp dụng cho mọi buổi sắp tới của lớp.
- Bảng buổi học chuyển được tuần trước / tuần sau.

### 1.3 Kiểm thử
- 50/50 unit test qua (thêm 15 test: `UserServiceTests`, test xếp lịch hàng loạt trong `ClassServiceTests`).
- `tsc` + `vite build` qua. Đã gọi thử API thật cho các luồng chặn quyền và xem trước lịch.

---

## Phần 2 — Kịch bản demo

### Chuẩn bị (trước khi demo 10 phút)

1. Bật **Docker Desktop** (Postgres `scms_postgres`, cổng 5433).
2. Chạy API (`http://localhost:5158`) và frontend (`http://localhost:5173`).
3. Mở 2 cửa sổ trình duyệt: 1 cửa sổ thường + 1 cửa sổ **ẩn danh**, để đăng nhập 2 role cùng lúc.
4. Tài khoản mẫu (mật khẩu đều là `Password@123`; ở màn đăng nhập có nút đăng nhập nhanh):

| Role | Email |
|---|---|
| Quản lý | `manager@nexussport.vn` |
| Lễ tân | `reception1@nexussport.vn` |
| HLV | `coach.lan@nexussport.vn` |
| Hội viên có sẵn | `hung.pham@gmail.com` |

> ⚠️ **Thanh toán QR**: nếu máy đang cấu hình `Payment:Gateway=VietQr`, mã QR là **tài khoản ngân hàng thật**.
> **Không quét / chuyển tiền** khi demo — dùng bước *lễ tân xác nhận* (Cảnh 3). Che thông tin tài khoản nếu chụp màn hình / chiếu.
> Muốn demo cổng thanh toán giả lập thì đổi `Payment:Gateway=Mock` (xem cuối tài liệu).

> 💡 **Vì sao Manager đi trước?** DB hiện **không có buổi học nào trong tương lai**, nên hội viên chưa có lớp để đặt.
> Cảnh 1 tạo lịch trước, trong đó có **1 buổi bắt đầu sau ~20 phút** để Cảnh 5 điểm danh được
> (điểm danh mở từ 30 phút trước giờ học).

---

### Cảnh 1 — Quản lý thiết lập trung tâm  *(~5 phút)*

Đăng nhập **Quản lý**.

1. **Tổng quan** — giới thiệu nhanh doanh thu, số hội viên, tỷ lệ lấp đầy.
2. **Huấn luyện viên**
   - Mở chi tiết **Phạm Ngọc Lan** → giới thiệu hồ sơ chuyên môn (Yoga, Pilates…).
   - *(Tuỳ chọn)* **Thêm huấn luyện viên** → nhập tên, SĐT, email, mật khẩu → mở chi tiết → điền chuyên môn `Yoga` → **Lưu hồ sơ**.
3. **Lớp học & lịch → Tạo lớp**
   - Tên: `Yoga tối thư giãn` · Bộ môn: **Yoga** → mã lớp tự gợi ý `YOGA-TTG`.
   - Ô HLV: **Phạm Ngọc Lan ★ đúng chuyên môn** đứng đầu → chọn.
   - Chọn phòng → sức chứa tự điền. Chọn thời lượng **60′**.
   - Bấm **Tạo & xếp lịch ngay**.
4. **Xếp lịch lặp lại** (hộp thoại tự mở với lớp vừa tạo)
   - Bấm nhanh **T2 · T4 · T6**, giờ `18:00`, bấm **4 tuần**.
   - Chỉ vào khung xem trước: *"12 / 12 buổi trống lịch"* → bấm **Tạo 12 buổi**.
   - Cột *Lịch* của lớp tự điền `T2, T4, T6 - 18:00`.
5. **Tạo buổi để điểm danh** — bấm **Xếp lịch** → chọn lớp vừa tạo → **Một buổi** → ngày **hôm nay**, giờ = **bây giờ + 20 phút** → **Tạo 1 buổi**.
6. **Demo chặn trùng lịch** — bấm **Xếp lịch** → **Một buổi** → chọn đúng ngày giờ của buổi vừa tạo, cùng HLV Lan, **phòng khác**
   → hiện lỗi *"HLV đã có lịch dạy khác"* kèm danh sách **HLV đang rảnh** → bấm 1 tên để đổi → hết lỗi. Bấm **Huỷ** (không cần tạo).

---

### Cảnh 2 — Hội viên mới: đăng ký → xem gói → mua gói  *(~4 phút)*

Mở **cửa sổ ẩn danh** → `http://localhost:5173`.

1. Màn **Đăng nhập** → bấm **Đăng ký hội viên**.
2. Điền **Họ và tên**, **Email** (VD `demo.member1@gmail.com`), **Mật khẩu**; số điện thoại không bắt buộc → **Đăng ký**.
3. Hệ thống tự đăng nhập và chuyển tới **Chọn gói tập**:
   - Gói Cơ Bản 1 Tháng (12 buổi) — 900.000đ
   - Gói Không Giới Hạn 1 Tháng — 1.400.000đ
   - Gói Vàng 3 Tháng — 3.360.000đ
4. Chọn **Gói Cơ Bản 1 Tháng** → xem **Tóm tắt đơn** → **Thanh toán bằng QR**.
5. Màn **Quét mã để thanh toán**: mã QR, thông tin chuyển khoản, **Nội dung CK** (có nút sao chép), đồng hồ *Giữ đơn* đếm ngược.
   → Nói: *"Khách chuyển khoản, lễ tân đối chiếu là gói tự kích hoạt"*. **Để nguyên màn hình này**, chuyển sang cửa sổ Lễ tân.

---

### Cảnh 3 — Lễ tân xác nhận chuyển khoản  *(~2 phút)*

Cửa sổ thường → đăng xuất Quản lý → đăng nhập **Lễ tân** → trang **Thu tiền tại quầy**.

1. Khung **Chờ đối chiếu chuyển khoản**: thấy đơn của hội viên vừa đăng ký → **Xác nhận**.
2. Quay lại cửa sổ hội viên: trang **tự cập nhật** sang *"Thanh toán thành công!"* (không cần F5) → bấm **Xem hoá đơn**.

---

### Cảnh 4 — Hội viên đặt lớp  *(~2 phút)*

Vẫn ở cửa sổ hội viên.

1. **Tổng quan**: thẻ gói đang hoạt động — tên gói, hạn dùng, số buổi còn lại **12**.
2. **Lịch lớp** → tìm buổi **Yoga tối thư giãn** sắp diễn ra (buổi ở Cảnh 1 bước 5) → **Đặt chỗ** → **Xác nhận**.
3. Buổi hiện trong **Lịch đã đặt**; quay lại **Tổng quan** → số buổi còn lại **11**.
4. *(Tuỳ chọn)* Đặt thêm 1 buổi tối T2 → bấm **Huỷ chỗ** → lượt tập được hoàn lại.

---

### Cảnh 5 — Huấn luyện viên điểm danh  *(~2 phút)*

Cửa sổ thường → đăng xuất → đăng nhập **HLV** (`coach.lan@nexussport.vn`).

1. **Lịch dạy**: thẻ buổi sắp tới là **Yoga tối thư giãn**.
2. Bấm **Điểm danh** → danh sách có hội viên vừa đặt → bấm **Có mặt**.
   (Nếu báo *chưa mở điểm danh* → buổi còn hơn 30 phút nữa mới bắt đầu.)

---

### Cảnh 6 — Lễ tân bán gói tại quầy & đặt hộ  *(tuỳ chọn, ~3 phút)*

Đăng nhập **Lễ tân**.

1. **Thu tiền tại quầy**:
   1. *Hội viên* → gõ `hung` → chọn **Phạm Gia Hưng**.
   2. *Gói tập* → chọn gói.
   3. *Phương thức* → **Tiền mặt**.
   4. *Khách đưa* → nhập số lớn hơn giá gói → màn hình tự tính **tiền thừa**.
   5. **Xác nhận thu tiền** → hoá đơn.
2. **Lịch lớp & đặt chỗ** → chọn buổi → **Đặt hộ** → tìm hội viên → **Xác nhận đặt chỗ**.

---

### Cảnh 7 — Quản lý xử lý tình huống  *(~3 phút)*

Đăng nhập **Quản lý**.

1. **HLV nghỉ đột xuất** — **Lớp học & lịch** → bảng *Buổi học* → bấm tên **Phạm Ngọc Lan** ở 1 buổi tối T2:
   - HLV rảnh hiện trước, HLV bận bị khoá kèm lý do.
   - Chọn HLV thay thế → tick **Áp dụng cho cả N buổi sắp tới** → **Đổi cho N+1 buổi**.
2. **Hoàn tiền** — **Giao dịch & hoàn tiền** → tab **Đã TT** → đơn của hội viên demo → **Hoàn tiền** → nhập lý do → xác nhận.
   Gói của hội viên bị huỷ.
3. **Khoá tài khoản** — **Hội viên** → tìm hội viên demo → **Vô hiệu hoá** → nhập lý do → xác nhận.
   Thử đăng nhập lại bằng tài khoản đó → báo *"Tài khoản đã bị vô hiệu hoá"*.
   Bấm **Kích hoạt** để mở lại.
4. **Phân quyền** — đăng nhập **Lễ tân**: menu không có *Hội viên / Huấn luyện viên / Lớp học*.
   API tạo tài khoản HLV bằng quyền lễ tân trả **403**.

---

## Phụ lục

### Demo bằng cổng thanh toán giả lập (không cần lễ tân)
Đổi user-secrets / `appsettings.Development.json`: `Payment:Gateway` = `Mock`, khởi động lại API.
Ở Cảnh 2 bước 5 sẽ có nút **Mở trang thanh toán** → trang cổng giả lập → bấm **Thanh toán** → trang hội viên tự chuyển sang *Thanh toán thành công*.

### Lỗi hay gặp khi demo
| Hiện tượng | Nguyên nhân / cách xử lý |
|---|---|
| Hội viên không thấy buổi nào để đặt | Chưa làm Cảnh 1 — DB không có buổi trong tương lai. |
| Không bấm được **Đặt chỗ** | Chưa có gói ACTIVE (chưa xác nhận thanh toán), hoặc đã hết số buổi. |
| Điểm danh báo chưa mở | Chỉ mở từ 30 phút trước giờ học tới 24 giờ sau khi kết thúc. |
| Không tìm thấy HLV ★ | HLV chưa ghi chuyên môn — sửa ở **Huấn luyện viên → Chi tiết**. |
| Đơn QR báo *Đã quá hạn* | Hết thời gian giữ đơn → **Huỷ đơn & chọn gói khác** rồi tạo lại. |
| API báo cổng 5158 đang dùng | Còn process API cũ chạy nền — tắt đi rồi chạy lại. |
