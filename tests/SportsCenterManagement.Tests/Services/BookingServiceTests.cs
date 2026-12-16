using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class BookingServiceTests
{
    private const long MemberId       = 7;
    private const long OtherMemberId  = 8;
    private const long CoachId        = 4;
    private const long ReceptionistId = 2;
    private const long SessionId      = 100;
    private const long SubscriptionId = 50;
    private const long BookingId      = 900;

    private readonly IUnitOfWork             _uow          = Substitute.For<IUnitOfWork>();
    private readonly IUnitOfWorkTransaction  _tx           = Substitute.For<IUnitOfWorkTransaction>();
    private readonly IClassBookingRepository _bookingRepo  = Substitute.For<IClassBookingRepository>();
    private readonly IClassSessionRepository _sessionRepo  = Substitute.For<IClassSessionRepository>();
    private readonly ISubscriptionRepository _subRepo      = Substitute.For<ISubscriptionRepository>();
    private readonly IUserRepository         _userRepo     = Substitute.For<IUserRepository>();
    private readonly IAuditLogRepository     _auditLogRepo = Substitute.For<IAuditLogRepository>();
    private readonly BookingService          _sut;

    public BookingServiceTests()
    {
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        _sut = new BookingService(_uow, _bookingRepo, _sessionRepo, _subRepo, _userRepo, _auditLogRepo);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Helpers
    // ─────────────────────────────────────────────────────────────────────────

    private static User CreateMember(long id = MemberId, string status = UserStatus.Active, string role = RoleCodes.Member) => new()
    {
        Id       = id,
        FullName = "Nguyễn Văn A",
        Phone    = "0901000001",
        Status   = status,
        Role     = new Role { Id = 3, Code = role, Name = role },
    };

    private static ClassSession CreateSession(
        DateTimeOffset? start = null, int enrolled = 3, int capacity = 20, string status = SessionStatus.Scheduled)
    {
        var s = start ?? DateTimeOffset.UtcNow.AddDays(1);
        return new ClassSession
        {
            Id            = SessionId,
            ClassId       = 1,
            CoachId       = CoachId,
            RoomId        = 10,
            StartTime     = s,
            EndTime       = s.AddHours(1),
            MaxCapacity   = capacity,
            EnrolledCount = enrolled,
            Status        = status,
            Class         = new Class { Id = 1, Code = "YOGA", Name = "Yoga Sáng" },
        };
    }

    private static Subscription CreateSubscription(int? remaining = 5) => new()
    {
        Id               = SubscriptionId,
        MemberId         = MemberId,
        Status           = SubscriptionStatus.Active,
        StartDate        = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10)),
        EndDate          = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20)),
        RemainingClasses = remaining,
    };

    /// <summary>Thiết lập kịch bản đặt chỗ hợp lệ; test chỉnh lại phần cần kiểm tra.</summary>
    private (ClassSession Session, Subscription Sub) ArrangeBookable(ClassSession? session = null, Subscription? sub = null)
    {
        session ??= CreateSession();
        sub     ??= CreateSubscription();

        _userRepo.GetByIdWithProfileAsync(MemberId, Arg.Any<CancellationToken>()).Returns(CreateMember());
        _sessionRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(session);
        _bookingRepo.GetActiveBookingAsync(SessionId, MemberId, Arg.Any<CancellationToken>()).Returns((ClassBooking?)null);
        _bookingRepo.HasOverlappingBookingAsync(MemberId, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _subRepo.GetUsableForBookingAsync(MemberId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(sub);
        _subRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(sub);

        // Booking vừa thêm được trả lại khi service load response
        ClassBooking? added = null;
        _bookingRepo.AddAsync(Arg.Do<ClassBooking>(b => { added = b; b.Session = session; }), Arg.Any<CancellationToken>());
        _bookingRepo.GetByIdWithDetailsAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(_ => added);

        return (session, sub);
    }

    private ClassBooking ArrangeExistingBooking(
        string status = BookingStatus.Booked, long memberId = MemberId, ClassSession? session = null)
    {
        session ??= CreateSession();
        var booking = new ClassBooking
        {
            Id             = BookingId,
            SessionId      = session.Id,
            MemberId       = memberId,
            SubscriptionId = SubscriptionId,
            BookedBy       = memberId,
            Status         = status,
            Session        = session,
            Member         = CreateMember(memberId),
        };
        _bookingRepo.GetByIdWithDetailsAsync(BookingId, Arg.Any<CancellationToken>()).Returns(booking);
        _bookingRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(booking);
        _sessionRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(session);
        return booking;
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 1. Đặt chỗ
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateBooking_MemberSelfBooks_DeductsClassAndIncrementsEnrolled()
    {
        var (session, sub) = ArrangeBookable();

        // MemberId trong body bị bỏ qua khi MEMBER tự đặt
        var request = new CreateBookingRequest { SessionId = SessionId, MemberId = OtherMemberId };
        var result  = await _sut.CreateBookingAsync(request, MemberId, RoleCodes.Member);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.MemberId.Should().Be(MemberId);
        result.Data.Status.Should().Be(BookingStatus.Booked);
        sub.RemainingClasses.Should().Be(4);
        session.EnrolledCount.Should().Be(4);
        await _bookingRepo.Received(1).AddAsync(
            Arg.Is<ClassBooking>(b => b.MemberId == MemberId && b.BookedBy == MemberId && b.SubscriptionId == SubscriptionId),
            Arg.Any<CancellationToken>());
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateBooking_UnlimitedPlan_KeepsRemainingClassesNull()
    {
        var (_, sub) = ArrangeBookable(sub: CreateSubscription(remaining: null));

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        sub.RemainingClasses.Should().BeNull();
    }

    [Fact]
    public async Task CreateBooking_ReceptionistBooksForMember_RecordsBookedBy()
    {
        ArrangeBookable();

        var result = await _sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = SessionId, MemberId = MemberId }, ReceptionistId, RoleCodes.Receptionist);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        await _bookingRepo.Received(1).AddAsync(
            Arg.Is<ClassBooking>(b => b.MemberId == MemberId && b.BookedBy == ReceptionistId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateBooking_ReceptionistWithoutMemberId_ReturnsValidationError()
    {
        var result = await _sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = SessionId }, ReceptionistId, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateBooking_TargetIsNotMember_ReturnsMemberInvalid()
    {
        _userRepo.GetByIdWithProfileAsync(CoachId, Arg.Any<CancellationToken>()).Returns(CreateMember(CoachId, role: RoleCodes.Coach));

        var result = await _sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = SessionId, MemberId = CoachId }, ReceptionistId, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.MemberInvalid);
    }

    [Fact]
    public async Task CreateBooking_SessionFull_ReturnsSessionFull()
    {
        var (session, sub) = ArrangeBookable(session: CreateSession(enrolled: 20, capacity: 20));

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.SessionFull);
        sub.RemainingClasses.Should().Be(5);
        session.EnrolledCount.Should().Be(20);
        await _tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateBooking_SessionAlreadyStarted_ReturnsSessionStarted()
    {
        ArrangeBookable(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(-5)));

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.SessionStarted);
    }

    [Fact]
    public async Task CreateBooking_SessionCancelled_ReturnsSessionCancelled()
    {
        ArrangeBookable(session: CreateSession(status: SessionStatus.Cancelled));

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.SessionCancelled);
    }

    [Fact]
    public async Task CreateBooking_AlreadyBooked_ReturnsAlreadyBooked()
    {
        ArrangeBookable();
        _bookingRepo.GetActiveBookingAsync(SessionId, MemberId, Arg.Any<CancellationToken>())
            .Returns(new ClassBooking { Id = 1, Status = BookingStatus.Booked });

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.AlreadyBooked);
    }

    [Fact]
    public async Task CreateBooking_OverlapsAnotherBooking_ReturnsScheduleConflict()
    {
        ArrangeBookable();
        _bookingRepo.HasOverlappingBookingAsync(MemberId, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.ScheduleConflict);
    }

    [Fact]
    public async Task CreateBooking_NoUsableSubscription_ReturnsNoActiveSubscription()
    {
        ArrangeBookable();
        _subRepo.GetUsableForBookingAsync(MemberId, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns((Subscription?)null);

        var result = await _sut.CreateBookingAsync(new CreateBookingRequest { SessionId = SessionId }, MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.NoActiveSubscription);
    }

    [Fact]
    public async Task CreateBooking_CoachRole_ReturnsForbidden()
    {
        var result = await _sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = SessionId, MemberId = MemberId }, CoachId, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 2. Huỷ đặt chỗ
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CancelBooking_BeforeStart_RefundsClassAndFreesSeat()
    {
        var session = CreateSession(enrolled: 5);
        var booking = ArrangeExistingBooking(session: session);
        var sub     = CreateSubscription(remaining: 2);
        _subRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(sub);

        var result = await _sut.CancelBookingAsync(BookingId, new CancelBookingRequest { CancelReason = "Bận" }, MemberId, RoleCodes.Member);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        booking.Status.Should().Be(BookingStatus.Cancelled);
        booking.CancelReason.Should().Be("Bận");
        booking.CancelledAt.Should().NotBeNull();
        session.EnrolledCount.Should().Be(4);
        sub.RemainingClasses.Should().Be(3);
        await _tx.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelBooking_MemberCancelsOthersBooking_ReturnsForbidden()
    {
        var booking = ArrangeExistingBooking(memberId: OtherMemberId);

        var result = await _sut.CancelBookingAsync(BookingId, new CancelBookingRequest(), MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        booking.Status.Should().Be(BookingStatus.Booked);
    }

    [Fact]
    public async Task CancelBooking_AfterSessionStarted_ReturnsSessionStarted()
    {
        ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(-1)));

        var result = await _sut.CancelBookingAsync(BookingId, new CancelBookingRequest(), MemberId, RoleCodes.Member);

        result.ErrorCode.Should().Be(ErrorCodes.SessionStarted);
    }

    [Fact]
    public async Task CancelBooking_AlreadyCancelled_ReturnsInvalidStatus()
    {
        ArrangeExistingBooking(status: BookingStatus.Cancelled);

        var result = await _sut.CancelBookingAsync(BookingId, new CancelBookingRequest(), ReceptionistId, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.BookingInvalidStatus);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3. Điểm danh
    // ─────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task CheckIn_CoachOfSessionWithinWindow_MarksAttended()
    {
        var booking = ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(10)));

        var result = await _sut.CheckInAsync(BookingId, CoachId, RoleCodes.Coach);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        booking.Status.Should().Be(BookingStatus.Attended);
        booking.CheckedInAt.Should().NotBeNull();
        await _uow.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckIn_CoachOfAnotherSession_ReturnsForbidden()
    {
        ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow));

        var result = await _sut.CheckInAsync(BookingId, CoachId + 1, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task CheckIn_Receptionist_ReturnsForbidden()
    {
        var booking = ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(10)));

        var result = await _sut.CheckInAsync(BookingId, ReceptionistId, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        booking.Status.Should().Be(BookingStatus.Booked);
    }

    [Fact]
    public async Task CheckIn_CenterManager_ReturnsForbidden()
    {
        var booking = ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(10)));

        var result = await _sut.CheckInAsync(BookingId, 1, RoleCodes.CenterManager);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        booking.Status.Should().Be(BookingStatus.Booked);
    }

    [Fact]
    public async Task MarkNoShow_Receptionist_ReturnsForbidden()
    {
        var booking = ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(-10)));

        var result = await _sut.MarkNoShowAsync(BookingId, ReceptionistId, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        booking.Status.Should().Be(BookingStatus.Booked);
    }

    [Fact]
    public async Task CheckIn_TooEarly_ReturnsAttendanceNotOpen()
    {
        var booking = ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddHours(2)));

        var result = await _sut.CheckInAsync(BookingId, CoachId, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.AttendanceNotOpen);
        booking.Status.Should().Be(BookingStatus.Booked);
    }

    [Fact]
    public async Task CheckIn_AfterAttendanceClosed_ReturnsAttendanceNotOpen()
    {
        ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddDays(-3)));

        var result = await _sut.CheckInAsync(BookingId, CoachId, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.AttendanceNotOpen);
    }

    [Fact]
    public async Task CheckIn_CancelledBooking_ReturnsInvalidStatus()
    {
        ArrangeExistingBooking(status: BookingStatus.Cancelled, session: CreateSession(start: DateTimeOffset.UtcNow));

        var result = await _sut.CheckInAsync(BookingId, CoachId, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.BookingInvalidStatus);
    }

    [Fact]
    public async Task MarkNoShow_BeforeSessionStarts_ReturnsAttendanceNotOpen()
    {
        ArrangeExistingBooking(session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(10)));

        var result = await _sut.MarkNoShowAsync(BookingId, CoachId, RoleCodes.Coach);

        result.ErrorCode.Should().Be(ErrorCodes.AttendanceNotOpen);
    }

    [Fact]
    public async Task MarkNoShow_CorrectsAttendedToNoShow_ClearsCheckInTime()
    {
        var booking = ArrangeExistingBooking(status: BookingStatus.Attended, session: CreateSession(start: DateTimeOffset.UtcNow.AddMinutes(-20)));
        booking.CheckedInAt = DateTimeOffset.UtcNow.AddMinutes(-20);

        var result = await _sut.MarkNoShowAsync(BookingId, CoachId, RoleCodes.Coach);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        booking.Status.Should().Be(BookingStatus.NoShow);
        booking.CheckedInAt.Should().BeNull();
    }
}
