using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.DTOs.Checkins;
using SportsCenterManagement.Application.DTOs.Memberships.Requests;
using SportsCenterManagement.Application.DTOs.SupportRequests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class ReceptionistModuleTests
{
    private readonly IUnitOfWork              _uow         = Substitute.For<IUnitOfWork>();
    private readonly IMemberCheckinRepository _checkinRepo = Substitute.For<IMemberCheckinRepository>();
    private readonly IClassBookingRepository  _bookingRepo = Substitute.For<IClassBookingRepository>();
    private readonly IClassSessionRepository  _sessionRepo = Substitute.For<IClassSessionRepository>();
    private readonly ISubscriptionRepository  _subRepo     = Substitute.For<ISubscriptionRepository>();
    private readonly IMembershipPlanRepository _planRepo   = Substitute.For<IMembershipPlanRepository>();
    private readonly ISupportRequestRepository _supportRepo = Substitute.For<ISupportRequestRepository>();
    private readonly IUserRepository          _userRepo    = Substitute.For<IUserRepository>();
    private readonly IAuditLogRepository      _auditRepo   = Substitute.For<IAuditLogRepository>();

    public ReceptionistModuleTests()
    {
        var tx = Substitute.For<IUnitOfWorkTransaction>();
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(tx);
    }

    private static User CreateMember(long id = 7) => new()
    {
        Id       = id,
        FullName = "Nguyễn Thảo Vy",
        Phone    = "0913000001",
        Status   = UserStatus.Active,
        Role     = new Role { Id = 4, Code = RoleCodes.Member, Name = "Member" },
        MemberProfile = new MemberProfile { UserId = id, MemberCode = "MEM0007" },
    };

    [Fact]
    public async Task CheckinService_WhenSubscriptionExpired_ReturnsSubscriptionExpired()
    {
        var sut    = new CheckinService(_uow, _checkinRepo, _userRepo, _subRepo, _bookingRepo, _auditRepo);
        var member = CreateMember();
        var today  = VietnamClock.Today;

        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns(
        [
            new Subscription
            {
                Id        = 10,
                MemberId  = 7,
                StartDate = today.AddDays(-35),
                EndDate   = today.AddDays(-5),
                Status    = SubscriptionStatus.Expired,
                Plan      = new MembershipPlan { Id = 1, Name = "Gói 1 Tháng" },
            },
        ]);

        var result = await sut.CreateCheckinAsync(new CreateCheckinRequest { MemberId = 7 }, staffId: 2);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.SubscriptionExpired);
    }

    [Fact]
    public async Task CheckinService_WhenSubscriptionFrozen_ReturnsSubscriptionFrozen()
    {
        var sut    = new CheckinService(_uow, _checkinRepo, _userRepo, _subRepo, _bookingRepo, _auditRepo);
        var member = CreateMember();
        var today  = VietnamClock.Today;

        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns(
        [
            new Subscription
            {
                Id        = 11,
                MemberId  = 7,
                StartDate = today.AddDays(-10),
                EndDate   = today.AddDays(20),
                Status    = SubscriptionStatus.Frozen,
                Plan      = new MembershipPlan { Id = 1, Name = "Gói 1 Tháng" },
            },
        ]);

        var result = await sut.CreateCheckinAsync(new CreateCheckinRequest { MemberId = 7 }, staffId: 2);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.SubscriptionFrozen);
    }

    [Fact]
    public async Task CheckinService_WhenExpiringWithin3Days_AllowsWithWarningStatus()
    {
        var sut    = new CheckinService(_uow, _checkinRepo, _userRepo, _subRepo, _bookingRepo, _auditRepo);
        var member = CreateMember();
        var today  = VietnamClock.Today;
        var sub    = new Subscription
        {
            Id        = 12,
            MemberId  = 7,
            StartDate = today.AddDays(-28),
            EndDate   = today.AddDays(2),
            Status    = SubscriptionStatus.Active,
            Plan      = new MembershipPlan { Id = 1, Name = "Gói 1 Tháng" },
        };

        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([sub]);
        _checkinRepo.GetByIdWithDetailsAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(ci => new MemberCheckin
            {
                Id             = 1,
                MemberId       = 7,
                Member         = member,
                Subscription   = sub,
                CheckinStatus  = CheckinStatus.Warning,
                WarningMessage = "Sắp hết hạn",
                CheckedInAt    = DateTimeOffset.UtcNow,
                CheckedInByStaff = new User { Id = 2, FullName = "Trần Thu Hà" },
            });

        var result = await sut.CreateCheckinAsync(new CreateCheckinRequest { MemberId = 7 }, staffId: 2);

        result.IsSuccess.Should().BeTrue();
        result.Data!.CheckinStatus.Should().Be(CheckinStatus.Warning);
    }

    [Fact]
    public async Task BookingService_CreateBookingAsync_WhenSessionFull_ReturnsSessionFull()
    {
        var sut    = new BookingService(_uow, _bookingRepo, _sessionRepo, _subRepo, _userRepo, _auditRepo);
        var member = CreateMember();

        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _sessionRepo.GetByIdForUpdateAsync(100L, Arg.Any<CancellationToken>()).Returns(new ClassSession
        {
            Id            = 100,
            MaxCapacity   = 20,
            EnrolledCount = 20, // Đầy chỗ
            Status        = SessionStatus.Scheduled,
            StartTime     = DateTimeOffset.UtcNow.AddHours(3),
            EndTime       = DateTimeOffset.UtcNow.AddHours(4),
        });

        var result = await sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = 100, MemberId = 7 }, bookedBy: 2, memberIdOverride: 7);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.SessionFull);
    }

    [Fact]
    public async Task BookingService_CreateBookingAsync_WhenTimeOverlap_ReturnsBookingTimeConflict()
    {
        var sut    = new BookingService(_uow, _bookingRepo, _sessionRepo, _subRepo, _userRepo, _auditRepo);
        var member = CreateMember();

        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _sessionRepo.GetByIdForUpdateAsync(101L, Arg.Any<CancellationToken>()).Returns(new ClassSession
        {
            Id            = 101,
            MaxCapacity   = 20,
            EnrolledCount = 5,
            Status        = SessionStatus.Scheduled,
            StartTime     = DateTimeOffset.UtcNow.AddHours(3),
            EndTime       = DateTimeOffset.UtcNow.AddHours(4),
        });
        _bookingRepo.HasActiveBookingAsync(101, 7, Arg.Any<CancellationToken>()).Returns(false);
        _bookingRepo.HasMemberTimeConflictAsync(7, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = 101, MemberId = 7 }, bookedBy: 2, memberIdOverride: 7);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.BookingTimeConflict);
    }

    [Fact]
    public async Task BookingService_CancelBookingAsync_DecrementsEnrolledAndRefundsRemainingClasses()
    {
        var sut     = new BookingService(_uow, _bookingRepo, _sessionRepo, _subRepo, _userRepo, _auditRepo);
        var member  = CreateMember();
        var session = new ClassSession
        {
            Id            = 102,
            MaxCapacity   = 20,
            EnrolledCount = 8,
            Status        = SessionStatus.Scheduled,
            StartTime     = DateTimeOffset.UtcNow.AddHours(5),
            EndTime       = DateTimeOffset.UtcNow.AddHours(6),
        };
        var sub = new Subscription
        {
            Id               = 50,
            MemberId         = 7,
            RemainingClasses = 4,
            Status           = SubscriptionStatus.Active,
        };
        var booking = new ClassBooking
        {
            Id             = 500,
            SessionId      = 102,
            MemberId       = 7,
            SubscriptionId = 50,
            Status         = BookingStatus.Booked,
            Session        = session,
            Subscription   = sub,
            Member         = member,
        };

        _bookingRepo.GetByIdWithDetailsAsync(500, Arg.Any<CancellationToken>()).Returns(booking);
        _userRepo.GetByIdForUpdateAsync(7L, Arg.Any<CancellationToken>()).Returns(member);
        _sessionRepo.GetByIdForUpdateAsync(102L, Arg.Any<CancellationToken>()).Returns(session);
        _subRepo.GetByIdForUpdateAsync(50L, Arg.Any<CancellationToken>()).Returns(sub);
        _bookingRepo.GetByIdForUpdateAsync(500L, Arg.Any<CancellationToken>()).Returns(booking);

        var result = await sut.CancelBookingAsync(500, new CancelBookingRequest { CancelReason = "Khách bận" }, actorId: 2);

        result.IsSuccess.Should().BeTrue();
        booking.Status.Should().Be(BookingStatus.Cancelled);
        session.EnrolledCount.Should().Be(7);
        sub.RemainingClasses.Should().Be(5);
    }

    [Fact]
    public async Task MembershipService_UnfreezeAsync_ExtendsEndDateByFrozenDays()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _userRepo, _auditRepo);
        var today = VietnamClock.Today;
        var sub   = new Subscription
        {
            Id        = 99,
            MemberId  = 7,
            Status    = SubscriptionStatus.Frozen,
            StartDate = today.AddDays(-20),
            EndDate   = today.AddDays(10),
            FrozenAt  = today.AddDays(-5),
            Plan      = new MembershipPlan { Id = 1, Name = "Gói 1 Tháng" },
            Member    = CreateMember(),
        };
        _subRepo.GetByIdAsync(99L, Arg.Any<CancellationToken>()).Returns(sub);

        var result = await sut.UnfreezeSubscriptionAsync(99, actorId: 2);

        result.IsSuccess.Should().BeTrue();
        sub.Status.Should().Be(SubscriptionStatus.Active);
        sub.EndDate.Should().Be(today.AddDays(15));
    }

    [Fact]
    public async Task SupportRequestService_WhenResolvingWithoutNote_ReturnsValidationError()
    {
        var sut    = new SupportRequestService(_supportRepo, _userRepo, _auditRepo);
        var ticket = new SupportRequest
        {
            Id          = 1,
            TicketCode  = "SR-20261203-1111",
            MemberId    = 7,
            Status      = SupportStatus.InProgress,
            Subject     = "Hỗ trợ tủ đồ",
            Description = "Quên mật khẩu tủ",
        };
        _supportRepo.GetByIdWithDetailsAsync(1, Arg.Any<CancellationToken>()).Returns(ticket);

        var result = await sut.UpdateStatusAsync(1, new UpdateSupportStatusRequest { Status = SupportStatus.Resolved }, staffId: 2);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
    }
}
