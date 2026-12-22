using FluentAssertions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Classes.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Exceptions;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class ClassServiceTests
{
    private readonly IClassRepository        _classRepo    = Substitute.For<IClassRepository>();
    private readonly IClassSessionRepository _sessionRepo  = Substitute.For<IClassSessionRepository>();
    private readonly ISportRepository        _sportRepo    = Substitute.For<ISportRepository>();
    private readonly IRoomRepository         _roomRepo     = Substitute.For<IRoomRepository>();
    private readonly IUserRepository         _userRepo     = Substitute.For<IUserRepository>();
    private readonly IAuditLogRepository     _auditLogRepo = Substitute.For<IAuditLogRepository>();
    private readonly IClassBookingRepository _bookingRepo  = Substitute.For<IClassBookingRepository>();
    private readonly INotificationRepository _notifRepo    = Substitute.For<INotificationRepository>();
    private readonly ClassService            _sut;

    public ClassServiceTests()
    {
        _sut = new ClassService(
            _classRepo,
            _sessionRepo,
            _sportRepo,
            _roomRepo,
            _userRepo,
            _auditLogRepo,
            _bookingRepo,
            _notifRepo);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers tạo dữ liệu mẫu
    // ─────────────────────────────────────────────────────────────────────────

    private static Class CreateActiveClass(int id = 1) => new()
    {
        Id              = id,
        Code            = "YOGA-MORNING",
        Name            = "Yoga Sáng Cơ Bản",
        SportId         = 1,
        DefaultCapacity = 20,
        DurationMinutes = 60,
        Status          = ClassStatus.Active,
        Sport           = new Sport { Id = 1, Code = "YOGA", Name = "Yoga", IsActive = true },
    };

    private static Room CreateRoom(int id = 10, int capacity = 25, string status = RoomStatus.Active) => new()
    {
        Id       = id,
        Code     = "STUDIO-A",
        Name     = "Phòng Studio A",
        Capacity = capacity,
        Status   = status,
    };

    private static User CreateCoach(long id = 4, string roleCode = RoleCodes.Coach, string status = UserStatus.Active) => new()
    {
        Id       = id,
        FullName = "Phạm Ngọc Lan",
        Phone    = "0902000001",
        Status   = status,
        Role     = new Role { Id = 2, Code = roleCode, Name = roleCode },
    };

    // ─────────────────────────────────────────────────────────────────────────
    // 1. Tạo & Sửa buổi học thành công (kèm chuẩn hoá UTC cho TIMESTAMPTZ)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateSessionAsync_WhenValid_NormalizesToUtcAndReturnsSuccess()
    {
        // Arrange — truyền giờ Việt Nam (+07:00) để kiểm tra tự động chuẩn hoá về UTC (+00:00)
        var startLocal = new DateTimeOffset(2030, 12, 5, 17, 30, 0, TimeSpan.FromHours(7));
        var endLocal   = new DateTimeOffset(2030, 12, 5, 18, 30, 0, TimeSpan.FromHours(7));

        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>())
            .Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>())
            .Returns(CreateRoom(id: 10, capacity: 25, status: RoomStatus.Active));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>())
            .Returns(CreateCoach(id: 4));

        _sessionRepo.HasRoomConflictAsync(10, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _sessionRepo.HasCoachConflictAsync(4, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        ClassSession? savedSession = null;
        await _sessionRepo.AddAsync(
            Arg.Do<ClassSession>(s => savedSession = s),
            Arg.Any<CancellationToken>());

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = startLocal,
            EndTime     = endLocal,
            MaxCapacity = 20,
            Notes       = "Buổi tập mở đầu tuần",
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.ClassName.Should().Be("Yoga Sáng Cơ Bản");
        result.Data.RoomName.Should().Be("Phòng Studio A");
        result.Data.CoachName.Should().Be("Phạm Ngọc Lan");
        result.Data.MaxCapacity.Should().Be(20);
        result.Data.Status.Should().Be(SessionStatus.Scheduled);

        savedSession.Should().NotBeNull();
        savedSession!.StartTime.Offset.Should().Be(TimeSpan.Zero);
        savedSession.EndTime.Offset.Should().Be(TimeSpan.Zero);
        savedSession.StartTime.UtcDateTime.Hour.Should().Be(10); // 17:30 +07:00 -> 10:30 UTC

        await _sessionRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSessionAsync_WhenValid_UpdatesSessionAndExcludesSelfFromConflictChecks()
    {
        // Arrange
        var existingSession = new ClassSession
        {
            Id            = 99,
            ClassId       = 1,
            RoomId        = 10,
            CoachId       = 4,
            StartTime     = new DateTimeOffset(2030, 12, 6, 9, 0, 0, TimeSpan.Zero),
            EndTime       = new DateTimeOffset(2030, 12, 6, 10, 0, 0, TimeSpan.Zero),
            MaxCapacity   = 15,
            EnrolledCount = 5,
            Status        = SessionStatus.Scheduled,
            Class         = CreateActiveClass(1),
            Room          = CreateRoom(10, 25),
            Coach         = CreateCoach(4),
        };

        _sessionRepo.GetByIdWithDetailsAsync(99, Arg.Any<CancellationToken>()).Returns(existingSession);
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach(4));
        _sessionRepo.HasRoomConflictAsync(10, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 99, Arg.Any<CancellationToken>())
            .Returns(false);
        _sessionRepo.HasCoachConflictAsync(4, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), 99, Arg.Any<CancellationToken>())
            .Returns(false);

        var updateRequest = new UpdateSessionRequest
        {
            MaxCapacity = 22,
            Notes       = "Tăng sĩ số lớp cuối tuần",
        };

        // Act
        var result = await _sut.UpdateSessionAsync(99, updateRequest, actorId: 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data!.MaxCapacity.Should().Be(22);
        result.Data.AvailableSlots.Should().Be(17);
        result.Data.Notes.Should().Be("Tăng sĩ số lớp cuối tuần");

        // Không đổi giờ / phòng / HLV ⇒ không cần kiểm tra trùng lịch.
        await _sessionRepo.DidNotReceive().HasRoomConflictAsync(
            Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<long?>(), Arg.Any<CancellationToken>());
        await _sessionRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        // Chỉ đổi sức chứa / ghi chú → không làm phiền học viên.
        await _notifRepo.DidNotReceive().AddAsync(Arg.Any<Notification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSessionAsync_WhenTimeChangesWithBookings_NotifiesEachBookedMember()
    {
        // Arrange — buổi 09:00–10:00 UTC (16:00 giờ VN), 2 học viên đã đặt
        var existingSession = new ClassSession
        {
            Id            = 99,
            ClassId       = 1,
            RoomId        = 10,
            CoachId       = 4,
            StartTime     = new DateTimeOffset(2030, 12, 6, 9, 0, 0, TimeSpan.Zero),
            EndTime       = new DateTimeOffset(2030, 12, 6, 10, 0, 0, TimeSpan.Zero),
            MaxCapacity   = 15,
            EnrolledCount = 2,
            Status        = SessionStatus.Scheduled,
            Class         = CreateActiveClass(1),
            Room          = CreateRoom(10, 25),
            Coach         = CreateCoach(4),
        };
        _sessionRepo.GetByIdWithDetailsAsync(99, Arg.Any<CancellationToken>()).Returns(existingSession);
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach(4));
        _bookingRepo.GetBookedMemberIdsAsync(99, Arg.Any<CancellationToken>()).Returns(new List<long> { 21, 22 });

        var sent = new List<Notification>();
        await _notifRepo.AddAsync(Arg.Do<Notification>(sent.Add), Arg.Any<CancellationToken>());

        // Act — dời sang 18:00–19:00 giờ VN
        var result = await _sut.UpdateSessionAsync(99, new UpdateSessionRequest
        {
            StartTime = new DateTimeOffset(2030, 12, 6, 18, 0, 0, TimeSpan.FromHours(7)),
            EndTime   = new DateTimeOffset(2030, 12, 6, 19, 0, 0, TimeSpan.FromHours(7)),
        }, actorId: 1);

        // Assert
        result.IsSuccess.Should().BeTrue();
        sent.Select(n => n.UserId).Should().BeEquivalentTo(new[] { 21L, 22L });
        sent.Should().OnlyContain(n => n.Type == NotificationType.ScheduleChange && n.CreatedBy == 1);
        sent[0].Message.Should().Contain("T6 06/12 16:00–17:00 → T6 06/12 18:00–19:00");
        await _sessionRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 2. Lỗi khi MaxCapacity > Room.Capacity (vượt sức chứa phòng)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateSessionAsync_WhenMaxCapacityExceedsRoomCapacity_ReturnsCapacityExceeded()
    {
        // Arrange
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>())
            .Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>())
            .Returns(CreateRoom(id: 10, capacity: 15, status: RoomStatus.Active));

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 20, // > Room.Capacity (15)
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.CapacityExceeded);
        await _sessionRepo.DidNotReceive().AddAsync(Arg.Any<ClassSession>(), Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3. Lỗi khi phòng không ở trạng thái ACTIVE
    // ─────────────────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(RoomStatus.Maintenance)]
    [InlineData(RoomStatus.Inactive)]
    public async Task CreateSessionAsync_WhenRoomIsNotActive_ReturnsRoomInactive(string nonActiveStatus)
    {
        // Arrange
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>())
            .Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>())
            .Returns(CreateRoom(id: 10, capacity: 30, status: nonActiveStatus));

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 15,
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.RoomInactive);
        await _sessionRepo.DidNotReceive().AddAsync(Arg.Any<ClassSession>(), Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 4. Lỗi khi trùng lịch phòng (HasRoomConflictAsync == true)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateSessionAsync_WhenRoomHasScheduleConflict_ReturnsRoomConflict()
    {
        // Arrange
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach(4));

        _sessionRepo.HasRoomConflictAsync(10, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 20,
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.RoomConflict);
        await _sessionRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 5. Lỗi khi trùng lịch HLV (HasCoachConflictAsync == true)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateSessionAsync_WhenCoachHasScheduleConflict_ReturnsCoachConflict()
    {
        // Arrange
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach(4));

        _sessionRepo.HasRoomConflictAsync(10, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _sessionRepo.HasCoachConflictAsync(4, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(true);

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 20,
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.CoachConflict);
        await _sessionRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 6. Bắt ngoại lệ đồng thời PostgreSQL GiST Exclusion (SqlState 23P01)
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateSessionAsync_WhenDbThrowsGiSTExclusion23P01_ReturnsFriendlyConflictResult()
    {
        // Arrange — giả lập 2 request vượt qua check nhưng đụng ràng buộc GiST dưới PostgreSQL
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach(4));
        _sessionRepo.HasRoomConflictAsync(10, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(false);
        _sessionRepo.HasCoachConflictAsync(4, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns(false);

        _sessionRepo.SaveChangesAsync(Arg.Any<CancellationToken>())
            .ThrowsAsync(new ScheduleConflictException("ex_coach_schedule_overlap", "conflicting key value violates exclusion constraint"));

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 4,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 20,
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.CoachConflict);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 7. Hủy buổi học thành công & hoàn lượt cho các booking đang giữ chỗ
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CancelSessionAsync_WhenSessionAlreadyStarted_ReturnsSessionStarted()
    {
        var session = new ClassSession
        {
            Id = 56, Status = SessionStatus.Scheduled,
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-10), EndTime = DateTimeOffset.UtcNow.AddMinutes(50),
            Bookings = [],
        };
        _sessionRepo.GetByIdWithBookingsAsync(56, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.CancelSessionAsync(56, actorId: 1);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.SessionStarted);
        session.Status.Should().Be(SessionStatus.Scheduled);
    }

    [Fact]
    public async Task CancelSessionForCoachAbsence_RefundsNoShowAndSkipsCancelledSubscription()
    {
        var live = new Subscription { Id = 201, MemberId = 8, Status = SubscriptionStatus.Active,    RemainingClasses = 3 };
        var dead = new Subscription { Id = 202, MemberId = 9, Status = SubscriptionStatus.Cancelled, RemainingClasses = 4 };
        var noShow = new ClassBooking { Id = 11, SessionId = 57, MemberId = 8, SubscriptionId = 201, Status = BookingStatus.NoShow, Subscription = live };
        var booked = new ClassBooking { Id = 12, SessionId = 57, MemberId = 9, SubscriptionId = 202, Status = BookingStatus.Booked, Subscription = dead };
        var session = new ClassSession
        {
            Id = 57, Status = SessionStatus.Scheduled, EnrolledCount = 2,
            StartTime = DateTimeOffset.UtcNow.AddMinutes(-20), EndTime = DateTimeOffset.UtcNow.AddMinutes(40),
            Bookings = [noShow, booked],
        };
        _sessionRepo.GetByIdWithBookingsAsync(57, Arg.Any<CancellationToken>()).Returns(session);
        var sent = new List<Notification>();
        await _notifRepo.AddAsync(Arg.Do<Notification>(sent.Add), Arg.Any<CancellationToken>());

        var result = await _sut.CancelSessionForCoachAbsenceAsync(57, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        session.Status.Should().Be(SessionStatus.Cancelled);
        noShow.Status.Should().Be(BookingStatus.Cancelled);
        booked.Status.Should().Be(BookingStatus.Cancelled);
        live.RemainingClasses.Should().Be(4);   // hoàn lượt dù đã bị đánh vắng
        dead.RemainingClasses.Should().Be(4);   // gói đã huỷ: không cộng lượt "chết"
        sent.Single(n => n.UserId == 9).Message.Should().Contain("không hoàn được lượt");
    }

    [Fact]
    public async Task CancelSessionAsync_WhenSessionHasActiveBookings_CancelsSessionAndRefundsSubscriptionCredits()
    {
        // Arrange
        var limitedSub = new Subscription
        {
            Id               = 101,
            MemberId         = 8,
            Status           = SubscriptionStatus.Active,
            RemainingClasses = 10, // Gói giới hạn buổi -> phải hoàn thành 11
        };

        var unlimitedSub = new Subscription
        {
            Id               = 102,
            MemberId         = 7,
            Status           = SubscriptionStatus.Active,
            RemainingClasses = null, // Gói không giới hạn -> giữ nguyên null
        };

        var priorCancelledSub = new Subscription
        {
            Id               = 103,
            MemberId         = 9,
            Status           = SubscriptionStatus.Active,
            RemainingClasses = 5, // Booking đã CANCELLED trước đó -> không được cộng trùng!
        };

        var activeBookingLimited = new ClassBooking
        {
            Id             = 1,
            SessionId      = 55,
            MemberId       = 8,
            SubscriptionId = 101,
            Status         = BookingStatus.Booked,
            Subscription   = limitedSub,
        };

        var activeBookingUnlimited = new ClassBooking
        {
            Id             = 2,
            SessionId      = 55,
            MemberId       = 7,
            SubscriptionId = 102,
            Status         = BookingStatus.Booked,
            Subscription   = unlimitedSub,
        };

        var alreadyCancelledBooking = new ClassBooking
        {
            Id             = 3,
            SessionId      = 55,
            MemberId       = 9,
            SubscriptionId = 103,
            Status         = BookingStatus.Cancelled,
            CancelReason   = "Học viên tự hủy trước đó",
            Subscription   = priorCancelledSub,
        };

        var session = new ClassSession
        {
            Id            = 55,
            ClassId       = 1,
            CoachId       = 4,
            RoomId        = 10,
            MaxCapacity   = 20,
            EnrolledCount = 2,
            Status        = SessionStatus.Scheduled,
            StartTime     = DateTimeOffset.UtcNow.AddDays(1),
            EndTime       = DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
            Bookings      = [activeBookingLimited, activeBookingUnlimited, alreadyCancelledBooking],
        };

        _sessionRepo.GetByIdWithBookingsAsync(55, Arg.Any<CancellationToken>())
            .Returns(session);

        var sent = new List<Notification>();
        await _notifRepo.AddAsync(Arg.Do<Notification>(sent.Add), Arg.Any<CancellationToken>());

        // Act
        var result = await _sut.CancelSessionAsync(55, actorId: 1, reason: "Bảo trì hệ thống điều hoà");

        // Thông báo: chỉ 2 hội viên đang giữ chỗ (không gửi cho người đã tự huỷ trước)
        sent.Select(n => n.UserId).Should().BeEquivalentTo(new[] { 8L, 7L });
        sent.Should().OnlyContain(n => n.Type == NotificationType.ScheduleChange
                                       && n.Message.Contains("Lý do: Bảo trì hệ thống điều hoà"));
        sent.Single(n => n.UserId == 8).Message.Should().Contain("hoàn lại");      // gói giới hạn buổi
        sent.Single(n => n.UserId == 7).Message.Should().NotContain("hoàn lại");   // gói không giới hạn

        // Assert
        result.IsSuccess.Should().BeTrue();

        session.Status.Should().Be(SessionStatus.Cancelled);
        session.EnrolledCount.Should().Be(0);
        session.Notes.Should().Contain("Bảo trì hệ thống điều hoà");

        activeBookingLimited.Status.Should().Be(BookingStatus.Cancelled);
        activeBookingLimited.CancelledAt.Should().NotBeNull();
        activeBookingLimited.CancelReason.Should().Contain("Bảo trì hệ thống điều hoà");
        limitedSub.RemainingClasses.Should().Be(11);

        activeBookingUnlimited.Status.Should().Be(BookingStatus.Cancelled);
        unlimitedSub.RemainingClasses.Should().BeNull();

        priorCancelledSub.RemainingClasses.Should().Be(5);

        _sessionRepo.Received(1).Update(session);
        await _sessionRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _auditLogRepo.Received(1).LogAsync(
            actorId:    1,
            action:     "CANCEL_CLASS_SESSION",
            entityType: "ClassSession",
            entityId:   "55",
            oldValues:  Arg.Any<string?>(),
            newValues:  Arg.Is<string?>(s => s != null && s.Contains("\"CancelledBookings\":2") && s.Contains("\"RefundedBookings\":1")),
            ipAddress:  Arg.Any<string?>(),
            ct:         Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateSessionAsync_WhenAssignedUserIsNotCoach_ReturnsCoachInvalid()
    {
        // Arrange
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom(10, 25));
        _userRepo.GetByIdWithProfileAsync(8, Arg.Any<CancellationToken>())
            .Returns(CreateCoach(id: 8, roleCode: RoleCodes.Member));

        var request = new CreateSessionRequest
        {
            ClassId     = 1,
            RoomId      = 10,
            CoachId     = 8,
            StartTime   = new DateTimeOffset(2030, 12, 5, 10, 0, 0, TimeSpan.Zero),
            EndTime     = new DateTimeOffset(2030, 12, 5, 11, 0, 0, TimeSpan.Zero),
            MaxCapacity = 15,
        };

        // Act
        var result = await _sut.CreateSessionAsync(request, createdBy: 1);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.CoachInvalid);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Xếp lịch lặp lại theo tuần
    // ─────────────────────────────────────────────────────────────────────────

    private void ArrangeBulkDefaults()
    {
        var cls = CreateActiveClass();
        cls.DefaultCoachId = 4;
        cls.DefaultRoomId  = 10;
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(cls);
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom());
        _userRepo.GetByIdWithProfileAsync(4, Arg.Any<CancellationToken>()).Returns(CreateCoach());
    }

    // Tuần 2030-01-07 (Thứ 2) → 2030-01-13 (CN): chọn T2-T4-T6 ⇒ 3 buổi.
    private static BulkCreateSessionsRequest BulkRequest(bool dryRun) => new()
    {
        ClassId    = 1,
        FromDate   = new DateOnly(2030, 1, 7),
        ToDate     = new DateOnly(2030, 1, 13),
        DaysOfWeek = [1, 3, 5],
        StartTime  = new TimeOnly(18, 0),
        DryRun     = dryRun,
    };

    [Fact]
    public async Task BulkCreateSessionsAsync_DryRun_UsesClassDefaults_VnTime_AndDoesNotSave()
    {
        ArrangeBulkDefaults();

        var result = await _sut.BulkCreateSessionsAsync(BulkRequest(dryRun: true), actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.Total.Should().Be(3);
        result.Data.Ok.Should().Be(3);
        result.Data.MaxCapacity.Should().Be(20);
        result.Data.DurationMinutes.Should().Be(60);
        // 18:00 giờ VN = 11:00 UTC
        result.Data.Items[0].StartTime.Should().Be(new DateTimeOffset(2030, 1, 7, 11, 0, 0, TimeSpan.Zero));
        result.Data.Items[0].EndTime.Should().Be(new DateTimeOffset(2030, 1, 7, 12, 0, 0, TimeSpan.Zero));
        result.Data.Items.Should().OnlyContain(i => i.Result == "OK");
        await _sessionRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkCreateSessionsAsync_SkipsCoachConflict_CreatesTheRest()
    {
        ArrangeBulkDefaults();
        var wednesday = new DateTimeOffset(2030, 1, 9, 11, 0, 0, TimeSpan.Zero);
        _sessionRepo.HasCoachConflictAsync(4, wednesday, Arg.Any<DateTimeOffset>(), Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _sut.BulkCreateSessionsAsync(BulkRequest(dryRun: false), actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.Ok.Should().Be(2);
        result.Data.Skipped.Should().Be(1);
        result.Data.Items[1].Result.Should().Be("COACH_CONFLICT");
        await _sessionRepo.Received(2).AddAsync(Arg.Any<ClassSession>(), Arg.Any<CancellationToken>());
        await _sessionRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkCreateSessionsAsync_NoDefaultCoachAndNoneChosen_ReturnsValidationError()
    {
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(CreateActiveClass());
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom());

        var request = new BulkCreateSessionsRequest
        {
            ClassId = 1, RoomId = 10, FromDate = new DateOnly(2030, 1, 7), ToDate = new DateOnly(2030, 1, 13),
            DaysOfWeek = [1], StartTime = new TimeOnly(18, 0),
        };
        var result = await _sut.BulkCreateSessionsAsync(request, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task BulkCreateSessionsAsync_RoomDifferentFromClassDefault_IsRejected()
    {
        ArrangeBulkDefaults();
        var request = new BulkCreateSessionsRequest
        {
            ClassId = 1, RoomId = 11, FromDate = new DateOnly(2030, 1, 7), ToDate = new DateOnly(2030, 1, 13),
            DaysOfWeek = [1, 3, 5], StartTime = new TimeOnly(18, 0), DryRun = true,
        };

        var result = await _sut.BulkCreateSessionsAsync(request, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _roomRepo.DidNotReceive().GetByIdAsync(11, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkCreateSessionsAsync_SameRoomAsClassDefault_IsAccepted()
    {
        ArrangeBulkDefaults();
        var request = new BulkCreateSessionsRequest
        {
            ClassId = 1, RoomId = 10, FromDate = new DateOnly(2030, 1, 7), ToDate = new DateOnly(2030, 1, 13),
            DaysOfWeek = [1, 3, 5], StartTime = new TimeOnly(18, 0), DryRun = true,
        };

        var result = await _sut.BulkCreateSessionsAsync(request, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.Ok.Should().Be(3);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Đổi phòng mặc định của lớp ⇒ chuyển các buổi sắp tới
    // ─────────────────────────────────────────────────────────────────────────

    private ClassSession UpcomingSession(long id, int daysAhead, int enrolled = 0, int roomId = 10) => new()
    {
        Id = id, ClassId = 1, RoomId = roomId, CoachId = 4, MaxCapacity = 20, EnrolledCount = enrolled,
        Status = SessionStatus.Scheduled,
        StartTime = DateTimeOffset.UtcNow.AddDays(daysAhead),
        EndTime   = DateTimeOffset.UtcNow.AddDays(daysAhead).AddHours(1),
        Room = CreateRoom(roomId),
    };

    [Fact]
    public async Task UpdateClassAsync_ChangeDefaultRoom_MovesFreeSessions_SkipsConflictAndOverCapacity()
    {
        var cls = CreateActiveClass();
        cls.DefaultRoomId = 10;
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(cls);
        var newRoom = CreateRoom(id: 11, capacity: 12);
        newRoom.Name = "Hồ bơi 2";
        _roomRepo.GetByIdAsync(11, Arg.Any<CancellationToken>()).Returns(newRoom);

        var free     = UpcomingSession(101, 1, enrolled: 2);
        var conflict = UpcomingSession(102, 2);
        var crowded  = UpcomingSession(103, 3, enrolled: 15);
        _sessionRepo.GetUpcomingScheduledByClassAsync(1, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<ClassSession> { free, conflict, crowded });
        _sessionRepo.HasRoomConflictAsync(11, conflict.StartTime, conflict.EndTime, 102, Arg.Any<CancellationToken>())
            .Returns(true);
        _bookingRepo.GetBookedMemberIdsAsync(101, Arg.Any<CancellationToken>()).Returns(new List<long> { 70, 71 });

        var result = await _sut.UpdateClassAsync(1, new UpdateClassRequest { DefaultRoomId = 11, DefaultCapacity = 10 }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.RoomMove!.Moved.Should().Be(1);
        result.Data.RoomMove.Skipped.Should().Be(2);
        result.Data.RoomMove.Items.Select(i => i.Result).Should().Equal("MOVE", "ROOM_CONFLICT", "OVER_CAPACITY");
        free.RoomId.Should().Be(11);
        free.MaxCapacity.Should().Be(12);          // buổi đang 20 chỗ ⇒ co lại theo phòng mới
        conflict.RoomId.Should().Be(10);
        crowded.RoomId.Should().Be(10);
        await _notifRepo.Received(2).AddAsync(Arg.Any<Notification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateClassAsync_SameRoom_DoesNotTouchSessions()
    {
        var cls = CreateActiveClass();
        cls.DefaultRoomId = 10;
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(cls);
        _roomRepo.GetByIdAsync(10, Arg.Any<CancellationToken>()).Returns(CreateRoom());

        var result = await _sut.UpdateClassAsync(1, new UpdateClassRequest { DefaultRoomId = 10 }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.RoomMove.Should().BeNull();
        await _sessionRepo.DidNotReceive().GetUpcomingScheduledByClassAsync(
            Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateClassAsync_MoveFromPastDate_ReturnsValidationError()
    {
        var cls = CreateActiveClass();
        cls.DefaultRoomId = 10;
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(cls);
        _roomRepo.GetByIdAsync(11, Arg.Any<CancellationToken>()).Returns(CreateRoom(id: 11));

        var result = await _sut.UpdateClassAsync(1, new UpdateClassRequest
        {
            DefaultRoomId = 11, MoveSessionsFrom = VietnamClock.Today.AddDays(-1),
        }, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _classRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BulkCreateSessionsAsync_TooManyOccurrences_ReturnsValidationError()
    {
        ArrangeBulkDefaults();
        var request = new BulkCreateSessionsRequest
        {
            ClassId = 1, FromDate = new DateOnly(2030, 1, 1), ToDate = new DateOnly(2030, 6, 30),
            DaysOfWeek = [0, 1, 2, 3, 4, 5, 6], StartTime = new TimeOnly(18, 0),
        };

        var result = await _sut.BulkCreateSessionsAsync(request, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _sessionRepo.DidNotReceive().HasRoomConflictAsync(
            Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<long?>(), Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Xoá hẳn lớp học mẫu (chỉ lớp tạm dừng & chưa có buổi học)
    // ─────────────────────────────────────────────────────────────────────────

    private Class ArrangeClassForDelete(string status, bool hasSessions)
    {
        var cls = CreateActiveClass();
        cls.Status = status;
        _classRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(cls);
        _sessionRepo.GetClassIdsWithSessionsAsync(Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>())
            .Returns(hasSessions ? new List<int> { 1 } : new List<int>());
        return cls;
    }

    [Fact]
    public async Task DeleteClassPermanentlyAsync_WhenInactiveWithoutSessions_RemovesAndAudits()
    {
        var cls = ArrangeClassForDelete(ClassStatus.Inactive, hasSessions: false);

        var result = await _sut.DeleteClassPermanentlyAsync(1, actorId: 7);

        result.IsSuccess.Should().BeTrue();
        _classRepo.Received(1).Remove(cls);
        await _classRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _auditLogRepo.Received(1).LogAsync(7, "DELETE_CLASS", "Class", "1",
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteClassPermanentlyAsync_WhenClassIsActive_ReturnsClassActiveAndKeepsClass()
    {
        ArrangeClassForDelete(ClassStatus.Active, hasSessions: false);

        var result = await _sut.DeleteClassPermanentlyAsync(1, actorId: 7);

        result.ErrorCode.Should().Be(ErrorCodes.ClassActive);
        _classRepo.DidNotReceive().Remove(Arg.Any<Class>());
    }

    [Fact]
    public async Task DeleteClassPermanentlyAsync_WhenClassHasSessions_ReturnsConflictAndKeepsClass()
    {
        ArrangeClassForDelete(ClassStatus.Inactive, hasSessions: true);

        var result = await _sut.DeleteClassPermanentlyAsync(1, actorId: 7);

        result.ErrorCode.Should().Be(ErrorCodes.ClassHasSessions);
        _classRepo.DidNotReceive().Remove(Arg.Any<Class>());
    }

    [Fact]
    public async Task DeleteClassPermanentlyAsync_WhenClassNotFound_ReturnsNotFound()
    {
        _classRepo.GetByIdWithDetailsAsync(99, Arg.Any<CancellationToken>()).Returns((Class?)null);

        var result = await _sut.DeleteClassPermanentlyAsync(99, actorId: 7);

        result.ErrorCode.Should().Be(ErrorCodes.ClassNotFound);
    }
}
