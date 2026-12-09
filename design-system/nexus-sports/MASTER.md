# Nexus Sports — Design System (MASTER)

> Phương án **A "Trust"**, chốt ngày 2026-12-09. Thay cho hướng "Navy & Energy Orange" trước đó.
> Đây là nguồn sự thật duy nhất cho giao diện. Token ở [`tokens.css`](tokens.css). Code áp dụng ở `frontend/src/styles/global.css`; component dùng chung ở `frontend/src/components/kit.tsx`.

## 1. Định hướng
- **Tính cách:** SaaS sáng, sạch và đáng tin. Nội dung là trọng tâm; màu chỉ dùng để chỉ hành động và trạng thái.
- **Một màu hành động duy nhất:** xanh `--primary`. Cam chỉ là màu nhận diện (logo); navy chỉ dùng cho chữ.
- **Mỗi màn hình có đúng 1 nút primary.** Đó là hành động quan trọng nhất ở thời điểm đó (ví dụ "Gia hạn" chỉ thành primary khi gói sắp hết hạn). Các nút khác dùng secondary, ghost hoặc outline.
- **Không lặp thông tin giữa các trang:**
  - *Tổng quan* trả lời "hôm nay làm gì";
  - *Lịch lớp* để tìm và đặt chỗ;
  - *Tiến độ* chỉ chứa dữ liệu đã diễn ra.
- **Không dùng:** gradient, glassmorphism, bóng đổ nặng, hoạ tiết trang trí bị cắt, emoji làm icon.

## 2. Màu
| Vai trò | Token | Hex | Ghi chú |
|---|---|---|---|
| Hành động (nút chính, link, mục đang chọn) | `--primary` / `--primary-hover` / `--primary-soft` | `#2563EB` / `#1D4ED8` / `#EFF6FF` | chữ trắng 5.17:1 |
| Nhận diện thương hiệu | `--lime` | `#F97316` | chỉ dùng cho logo; không dùng cho nút |
| Chữ / phụ / mờ | `--ink` / `--muted` / `--faint` | `#0F172A` / `#475569` / `#64748B` | `--faint` đạt 4.76:1 trên trắng |
| Nền / thẻ / nền phụ | `--bg` / `--surface` / `--surface-2` | `#F8FAFC` / `#FFFFFF` / `#F1F5F9` | |
| Viền / viền ô nhập | `--line` / `--input-border` | `#E2E8F0` / `#7C8BA1` | viền ô nhập ≥ 3:1 |
| Success / Warning / Danger / Info | `--success` `--warn` `--danger` `--info` | `#15803D` / `#B45309` / `#B91C1C` / `#0369A1` | đặt trên nền `*-soft`, luôn kèm icon hoặc chữ |

**Màu bộ môn** (đã kiểm tra bằng validator: phân biệt được khi mù màu, ≥ 3:1 trên trắng). Áp dụng bằng class `sp-yoga` / `sp-hiit` / `sp-boxing` / `sp-pilates` / `sp-other`; class này đặt các biến `--sp`, `--sp-soft`, `--sp-ink`. Màu môn luôn đi kèm icon và tên (`<SportTag>`).

| Môn | Chính | Nền | Chữ |
|---|---|---|---|
| Yoga | `#7C3AED` | `#F5F3FF` | `#6D28D9` |
| HIIT | `#EA580C` | `#FFF7ED` | `#C2410C` |
| Boxing | `#0369A1` | `#F0F9FF` | `#075985` |
| Pilates | `#DB2777` | `#FDF2F8` | `#BE185D` |
| Khác | `#64748B` | `#F1F5F9` | `#334155` |

**Biểu đồ:**
- 1 chuỗi dùng 1 sắc xanh: cột `#3B82F6`, cột nhấn (tuần này) `#1E40AF`; cả hai ≥ 3:1.
- Có tooltip khi hover và một bảng ẩn cho trình đọc màn hình.
- Phân bố theo môn dùng màu bộ môn và ghi nhãn trực tiếp.

## 3. Chữ
**Be Vietnam Pro.** Số liệu dùng `tabular-nums`. Không có chữ nào nhỏ hơn 12px.

| Cấp | Class | Cỡ / độ đậm |
|---|---|---|
| H1 tiêu đề trang | `.page-title` | 28/700 (mobile 24) |
| H2 tiêu đề khu vực | `.section-title` | 20/700 |
| H3 tiêu đề thẻ | `.card-title` | 16/600 |
| Nội dung | body | 15/400 |
| Phụ | `.small` | 13/400 |
| Nhãn, badge | `.badge`, `.eyebrow` | 12/600 |

Độ đậm dùng: 400 · 500–600 · 700.

## 4. Khoảng cách, hình khối, chuyển động
- **Khoảng cách:** 4 · 8 · 12 · 16 · 24 · 32 · 48 (`--s-1` … `--s-7`).
- **Bố cục:**
  - nội dung tối đa `--content-max` = 1280px, căn giữa;
  - các section cách nhau 32px;
  - hai cột dùng `.split` (lưới 12 cột, chia 7/5); dưới 1024px xếp 1 cột.
- **Bo góc:** 8 (nút, ô nhập) · 12 (thẻ) · 16 (dialog).
- **Bóng:** thẻ không có bóng, chỉ viền 1px. `--shadow-lg` chỉ dùng cho dialog và menu.
- **Thẻ cùng loại cao bằng nhau:** dùng grid `align-items: stretch` và đẩy footer xuống đáy bằng `margin-top: auto`.
- **Vùng bấm và focus:**
  - vùng bấm ≥ 44px trên màn hình cảm ứng (`@media (pointer: coarse)`);
  - viền focus 2px `--primary` luôn nhìn thấy.
- **Chuyển động:** 150–300ms, chỉ animate opacity và transform; tôn trọng `prefers-reduced-motion`.
- **Bảng:** khi bảng không vừa khung, hoặc màn hình < 768px, bảng tự chuyển sang dạng thẻ (`useStackedTables`). Thêm `no-stack` nếu trang tự làm danh sách riêng cho mobile (ví dụ trang Thanh toán).

## 5. Khung ứng dụng
- **Sidebar sáng:**
  - nền trắng, rộng 240px, viền phải, chia nhóm có tiêu đề;
  - mục đang chọn: nền `--primary-soft`, chữ `--primary-hover`;
  - dưới 1024px sidebar thành drawer.
- **Topbar:** cao 60px. Gồm logo (mobile), breadcrumb (chỉ trên trang con như Hoá đơn), chuông thông báo và menu hồ sơ (Đăng xuất nằm ở đây).
- **Hội viên trên mobile (< 768px):** thanh tab dưới cùng có 5 mục: Tổng quan · Lịch lớp · Gói tập · Tiến độ · Tài khoản.
- **Thanh hành động dính đáy** (ví dụ Thanh toán ở trang Gói tập) dưới 1024px. Trên mobile nó nằm ngay trên thanh tab.

## 6. Component dùng chung (`components/kit.tsx`)
| Component | Dùng cho |
|---|---|
| `PageHeader` | H1, mô tả và hành động của trang (tối đa 1 primary) |
| `SectionHead` | H2 kèm mô tả và link hoặc hành động bên phải |
| `Button` | `primary` · `secondary` · `ghost` · `destructive`; cỡ sm 36 / md 44 / lg 52; có trạng thái `loading` |
| `StatCard` | Chỉ số: nhãn, số, đơn vị, gợi ý |
| `StateBadge` | **Bộ trạng thái chuẩn** (tên, màu, icon cố định): Sắp diễn ra, Đã tham gia, Vắng mặt, Chưa điểm danh, Đã huỷ, Chờ thanh toán, Đã thanh toán, Thất bại, Đã hoàn tiền |
| `EmptyState` | Trạng thái trống luôn có hướng dẫn và (nếu có thể) một hành động |
| `Avatar` | Chữ viết tắt, màu tính từ tên |
| `SportTag`, `SportIcon` | Môn tập: màu, icon và tên |
| `Stepper` | Các bước (ví dụ Chọn gói → Thanh toán → Hoàn tất) |
| `Stars` | Điểm đánh giá /5 |
| `CopyText` | Mã giao dịch: font mono kèm nút sao chép |

Ngoài ra dùng `Skeleton` khi đang tải, `useToast` để thông báo và `Dialog` để xác nhận thao tác huỷ hoặc xoá (trong `components/ui.tsx`).

## 7. Checklist trước khi giao
- [ ] Màu lấy từ token, không viết thẳng mã hex trong `.tsx`
- [ ] Mỗi màn hình chỉ có 1 nút primary
- [ ] Trạng thái dùng `StateBadge`, không tự đặt nhãn hoặc màu riêng
- [ ] Mọi danh sách đều có trạng thái tải (skeleton), trống (`EmptyState`) và lỗi (`ErrorBox`)
- [ ] Kiểm tra ở 375 · 768 · 1280 · 1440px, không có thanh cuộn ngang
- [ ] Vùng bấm ≥ 44px; viền focus thấy rõ; tương phản chữ ≥ 4.5:1, đồ hoạ ≥ 3:1
- [ ] Không hiển thị dữ liệu test (ghi chú kiểm thử, mã nội bộ của gói…)
