# Flow 3 — Payment, Invoice & Report

Thanh toán **giả lập** có mã QR, thu tiền tại quầy, hoá đơn, hoàn tiền và dashboard báo cáo.

---

## 1. Tổng quan luồng

```
                         ┌─────────────── ConfirmPaidAsync (1 transaction) ───────────────┐
Member checkout (QR) ─┐  │ khoá member → payment → subscription                           │
                      ├─►│ payment PENDING → PAID                                         │
Lễ tân thu tại quầy ──┘  │ subscription PENDING_PAYMENT → ACTIVE (tính lại ngày)          │
                         │ tạo invoice (snapshot khách + gói) → audit_log                  │
                         └─────────────────────────────────────────────────────────────────┘
```

- **Gia hạn sớm không mất ngày**: nếu còn gói ACTIVE, gói mới bắt đầu ngay sau `end_date` của gói đang chạy (tính **tại thời điểm thanh toán**, không phải lúc tạo đơn).
- `end_date = start_date + duration_days − 1` (gói 30 ngày từ 01/12 → 30/12, khớp seed).
- Mã: `PAY-yyyyMM-{paymentId}` và `INV-yyyyMM-{paymentId}` (cùng format seed.sql, luôn duy nhất).
- Subscription **chỉ ACTIVE khi có payment PAID**. Endpoint cũ `POST /memberships/subscriptions/{id}/activate` đã bị bỏ.

### Kênh 1 — Member thanh toán online (QR giả lập)

1. `POST /api/v1/payments/checkout { planId }` → trả `qrCodeDataUrl`, `payUrl`, `expiresAt` (15 phút).
   - Bấm lại cùng gói khi đơn còn hạn ⇒ trả **lại đơn cũ** (`isExistingOrder: true`), không tạo đơn trùng.
   - Chọn gói khác ⇒ đơn chờ cũ tự huỷ.
2. FE hiển thị QR, **poll** `GET /api/v1/payments/{id}` mỗi 2 giây.
3. Người dùng mở `payUrl` (bấm link hoặc quét QR) → trang cổng giả lập `/mock-gateway/pay.html` → bấm **Thanh toán thành công / thất bại**.
4. Cổng ký HMAC và gửi IPN về `PaymentService.HandleGatewayCallbackAsync` (idempotent: gọi 2 lần vẫn chỉ 1 hoá đơn).
5. FE thấy `status = PAID` → gọi `GET /api/v1/payments/{id}/invoice` để hiển thị/in.

### Kênh 2 — Lễ tân thu tại quầy (1 bước)

`POST /api/v1/payments/counter`

```jsonc
// Đơn mới
{ "memberId": 9, "planId": 1, "paymentMethod": "CASH", "amountReceived": 1000000 }
// Thu tiền cho đơn đã có (VD hội viên đặt online nhưng ra quầy trả)
{ "subscriptionId": 5, "paymentMethod": "CARD_POS", "gatewayRef": "POS-VCB-123" }
```

Trả về `payment` + `invoice` + `changeAmount` (tiền thối) ⇒ in hoá đơn ngay.

---

## 2. Danh sách endpoint

| Method | Route | Quyền | Mô tả |
|---|---|---|---|
| POST | `/api/v1/payments/checkout` | MEMBER | Tạo đơn online, trả QR |
| GET | `/api/v1/payments/my` | MEMBER | Lịch sử giao dịch của tôi |
| POST | `/api/v1/payments/counter` | STAFF | Thu tại quầy → PAID → hoá đơn |
| GET | `/api/v1/payments?memberId&status&paymentMethod&from&to` | STAFF | Tra cứu giao dịch |
| GET | `/api/v1/payments/{id}` | Chủ đơn / STAFF | Chi tiết (dùng để poll) |
| GET | `/api/v1/payments/{id}/invoice` | Chủ đơn / STAFF | Hoá đơn |
| POST | `/api/v1/payments/{id}/cancel` | Chủ đơn / STAFF | Huỷ đơn đang chờ |
| POST | `/api/v1/payments/{id}/refund` | CENTER_MANAGER | Hoàn tiền (bắt buộc `reason`), huỷ gói |
| POST | `/api/v1/payments/gateway/ipn` | Public + chữ ký HMAC | Cổng gọi về |
| GET | `/api/v1/mock-gateway/payments/{code}` | Public | Dữ liệu trang cổng giả lập |
| POST | `/api/v1/mock-gateway/payments/{code}/simulate` | Public | Giả lập kết quả thanh toán |
| GET | `/api/v1/reports/summary` | CENTER_MANAGER | KPI: doanh thu, gói active, sắp hết hạn… |
| GET | `/api/v1/reports/daily-revenue?from&to` | CENTER_MANAGER | Doanh thu theo ngày & kênh |
| GET | `/api/v1/reports/class-occupancy?from&to` | CENTER_MANAGER | Tỷ lệ lấp đầy lớp |
| GET | `/api/v1/reports/membership-overview` | CENTER_MANAGER | Số gói theo trạng thái |
| GET | `/api/v1/reports/member-growth?from&to` | CENTER_MANAGER | Hội viên mới theo tháng |

Mã lỗi mới (trong `ErrorCodes`): `PAYMENT_STATUS_CONFLICT` (409), `SUBSCRIPTION_STATUS_CONFLICT` (409), `PAYMENT_EXPIRED` (400), `AMOUNT_RECEIVED_INSUFFICIENT` (400), `GATEWAY_SIGNATURE_INVALID` (400), `INVOICE_NOT_FOUND` (404).

---

## 3. Job chạy nền

`API/BackgroundJobs/PaymentMaintenanceJob.cs` — mỗi `Payment:MaintenanceIntervalSeconds` (60s):

- Đơn online `PENDING` quá `Payment:PendingTimeoutMinutes` (15') ⇒ payment `FAILED`, subscription `CANCELLED`.
- Gói `ACTIVE` có `end_date < hôm nay` ⇒ `EXPIRED`.

> Lưu ý: đơn `PENDING` mẫu trong seed (payment 5 của Vũ Hải Nam, tạo 30/11) sẽ bị job huỷ ngay lần chạy đầu — đúng nghiệp vụ.

---

## 4. Cấu hình (`appsettings.json` → `Payment`)

```json
"Payment": {
  "Gateway": "Mock",                 // "Mock" (giả lập) | "VietQr" (chuyển khoản ngân hàng thật)
  "PendingTimeoutMinutes": 15,       // giữ đơn chờ — chế độ Mock
  "MaintenanceIntervalSeconds": 60,
  "MockGateway": {
    "PublicBaseUrl": "http://localhost:5158",
    "Secret": "mock-gateway-secret-change-me"
  },
  "VietQr": {
    "BankBin": "", "BankName": "", "AccountNo": "", "AccountName": "",
    "PendingTimeoutMinutes": 1440    // giữ đơn chờ — chế độ VietQR (24 giờ để kịp đối chiếu sao kê)
  }
}
```

### 4.1. Bật VietQR (QR chuyển khoản ngân hàng thật)

⚠️ Ở chế độ này **tiền thật** sẽ vào tài khoản cấu hình. **Không** ghi số tài khoản vào `appsettings.json` (file có trên git) — dùng user-secrets:

```cmd
cd src\SportsCenterManagement.API
dotnet user-secrets set "Payment:Gateway" "VietQr"
dotnet user-secrets set "Payment:VietQr:BankBin" "970436"
dotnet user-secrets set "Payment:VietQr:BankName" "Vietcombank"
dotnet user-secrets set "Payment:VietQr:AccountNo" "<so tai khoan>"
dotnet user-secrets set "Payment:VietQr:AccountName" "<TEN CHU TK IN HOA KHONG DAU>"
```

Quay lại giả lập: `dotnet user-secrets set "Payment:Gateway" "Mock"`.
Cấu hình sai (BIN không đủ 6 số, thiếu số TK) ⇒ API dừng ngay khi khởi động kèm thông báo lỗi rõ ràng.

### 4.2. Bật payOS (tiền thật, tự xác nhận — không cần lễ tân)

Đơn được kích hoạt tự động theo 2 đường: **webhook** payOS gọi về khi nhận tiền, và **tra cứu trạng thái**
mỗi khi màn hình QR của khách hỏi lại (chạy được cả trên localhost, không cần webhook).

Chạy script ở thư mục gốc repo — nhập 3 khoá (lấy ở my.payos.vn → Kênh thanh toán), lưu bằng user-secrets:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1           # nhập khoá + bật payOS
powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1 -Status   # xem đã cấu hình chưa (không in khoá)
powershell -ExecutionPolicy Bypass -File .\setup-payos.ps1 -Off      # quay lại Mock
```

Rồi khởi động lại API. Các giá trị không bí mật (đổi trong `appsettings.json` nếu cần):
`Payment:PayOs:ReturnUrl`, `CancelUrl` (mặc định `http://localhost:5173/app/plans`), `PendingTimeoutMinutes` (mặc định 15).

- **payOS không có môi trường test** — thử bằng một gói giá thấp; tiền vào tài khoản ngân hàng của chủ tài khoản payOS.
- **Webhook (tuỳ chọn)**: `POST /api/v1/payments/payos/webhook`, khai báo ở my.payos.vn. Máy cá nhân cần địa chỉ public (VD `ngrok http 5158`).
- **Dùng chung 1 tài khoản payOS trong nhóm**: chủ tài khoản gửi khoá qua tin nhắn riêng (không gửi nhóm chung, không commit).
  Một kênh chỉ có 1 webhook URL ⇒ chỉ trỏ về **một** backend (bản deploy / máy demo); các máy khác vẫn tự xác nhận
  bằng tra cứu trạng thái. Xong đồ án thì tạo lại khoá mới.
- Tiền vào mà không kích hoạt được đơn (thiếu tiền, đơn đã huỷ) ⇒ ghi nhật ký hệ thống `PAYOS_PAID_NOT_APPLIED` để quản lý xử lý.

Mã BIN một số ngân hàng (NAPAS):

| Ngân hàng | BIN | Ngân hàng | BIN |
|---|---|---|---|
| Vietcombank | 970436 | MB Bank | 970422 |
| VietinBank | 970415 | Techcombank | 970407 |
| BIDV | 970418 | ACB | 970416 |
| Agribank | 970405 | VPBank | 970432 |
| Sacombank | 970403 | TPBank | 970423 |

Hãy quét thử QR bằng app ngân hàng của chính bạn trước khi dùng — app phải hiện đúng tên chủ tài khoản.

### 4.2. Luồng VietQR

1. Member `POST /payments/checkout` ⇒ response có `gateway: "VietQr"`, `payUrl: null`, `bankTransfer { bankName, accountNo, accountName, amount, transferContent }` và QR.
2. QR theo chuẩn EMVCo/NAPAS, **sinh ngay trên server** (không gọi dịch vụ ngoài): app ngân hàng tự điền ngân hàng, số TK, số tiền, nội dung `PAY2026120006` (mã giao dịch bỏ dấu gạch — vì nhiều ngân hàng tự xoá ký tự đặc biệt).
3. Ngân hàng **không** báo về hệ thống ⇒ đơn giữ `PENDING` (tối đa 24 giờ).
4. Lễ tân xem `GET /payments?status=PENDING`, đối chiếu sao kê theo nội dung CK, rồi xác nhận:
   ```json
   POST /api/v1/payments/counter
   { "subscriptionId": 17, "paymentMethod": "BANK_TRANSFER", "gatewayRef": "FT26335123456" }
   ```
   ⇒ PAID, gói ACTIVE, xuất hoá đơn. Trang của member đang poll sẽ tự hiện hoá đơn.
5. Trang cổng giả lập và nút "giả lập thanh toán" **bị khoá** (`GATEWAY_SIMULATION_DISABLED`) — không ai tự xác nhận được tiền thật.

Muốn tự động xác nhận (không cần lễ tân): tích hợp webhook SePay/Casso → tìm payment theo nội dung CK → gọi chung luồng `ConfirmPaidAsync`.

**Quét QR bằng điện thoại thật**: điện thoại không truy cập được `localhost` của máy tính. Đổi `PublicBaseUrl` thành IP LAN (VD `http://192.168.1.10:5158`), chạy API với `--urls http://0.0.0.0:5158` và cho phép cổng qua Windows Firewall; điện thoại và máy tính cùng Wi-Fi.

---

## 5. Test nhanh bằng giao diện

1. Chạy API: `dotnet run` trong `src/SportsCenterManagement.API`.
2. Chạy FE test: trong `frontend/` → `npm install` (lần đầu) → `npm run dev` → mở `http://localhost:5173/payment-test.html`.
3. Đăng nhập `hung.pham@gmail.com` → chọn gói → **Thanh toán QR** → bấm "Mở trang cổng thanh toán" → **Xác nhận thanh toán thành công** → trang test tự chuyển sang hoá đơn → **In / Lưu PDF**.
4. Đăng nhập `reception1@nexussport.vn` → thu tiền tại quầy cho Member ID 9.
5. Đăng nhập `manager@nexussport.vn` → xem dashboard.

---

## 6. Chuyển sang cổng thật (VNPay / MoMo)

1. Viết class mới implement `IPaymentGateway` (Infrastructure/Payments).
2. Đổi 1 dòng DI trong `InfrastructureServiceExtensions`: `AddSingleton<IPaymentGateway, VnPayGateway>()`.
3. Xoá `MockGatewayController` + `wwwroot/mock-gateway/`.
`PaymentService` giữ nguyên.
