# Hướng dẫn dùng `IUnitOfWork` và khoá dòng (`FOR UPDATE`) — dành cho Flow 2

> Đối tượng: người làm **Flow 2 (Class Booking & Schedule)**.
> Flow 3 (Payment) đã dùng cơ chế này và đã chạy thật; file này giải thích để Flow 2 dùng **cùng một cách**, tránh 2 flow khoá dữ liệu lẫn nhau.

---

## 1. Vì sao cần?

Trước đây mỗi repository tự `SaveChanges()` riêng ⇒ không có transaction bao quanh nhiều bước. Với nghiệp vụ đặt lớp, việc này gây lỗi khi **nhiều người bấm cùng lúc**:

```
Lớp còn 1 chỗ (enrolled_count = 19, max = 20)

Request A: đọc session → còn 1 chỗ ✓          Request B: đọc session → còn 1 chỗ ✓
Request A: INSERT booking, enrolled = 20        Request B: INSERT booking, enrolled = 20   ← cả 2 đều "thành công"
```

Kết quả: **21 người** trong lớp 20 chỗ, hoặc DB báo lỗi CHECK constraint → 500 cho người dùng.

Cách xử lý chuẩn (đúng sequence diagram 2a trong [01-diagrams.md](01-diagrams.md)):

1. Mở **transaction**.
2. `SELECT ... FOR UPDATE` dòng `class_sessions` ⇒ request thứ 2 phải **đứng chờ** tới khi request 1 COMMIT/ROLLBACK.
3. Kiểm tra nghiệp vụ trên dữ liệu **mới nhất**, ghi thay đổi.
4. COMMIT (hoặc ROLLBACK nếu không hợp lệ).

---

## 2. Những gì đã có sẵn (không cần viết lại)

| File | Nội dung |
|---|---|
| [`Domain/Repositories/IUnitOfWork.cs`](../src/SportsCenterManagement.Domain/Repositories/IUnitOfWork.cs) | `BeginTransactionAsync()`, `SaveChangesAsync()` |
| [`Domain/Repositories/IBaseRepository.cs`](../src/SportsCenterManagement.Domain/Repositories/IBaseRepository.cs) | thêm `GetByIdForUpdateAsync(id)` — **mọi repository đều có sẵn**, kể cả `IClassSessionRepository`, `IClassBookingRepository`, `ISubscriptionRepository` |
| [`Infrastructure/Persistence/UnitOfWork.cs`](../src/SportsCenterManagement.Infrastructure/Persistence/UnitOfWork.cs) | Implementation EF Core, đã đăng ký DI (`AddScoped<IUnitOfWork, UnitOfWork>`) |
| [`Infrastructure/Repositories/BaseRepository.cs`](../src/SportsCenterManagement.Infrastructure/Repositories/BaseRepository.cs) | Implementation `GetByIdForUpdateAsync` (tự lấy tên bảng/cột khoá từ EF metadata) |
| [`Application/Services/Implementations/PaymentService.cs`](../src/SportsCenterManagement.Application/Services/Implementations/PaymentService.cs) | Ví dụ thực tế đang chạy |

`GetByIdForUpdateAsync` sinh ra đúng câu SQL:

```sql
SELECT * FROM "class_sessions" WHERE "id" = @p0 FOR UPDATE
```

**Bạn không cần tự viết `FromSqlRaw` cho từng bảng.**

---

## 3. Mẫu code chuẩn (copy dùng)

```csharp
public sealed class BookingService(
    IUnitOfWork              unitOfWork,      // ← inject thêm
    IClassSessionRepository  sessionRepo,
    IClassBookingRepository  bookingRepo,
    ISubscriptionRepository  subRepo,
    IAuditLogRepository      auditLogRepo) : IBookingService
{
    public async Task<ServiceResult<BookingResponse>> CreateBookingAsync(
        CreateBookingRequest request, long bookedBy, long? memberIdOverride, CancellationToken ct = default)
    {
        var memberId = memberIdOverride ?? bookedBy;

        // 1) Mở transaction — "await using" ⇒ return sớm / exception sẽ tự ROLLBACK
        await using var tx = await unitOfWork.BeginTransactionAsync(ct);

        // 2) Khoá buổi học. Request khác đặt cùng buổi sẽ CHỜ ở dòng này.
        var session = await sessionRepo.GetByIdForUpdateAsync(request.SessionId, ct);
        if (session is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionNotFound, "Không tìm thấy buổi học.");
        if (session.Status != "SCHEDULED" || session.StartTime <= DateTimeOffset.UtcNow)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionCancelled, "Buổi học đã đóng hoặc bị huỷ.");
        if (session.EnrolledCount >= session.MaxCapacity)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.SessionFull, "Lớp đã đủ sĩ số.");

        // 3) Tìm gói hợp lệ VÀO NGÀY HỌC rồi khoá nó (xem mục 6 — không dùng GetActiveByMemberIdAsync)
        var sessionDate = DateOnly.FromDateTime(session.StartTime.ToOffset(VietnamClock.Offset).DateTime);
        var candidate   = await subRepo.GetValidForDateAsync(memberId, sessionDate, ct);   // ← Flow 2 tự thêm
        if (candidate is null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.NoActiveSubscription, "Gói tập hết hạn hoặc hết số buổi.");

        var sub = await subRepo.GetByIdForUpdateAsync(candidate.Id, ct);
        if (sub!.RemainingClasses is 0)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.NoActiveSubscription, "Gói đã hết số buổi.");

        // 4) Kiểm tra đặt trùng
        if (await bookingRepo.GetActiveBookingAsync(session.Id, memberId, ct) is not null)
            return ServiceResult<BookingResponse>.Failure(ErrorCodes.AlreadyBooked, "Bạn đã đặt buổi học này.");

        // 5) Ghi thay đổi (entity đã được track ⇒ chỉ cần sửa property, không cần gọi Update())
        var booking = new ClassBooking { /* SessionId, MemberId, SubscriptionId = sub.Id, BookedBy, Status = "BOOKED", BookedAt */ };
        await bookingRepo.AddAsync(booking, ct);
        session.EnrolledCount += 1;
        if (sub.RemainingClasses.HasValue) sub.RemainingClasses -= 1;

        await unitOfWork.SaveChangesAsync(ct);   // 1 lần lưu cho cả 3 bảng

        // 6) COMMIT — chỉ tới đây dữ liệu mới thật sự được ghi và khoá được nhả
        await tx.CommitAsync(ct);

        return ServiceResult<BookingResponse>.Success(/* BookingMapper.ToResponse(...) */);
    }
}
```

### Quy tắc nhớ nhanh

| ✅ Làm | ❌ Không làm |
|---|---|
| Luôn `await using var tx = ...` | Quên `await using` ⇒ transaction treo tới hết request |
| `return Failure(...)` thoải mái — tự ROLLBACK | Gọi `CommitAsync` rồi mới kiểm tra nghiệp vụ |
| Khoá dòng **trước**, rồi mới đọc/sửa dòng đó | Sửa entity rồi mới khoá (khoá sẽ reload ⇒ **mất thay đổi chưa lưu**) |
| Gọi `unitOfWork.SaveChangesAsync()` 1 lần ở cuối | Gọi `xxxRepo.SaveChangesAsync()` lung tung (vẫn chạy được vì chung DbContext, nhưng khó đọc) |
| Load navigation (Include) **sau khi** khoá, bằng query riêng | `GetByIdForUpdateAsync` rồi mong có sẵn `.Class`, `.Coach` |
| Giữ transaction **ngắn**: không gọi HTTP/API ngoài, không `Task.Delay` bên trong | Gửi email/thông báo bên trong transaction |

`auditLogRepo.LogAsync(...)` tự gọi `SaveChanges` bên trong — **vẫn an toàn** vì nó nằm trong cùng transaction; nếu sau đó ROLLBACK thì audit log cũng bị huỷ theo.

---

## 4. ⚠️ Thứ tự khoá CHUNG cho cả Flow 2 và Flow 3 (chống deadlock)

Deadlock xảy ra khi request A giữ dòng X và chờ dòng Y, còn request B giữ Y và chờ X ⇒ PostgreSQL sẽ huỷ 1 trong 2 (lỗi `40P01`, người dùng thấy 500).
Cách phòng duy nhất: **mọi chỗ trong code khoá theo cùng một thứ tự**:

```
users  →  class_sessions  →  class_bookings  →  payments  →  subscriptions
(1)            (2)                 (3)               (4)            (5) LUÔN CUỐI CÙNG
```

- Không cần khoá đủ cả 5 — chỉ cần khoá cái nào thì **đúng thứ tự** cái đó.
- Flow 3 hiện khoá: `users → payments → subscriptions`.
- Flow 2 đặt lớp: `class_sessions → subscriptions` ✓
- Flow 2 huỷ booking: đọc booking (không khoá) để biết `SessionId` ⇒ khoá `class_sessions` → khoá `class_bookings` → khoá `subscriptions` ✓
- Manager huỷ cả buổi học: khoá `class_sessions` → khoá từng `class_bookings` → khoá từng `subscriptions` ✓

Nếu phải khoá nhiều dòng **cùng bảng** (VD huỷ buổi học → hoàn buổi cho N subscription): sắp xếp theo `Id` tăng dần rồi mới khoá lần lượt.

---

## 5. Gọi lồng service (transaction lồng nhau)

Nếu service A đã mở transaction rồi gọi sang service B, và B cũng gọi `BeginTransactionAsync()`:
B sẽ **tham gia** transaction của A (không mở transaction mới). `CommitAsync` của B là **no-op**, chỉ `CommitAsync` của A mới thật sự COMMIT.

⇒ Nếu B trả về `Failure`, **A phải kiểm tra kết quả** và return (để ROLLBACK), đừng commit tiếp.

---

## 6. Những điểm nghiệp vụ Flow 2 cần lưu ý (liên quan tới Flow 3)

1. **Một hội viên có thể có nhiều subscription `ACTIVE` cùng lúc.**
   Khi gia hạn sớm, Flow 3 tạo gói mới `ACTIVE` với `start_date` **ở tương lai** (nối tiếp ngày hết hạn gói cũ).
   ⇒ Khi đặt lớp, phải chọn gói **phủ ngày diễn ra buổi học**:
   ```csharp
   // Gợi ý thêm vào ISubscriptionRepository (Flow 2 tự thêm):
   Task<Subscription?> GetValidForDateAsync(long memberId, DateOnly date, CancellationToken ct = default);
   // WHERE member_id = @m AND status = 'ACTIVE' AND start_date <= @date AND end_date >= @date
   //   AND (remaining_classes IS NULL OR remaining_classes > 0)
   // ORDER BY end_date ASC   -- ưu tiên dùng gói sắp hết hạn trước
   ```
   **Không dùng** `GetActiveByMemberIdAsync` cho việc này — hàm đó trả gói có `end_date` xa nhất (có thể chưa bắt đầu).

2. **Gói hết hạn được job tự chuyển `EXPIRED`** (chạy mỗi 60 giây, file `API/BackgroundJobs/PaymentMaintenanceJob.cs`). Flow 2 vẫn nên kiểm tra theo ngày như trên, không chỉ dựa vào `status`.

3. **Ngày theo giờ Việt Nam**: dùng `VietnamClock.Today` / `VietnamClock.Offset` (`Application/Common/VietnamClock.cs`), không dùng `DateTime.Now` (server có thể chạy UTC).
   ⚠️ Khi **truyền `DateTimeOffset` vào query** (VD lọc lịch từ ngày X), giá trị phải ở **UTC** — Npgsql ném lỗi
   `Cannot write DateTimeOffset with Offset=07:00:00` nếu offset khác 0. Dùng `VietnamClock.StartOfDay(date)` (đã trả UTC)
   hoặc gọi `.ToUniversalTime()` trước khi đưa vào `Where(...)`.

4. **Hoàn tiền (Flow 3)** chuyển subscription sang `CANCELLED` nhưng **không tự huỷ các booking tương lai** của gói đó. Nếu nhóm muốn huỷ luôn, Flow 2 cung cấp 1 hàm `CancelFutureBookingsBySubscriptionAsync` để Flow 3 gọi (sẽ tự tham gia transaction — xem mục 5).

---

## 7. Lỗi từ ràng buộc DB — map thành 409 thay vì 500

`schema.sql` đã có sẵn ràng buộc chặn trùng ở tầng DB. Khi vi phạm, EF ném `DbUpdateException` có `InnerException` là `Npgsql.PostgresException`:

| SqlState | Ràng buộc | Ý nghĩa | Nên trả |
|---|---|---|---|
| `23P01` | `ex_room_schedule_overlap` | Trùng phòng | 409 `ROOM_CONFLICT` |
| `23P01` | `ex_coach_schedule_overlap` | Trùng lịch coach | 409 `COACH_CONFLICT` |
| `23505` | `uq_bookings_active_session_member` | Đặt trùng buổi | 409 `ALREADY_BOOKED` |
| `23514` | `chk_session_capacity` | Vượt sĩ số | 409 `SESSION_FULL` |

Vì `Application` không tham chiếu Npgsql, cách gọn: bắt trong **repository** (Infrastructure) rồi trả kết quả/throw exception riêng của dự án; hoặc kiểm tra `ex.InnerException?.GetType().Name` + `ConstraintName`. Đây là lưới an toàn cuối — logic khoá ở mục 3 đã chặn phần lớn trường hợp.

---

## 8. Không được làm

- ❌ Bật `EnableRetryOnFailure()` cho Npgsql mà không bọc transaction bằng `CreateExecutionStrategy()` — sẽ ném lỗi khi gọi `BeginTransactionAsync`.
- ❌ Gọi `GetByIdForUpdateAsync` **ngoài** transaction — code sẽ ném `InvalidOperationException` (cố ý, vì khoá ngoài transaction nhả ngay lập tức, không có tác dụng).
- ❌ Khoá bằng `.Where(...).ToListAsync()` thường — EF không sinh `FOR UPDATE`.

---

## 9. Kiểm tra nhanh tính đúng đắn

Gửi 2 request đặt lớp **song song** cho buổi còn đúng 1 chỗ:

```bash
for i in 1 2; do
  curl -s -X POST http://localhost:5158/api/v1/bookings \
    -H "Authorization: Bearer $TOKEN_$i" -H "Content-Type: application/json" \
    -d '{"sessionId": 3}' &
done; wait
```

Kỳ vọng: **1** request `201`, **1** request `409 SESSION_FULL`; `enrolled_count` không vượt `max_capacity`.
(Flow 3 đã test tương tự: bấm "thanh toán thành công" 2 lần cùng lúc ⇒ chỉ sinh **1** hoá đơn.)
