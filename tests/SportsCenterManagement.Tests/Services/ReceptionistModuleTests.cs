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
    private readonly IPaymentRepository       _paymentRepo = Substitute.For<IPaymentRepository>();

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
    public async Task MembershipService_CancelPaidSubscription_IsRejected()
    {
        var sut = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var sub = new Subscription { Id = 50, MemberId = 7, Status = SubscriptionStatus.Active };
        _subRepo.GetByIdAsync(50L, Arg.Any<CancellationToken>()).Returns(sub);

        var result = await sut.CancelSubscriptionAsync(50, actorId: 2);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("Hoàn tiền");
        sub.Status.Should().Be(SubscriptionStatus.Active);
    }

    [Fact]
    public async Task MembershipService_FreezeQueuedSubscription_IsRejected()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var today = VietnamClock.Today;
        var sub   = new Subscription { Id = 51, MemberId = 7, Status = SubscriptionStatus.Active, StartDate = today.AddDays(5), EndDate = today.AddDays(35) };
        _subRepo.GetByIdAsync(51L, Arg.Any<CancellationToken>()).Returns(sub);

        var result = await sut.FreezeSubscriptionAsync(51, new FreezeSubscriptionRequest(), actorId: 2);

        result.IsSuccess.Should().BeFalse();
        sub.Status.Should().Be(SubscriptionStatus.Active);
    }

    [Fact]
    public async Task MembershipService_Freeze_CancelsBookingsInsideFreezeWindowAndRefundsClasses()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo,
            bookingRepo: _bookingRepo, sessionRepo: _sessionRepo);
        var today = VietnamClock.Today;
        var sub   = new Subscription { Id = 52, MemberId = 7, Status = SubscriptionStatus.Active, StartDate = today.AddDays(-3), EndDate = today.AddDays(27), RemainingClasses = 5 };
        var inside  = new ClassSession { Id = 1, StartTime = VietnamClock.StartOfDay(today.AddDays(3)).AddHours(8), EnrolledCount = 4 };
        var outside = new ClassSession { Id = 2, StartTime = VietnamClock.StartOfDay(today.AddDays(20)).AddHours(8), EnrolledCount = 4 };
        var b1 = new ClassBooking { Id = 1, SessionId = 1, Session = inside,  SubscriptionId = 52, Status = BookingStatus.Booked };
        var b2 = new ClassBooking { Id = 2, SessionId = 2, Session = outside, SubscriptionId = 52, Status = BookingStatus.Booked };
        _subRepo.GetByIdAsync(52L, Arg.Any<CancellationToken>()).Returns(sub);
        _bookingRepo.GetUpcomingBookedBySubscriptionAsync(52, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([b1, b2]);

        var result = await sut.FreezeSubscriptionAsync(52,
            new FreezeSubscriptionRequest { FrozenUntil = today.AddDays(10) }, actorId: 2);

        result.IsSuccess.Should().BeTrue();
        sub.Status.Should().Be(SubscriptionStatus.Frozen);
        sub.FrozenUntil.Should().Be(today.AddDays(10));
        b1.Status.Should().Be(BookingStatus.Cancelled);
        inside.EnrolledCount.Should().Be(3);
        b2.Status.Should().Be(BookingStatus.Booked);   // sau ngày mở lại ⇒ giữ nguyên
        sub.RemainingClasses.Should().Be(6);
    }

    [Fact]
    public async Task MembershipService_Freeze_BeyondQuota_IsRejected()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var today = VietnamClock.Today;
        var sub   = new Subscription
        {
            Id = 53, MemberId = 7, Status = SubscriptionStatus.Active,
            StartDate = today.AddDays(-3), EndDate = today.AddDays(27),
            FrozenDaysUsed = SubscriptionRules.MaxFreezeDays - 5,
        };
        _subRepo.GetByIdAsync(53L, Arg.Any<CancellationToken>()).Returns(sub);

        var result = await sut.FreezeSubscriptionAsync(53,
            new FreezeSubscriptionRequest { FrozenUntil = today.AddDays(10) }, actorId: 2);

        result.IsSuccess.Should().BeFalse();
        result.ErrorMessage.Should().Contain("còn 5 ngày");
    }

    [Fact]
    public async Task MembershipService_UnfreezeLate_CountsOnlyUntilFrozenUntil()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var today = VietnamClock.Today;
        var sub   = new Subscription
        {
            Id = 54, MemberId = 7, Status = SubscriptionStatus.Frozen,
            StartDate = today.AddDays(-20), EndDate = today.AddDays(10),
            FrozenAt = today.AddDays(-10), FrozenUntil = today.AddDays(-4),
            Plan = new MembershipPlan { Id = 1, Name = "Gói 1 Tháng" },
        };
        _subRepo.GetByIdAsync(54L, Arg.Any<CancellationToken>()).Returns(sub);

        var result = await sut.UnfreezeSubscriptionAsync(54, actorId: 2);

        result.IsSuccess.Should().BeTrue();
        sub.EndDate.Should().Be(today.AddDays(16));   // chỉ cộng 6 ngày đã hẹn, không cộng thừa
        sub.FrozenDaysUsed.Should().Be(6);
    }

    [Fact]
    public async Task MembershipService_UnfreezeAsync_ExtendsEndDateByFrozenDays()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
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

    [Fact]
    public async Task CheckinService_LookupWithLeadingZeroPhone_DoesNotTreatAsNumericUserId()
    {
        var sut    = new CheckinService(_uow, _checkinRepo, _userRepo, _subRepo, _bookingRepo, _auditRepo);
        var member = CreateMember(7);

        _userRepo.GetByMemberCodeOrPhoneAsync("091300", Arg.Any<CancellationToken>()).Returns(member);
        _subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([]);
        _bookingRepo.GetMemberBookingsForDateRangeAsync(
                7, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await sut.LookupMemberAsync("091300");

        result.IsSuccess.Should().BeTrue();
        await _userRepo.DidNotReceive().GetByIdWithProfileAsync(91300, Arg.Any<CancellationToken>());
        await _userRepo.Received(1).GetByMemberCodeOrPhoneAsync("091300", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MembershipService_CreateSubscription_WhenMemberHasFrozenSub_QueuesAfterFrozenEndDate()
    {
        var sut    = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var member = CreateMember(7);
        var today  = VietnamClock.Today;
        var plan   = new MembershipPlan { Id = 2, Code = "M1", Name = "Gói 30 ngày", DurationDays = 30, Price = 500_000, IsActive = true };
        var frozen = new Subscription
        {
            Id        = 55,
            MemberId  = 7,
            PlanId    = 2,
            StartDate = today.AddDays(-10),
            EndDate   = today.AddDays(20),
            Status    = SubscriptionStatus.Frozen,
            Plan      = plan,
            Member    = member,
        };

        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _planRepo.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(plan);
        _subRepo.GetActiveByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns((Subscription?)null);
        _subRepo.GetLatestActiveAsync(7, today, null, Arg.Any<CancellationToken>()).Returns(frozen);

        Subscription? captured = null;
        await _subRepo.AddAsync(Arg.Do<Subscription>(s =>
        {
            s.Id     = 101;
            s.Plan   = plan;
            s.Member = member;
            captured = s;
        }), Arg.Any<CancellationToken>());
        _subRepo.GetByIdAsync(101L, Arg.Any<CancellationToken>()).Returns(_ => captured);

        var result = await sut.CreateSubscriptionAsync(new CreateSubscriptionRequest
        {
            MemberId  = 7,
            PlanId    = 2,
            StartDate = today,
        }, createdBy: 2);

        result.IsSuccess.Should().BeTrue();
        result.Data!.StartDate.Should().Be(frozen.EndDate.AddDays(1));
        result.Data.EndDate.Should().Be(frozen.EndDate.AddDays(30));
    }

    [Fact]
    public async Task BookingService_ReceptionistBookAndCancelOnBehalfOfMember_DeductsAndRefundsClassQuota()
    {
        var sut    = new BookingService(_uow, _bookingRepo, _sessionRepo, _subRepo, _userRepo, _auditRepo);
        var member = CreateMember(7);
        var today  = VietnamClock.Today;
        var start  = DateTimeOffset.UtcNow.AddHours(4);
        var end    = start.AddHours(1);

        var session = new ClassSession
        {
            Id            = 20,
            ClassId       = 1,
            CoachId       = 3,
            RoomId        = 1,
            StartTime     = start,
            EndTime       = end,
            MaxCapacity   = 15,
            EnrolledCount = 5,
            Status        = SessionStatus.Scheduled,
            Class         = new Class { Id = 1, Name = "Yoga Cơ Bản" },
            Coach         = new User { Id = 3, FullName = "HLV Minh" },
            Room          = new Room { Id = 1, Name = "Phòng Yoga 1" },
        };
        var sub = new Subscription
        {
            Id               = 30,
            MemberId         = 7,
            PlanId           = 1,
            StartDate        = today.AddDays(-5),
            EndDate          = today.AddDays(25),
            RemainingClasses = 8,
            Status           = SubscriptionStatus.Active,
        };

        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _sessionRepo.GetByIdForUpdateAsync(20L, Arg.Any<CancellationToken>()).Returns(session);
        _subRepo.GetUsableForBookingAsync(7, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(sub);
        _subRepo.GetByIdForUpdateAsync(30L, Arg.Any<CancellationToken>()).Returns(sub);

        ClassBooking? savedBooking = null;
        await _bookingRepo.AddAsync(Arg.Do<ClassBooking>(b =>
        {
            b.Id           = 500;
            b.Session      = session;
            b.Member       = member;
            b.Subscription = sub;
            savedBooking   = b;
        }), Arg.Any<CancellationToken>());
        _bookingRepo.GetByIdWithDetailsAsync(500, Arg.Any<CancellationToken>()).Returns(_ => savedBooking);
        _bookingRepo.GetByIdForUpdateAsync(500L, Arg.Any<CancellationToken>()).Returns(_ => savedBooking);

        // 1. Lễ tân đặt lớp hộ hội viên
        var bookRes = await sut.CreateBookingAsync(
            new CreateBookingRequest { SessionId = 20, MemberId = 7 },
            actorId: 2, actorRole: RoleCodes.Receptionist);

        bookRes.IsSuccess.Should().BeTrue();
        sub.RemainingClasses.Should().Be(7);
        session.EnrolledCount.Should().Be(6);

        // 2. Lễ tân hỗ trợ huỷ lớp cho hội viên -> hoàn lại 1 buổi
        var cancelRes = await sut.CancelBookingAsync(
            500, new CancelBookingRequest { CancelReason = "Hội viên báo bận tại quầy" },
            actorId: 2, actorRole: RoleCodes.Receptionist);

        cancelRes.IsSuccess.Should().BeTrue();
        cancelRes.Data!.Status.Should().Be(BookingStatus.Cancelled);
        sub.RemainingClasses.Should().Be(8);
        session.EnrolledCount.Should().Be(5);
    }

    [Fact]
    public async Task MembershipService_UnfreezeAsync_ShiftsQueuedRenewalByFrozenDays()
    {
        var sut   = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var today = VietnamClock.Today;
        var frozen = new Subscription
        {
            Id = 99, MemberId = 7, Status = SubscriptionStatus.Frozen,
            StartDate = today.AddDays(-20), EndDate = today.AddDays(10), FrozenAt = today.AddDays(-5),
        };
        var renewal = new Subscription
        {
            Id = 100, MemberId = 7, Status = SubscriptionStatus.Active,
            StartDate = today.AddDays(11), EndDate = today.AddDays(40),
        };
        var oldExpired = new Subscription
        {
            Id = 50, MemberId = 7, Status = SubscriptionStatus.Expired,
            StartDate = today.AddDays(-60), EndDate = today.AddDays(-21),
        };
        _subRepo.GetByIdAsync(99L, Arg.Any<CancellationToken>()).Returns(frozen);
        _subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>())
            .Returns(new List<Subscription> { renewal, frozen, oldExpired });

        var result = await sut.UnfreezeSubscriptionAsync(99, actorId: 2);

        result.IsSuccess.Should().BeTrue();
        frozen.EndDate.Should().Be(today.AddDays(15));
        renewal.StartDate.Should().Be(today.AddDays(16), "gói gia hạn bắt đầu ngay sau ngày kết thúc mới của gói vừa mở bảo lưu");
        renewal.EndDate.Should().Be(today.AddDays(45));
        oldExpired.StartDate.Should().Be(today.AddDays(-60));
    }

    [Fact]
    public async Task MembershipService_SubscribeSelf_WhenMemberHasFrozenSub_QueuesAfterFrozenEndDate()
    {
        var sut    = new MembershipService(_planRepo, _subRepo, _paymentRepo, _userRepo, _auditRepo);
        var member = CreateMember(7);
        var today  = VietnamClock.Today;
        var plan   = new MembershipPlan { Id = 2, Code = "M1", Name = "Gói 30 ngày", DurationDays = 30, Price = 500_000, IsActive = true };
        var frozen = new Subscription
        {
            Id = 55, MemberId = 7, PlanId = 2, Status = SubscriptionStatus.Frozen,
            StartDate = today.AddDays(-10), EndDate = today.AddDays(20), Plan = plan, Member = member,
        };

        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(member);
        _planRepo.GetByIdAsync(2, Arg.Any<CancellationToken>()).Returns(plan);
        _subRepo.GetActiveByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns((Subscription?)null);
        _subRepo.GetLatestActiveAsync(7, today, null, Arg.Any<CancellationToken>()).Returns(frozen);

        Subscription? captured = null;
        await _subRepo.AddAsync(Arg.Do<Subscription>(s =>
        {
            s.Id = 102; s.Plan = plan; s.Member = member; captured = s;
        }), Arg.Any<CancellationToken>());
        _subRepo.GetByIdAsync(102L, Arg.Any<CancellationToken>()).Returns(_ => captured);

        var result = await sut.SubscribeSelfAsync(7, 2);

        result.IsSuccess.Should().BeTrue();
        captured!.StartDate.Should().Be(frozen.EndDate.AddDays(1));
        captured.EndDate.Should().Be(frozen.EndDate.AddDays(30));
    }
}
