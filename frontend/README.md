# Nexus Sports — Web (React)

React 18 + TypeScript + Vite + React Router + TanStack Query. Giao diện theo mockup "Nexus Sports UI".

## Chạy

```powershell
# 1. Database + API (thư mục gốc)
docker compose up -d
dotnet run --project src/SportsCenterManagement.API      # http://localhost:5158

# 2. Web
cd frontend
npm install        # lần đầu
npm run dev        # http://localhost:5173
```

Vite proxy `/api` và `/mock-gateway` sang API nên **không cần cấu hình CORS**. Đổi địa chỉ API: tạo `frontend/.env.local` với `VITE_API_TARGET=http://localhost:xxxx`.

Khi chạy dev, trang đăng nhập có nút đăng nhập nhanh bằng tài khoản mẫu (mật khẩu `Password@123`).

## Màn hình theo vai trò

| Vai trò | Đường dẫn | Chức năng |
|---|---|---|
| Hội viên | `/app` | Gói hiện tại, lớp sắp tới, giao dịch gần đây, nhắc đơn chờ thanh toán |
| | `/app/plans` | Chọn gói → QR (VietQR/Mock) → tự cập nhật khi đã nhận tiền → hoá đơn |
| | `/app/schedule`, `/app/payments` | Lịch lớp theo tuần, lịch sử thanh toán |
| Lễ tân | `/desk` | Thu tiền tại quầy (tìm hội viên bằng bàn phím, gợi ý mệnh giá, tiền thối) + đối chiếu chuyển khoản |
| | `/desk/payments`, `/desk/schedule` | Tra cứu giao dịch, lịch lớp |
| Quản lý | `/admin` | KPI, doanh thu theo phương thức, lấp đầy lớp, gói theo trạng thái |
| | `/admin/payments` | Giao dịch + hoàn tiền (bắt buộc lý do) |
| | `/admin/classes` | Danh sách lớp, buổi học tuần này, huỷ buổi |
| HLV | `/coach` | Lịch dạy theo tuần, buổi kế tiếp |

Hoá đơn: `/<khu vực>/invoices/:paymentId`, có nút In / Lưu PDF (CSS in ấn đã ẩn menu).

## Cấu trúc

```
src/
  api/          client.ts (fetch + tự refresh token + lỗi tiếng Việt), endpoints.ts, types.ts
  auth/         authStore.ts (lưu phiên, đồng bộ đăng xuất giữa các tab, điều hướng theo vai trò)
  components/   layouts.tsx (sidebar/topbar/tabbar), ui.tsx (toast, dialog, badge…), SessionBoard, Pager
  lib/          format.ts (tiền, ngày giờ, nhãn trạng thái), paths.ts
  pages/        auth/ member/ desk/ admin/ coach/ shared/
  styles/       global.css (design tokens)
```

## Chưa có (chờ API)

- Đặt chỗ / huỷ đặt lớp trực tuyến (`BookingsController` chưa triển khai).
- Điểm danh học viên cho HLV.
- Đăng nhập Google trong React (trang test cũ vẫn ở `google-login-test.html`).
