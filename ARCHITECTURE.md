# Sports Center Management — Architecture & Convention Guide

> Tài liệu này là **nguồn thật duy nhất** cho mọi quyết định kiến trúc và đặt tên.  
> Mỗi lần thêm module mới, đọc lại mục liên quan trước khi code.

---

## 1. Tổng quan giải pháp

```
SportsCenterManagement/
├── src/
│   ├── SportsCenterManagement.API            ← HTTP layer: Routes, Controllers, Middleware
│   ├── SportsCenterManagement.Application    ← Business logic: Services, DTOs, Mappers
│   ├── SportsCenterManagement.Domain         ← Pure entities & Repository interfaces
│   └── SportsCenterManagement.Infrastructure ← EF Core, Repository impl, JWT, BCrypt
└── tests/
    └── SportsCenterManagement.Tests          ← xUnit, FluentAssertions, NSubstitute
```

**Dependency direction (một chiều):**
```
API  →  Application  →  Domain  ←  Infrastructure
         ↑
         Mappers, DTOs, Service interfaces
```
- `Infrastructure` phụ thuộc `Domain` (implements IRepository).  
- `Application` phụ thuộc `Domain` (dùng Entity qua IRepository), **không** phụ thuộc `Infrastructure`.  
- `API` phụ thuộc `Application` + `Infrastructure` (chỉ để đăng ký DI trong `Program.cs`).

---

## 2. Luồng gọi giữa các tầng

```
HTTP Request
  → Controller
      · Parse HTTP (FromBody, FromQuery, FromRoute)
      · Validate DTO tự động (ModelState)
      · Extract claims (CurrentUserId, CurrentRoleCode từ BaseApiController)
      · Gọi Service
      · Wrap kết quả → ApiResponse<T> envelope
  → Service
      · Business logic, kiểm tra nghiệp vụ
      · Gọi Repository (1 hoặc nhiều)
      · Gọi Mapper để convert Entity → Response DTO
      · Trả ServiceResult<ResponseDto>
  → Repository
      · EF Core query, trả Entity hoặc danh sách Entity
      · Không chứa business logic
  ← Entity → Mapper → ResponseDto → ServiceResult<Dto> → ApiResponse<Dto> → HTTP Response
```

---

## 3. Quy tắc đặt tên file

| Loại | Pattern | Ví dụ |
|---|---|---|
| Entity | `{Entity}.cs` | `User.cs`, `ClassSession.cs` |
| Request DTO | `{Action}{Entity}Request.cs` | `CreateUserRequest.cs`, `CancelBookingRequest.cs` |
| Filter/Query DTO | `{Entity}FilterQuery.cs` | `SessionFilterQuery.cs`, `UserFilterQuery.cs` |
| Response DTO | `{Entity}Response.cs` | `UserResponse.cs`, `BookingResponse.cs` |
| Mapper | `{Entity}Mapper.cs` (static class) | `UserMapper.cs`, `ClassMapper.cs` |
| Service Interface | `I{Entity}Service.cs` | `IBookingService.cs` |
| Service Impl | `{Entity}Service.cs` | `BookingService.cs` |
| Repository Interface | `I{Entity}Repository.cs` | `IClassSessionRepository.cs` |
| Repository Impl | `{Entity}Repository.cs` | `UserRepository.cs` |
| Entity Config | `{Entity}Configuration.cs` | `ClassSessionConfiguration.cs` |
| Controller | `{Module}Controller.cs` | `BookingsController.cs` |
| Error Code | `SCREAMING_SNAKE_CASE` | `USER_NOT_FOUND`, `SESSION_FULL` |

---

## 4. DTO Convention (3 loại bắt buộc)

### Request DTO
- **Mục đích:** Nhận dữ liệu từ client.  
- **Validation:** Dùng `System.ComponentModel.DataAnnotations` (`[Required]`, `[MaxLength]`, `[Range]`, `[RegularExpression]`).  
- **Vị trí:** `Application/DTOs/{Module}/Requests/`.  
- **Tuyệt đối không** trả Request DTO ra client.

### Filter/Query DTO
- **Mục đích:** Truyền tham số tìm kiếm/phân trang từ `FromQuery`.  
- **Luôn có** `Page` (default 1) và `PageSize` (default 20, max 100).  
- **Vị trí:** `Application/DTOs/{Module}/Queries/`.

### Response DTO
- **Mục đích:** Dữ liệu trả về client sau khi qua Mapper.  
- **Tuyệt đối không** chứa `PasswordHash`, `AiPreferences`, hay field nội bộ.  
- **Vị trí:** `Application/DTOs/{Module}/Responses/`.  
- **Luôn tạo qua Mapper** — không gán thủ công trong Controller hay Service.

---

## 5. Response Envelope

Mọi API response đều wrap trong `ApiResponse<T>`:

```json
{
  "success": true,
  "message": "Đặt lớp thành công.",
  "data": { ... },
  "errorCode": null,
  "timestamp": "2026-11-30T10:00:00Z"
}
```

Khi lỗi:
```json
{
  "success": false,
  "message": "Slot đã đầy.",
  "data": null,
  "errorCode": "SESSION_FULL",
  "timestamp": "2026-11-30T10:00:00Z"
}
```

**Ánh xạ ErrorCode → HTTP status (trong `BaseApiController.ServiceError`):**
| ErrorCode pattern | HTTP Status |
|---|---|
| `*_NOT_FOUND` | 404 |
| `FORBIDDEN` | 403 |
| `*_CONFLICT`, `*_TAKEN`, `ALREADY_*` | 409 |
| `UNAUTHORIZED` | 401 |
| Mọi trường hợp còn lại | 400 |

---

## 6. Repository Pattern

- `IBaseRepository<T>` tại `Domain/Repositories/` — CRUD chung.
- Repo cụ thể kế thừa `IBaseRepository<T>` và chỉ bổ sung query đặc thù.
- `BaseRepository<T>` tại `Infrastructure/Repositories/` — EF Core implementation.
- **Không** viết business logic trong Repository.
- **Không** gọi `SaveChangesAsync` từ Service nhiều lần trong 1 transaction — gom vào cuối.

### Transaction & khoá dòng (Unit of Work)

- Nghiệp vụ ghi nhiều bảng / dễ tranh chấp (đặt lớp, xác nhận thanh toán…) **bắt buộc** dùng `IUnitOfWork`:
  `await using var tx = await unitOfWork.BeginTransactionAsync(ct);` → `GetByIdForUpdateAsync(id)` (SELECT … FOR UPDATE) → sửa → `unitOfWork.SaveChangesAsync()` → `tx.CommitAsync()`.
- Return sớm / exception ⇒ tự ROLLBACK.
- Thứ tự khoá chung toàn hệ thống: `users → class_sessions → class_bookings → payments → subscriptions`.
- Chi tiết + ví dụ: [docs/04-unit-of-work-guide.md](docs/04-unit-of-work-guide.md).

---

## 7. RBAC Policies (4 roles)

| Policy | Roles được phép |
|---|---|
| `RequireCenterManager` | CENTER_MANAGER |
| `RequireCoach` | COACH |
| `RequireMember` | MEMBER |
| `RequireReceptionist` | RECEPTIONIST |
| `RequireStaff` | CENTER_MANAGER, RECEPTIONIST |
| `RequireStaffOrCoach` | CENTER_MANAGER, RECEPTIONIST, COACH |

Dùng trong Controller:
```csharp
[Authorize(Policy = "RequireStaff")]
public IActionResult CreateUser(...) { ... }
```

---

## 8. Error Code Catalogue

Toàn bộ error code định nghĩa trong `Application/Common/AppConstants.cs` — `ErrorCodes` class.  
Khi thêm error code mới: **thêm vào class trước**, sau đó dùng constant, không dùng string literal.

---

## 9. Quy tắc không được vi phạm

1. **Controller không chứa business logic hay query DB.**
2. **Service không trả trực tiếp Entity — phải qua Mapper.**
3. **Mapper là static — không inject dependency.**
4. **Mọi Request DTO phải có validation annotation.**
5. **Không dùng `string` literal cho error code — dùng `ErrorCodes.*`.**
6. **Không đăng ký DI trong file ngoài `Extensions/` — không rải `AddScoped` vào Program.cs.**
