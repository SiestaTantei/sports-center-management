using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

/// <summary>Mua gói lần 2+: hàng đợi gói, nâng cấp, kích hoạt sớm khi hết buổi, tổng quan gói.</summary>
public sealed class PackagePurchaseFlowTests
{
    private static readonly DateOnly Today = VietnamClock.Today;

    private static MembershipPlan Plan(int id, decimal price, int? maxClasses, int days = 30) => new()
    {
        Id = id, Code = $"P{id}", Name = $"Gói {id}", Price = price, MaxClasses = maxClasses, DurationDays = days, IsActive = true,
    };

    private static Subscription Sub(long id, MembershipPlan plan, DateOnly start, int? remaining,
        string status = SubscriptionStatus.Active, string? type = SubscriptionPurchaseType.Renew) => new()
    {
        Id = id, MemberId = 7, PlanId = plan.Id, Plan = plan, Status = status, PurchaseType = type,
        StartDate = start, EndDate = start.AddDays(plan.DurationDays - 1), RemainingClasses = remaining,
    };

    // ── Giá trị còn lại khi nâng cấp ─────────────────────────────────────────

    [Fact]
    public void UpgradeCredit_ClassLimitedPlan_PricePerClassTimesRemaining()
    {
        // Gói 1 triệu / 10 buổi, đã học 3 ⇒ còn 7 buổi = 700k; nâng lên gói 2 triệu ⇒ trả thêm 1tr3.
        var oldPlan = Plan(1, 1_000_000m, 10);
        var current = Sub(1, oldPlan, Today.AddDays(-5), remaining: 7);

        var credit = SubscriptionQueue.UpgradeCredit(current, oldPlan, Today);

        credit.Should().Be(700_000m);
        (2_000_000m - credit).Should().Be(1_300_000m);
    }

    [Fact]
    public void UpgradeCredit_UsesPriceAndClassesAtPurchase_NotCurrentPlanValues()
    {
        // Bán lúc 1 triệu / 10 buổi; sau đó Quản lý đổi gói thành 2 triệu / 5 buổi ⇒ vẫn tính theo lúc mua.
        var plan    = Plan(1, 2_000_000m, 5);
        var current = Sub(1, plan, Today.AddDays(-5), remaining: 7);
        current.PlanPrice = 1_000_000m;
        current.PlanMaxClasses = 10;
        current.PlanDurationDays = 30;

        SubscriptionQueue.UpgradeCredit(current, plan, Today).Should().Be(700_000m);
    }

    [Fact]
    public void UpgradeCredit_CountsBookedButNotYetAttendedClasses()
    {
        // Còn 4 buổi + 2 buổi đã đặt chưa học (2 buổi này chuyển sang gói mới) ⇒ quy đổi 6/10 buổi.
        var oldPlan = Plan(1, 1_000_000m, 10);
        var current = Sub(1, oldPlan, Today.AddDays(-5), remaining: 4);

        SubscriptionQueue.UpgradeCredit(current, oldPlan, Today, bookedAhead: 2).Should().Be(600_000m);
    }

    [Fact]
    public void UpgradeCredit_IgnoresCarriedOverClasses()
    {
        var oldPlan = Plan(1, 1_000_000m, 10);
        var current = Sub(1, oldPlan, Today, remaining: 13); // 10 buổi gói + 3 buổi chuyển sang

        SubscriptionQueue.UpgradeCredit(current, oldPlan, Today).Should().Be(1_000_000m);
    }

    [Fact]
    public void UpgradeCredit_UnlimitedPlan_ByRemainingDays()
    {
        var oldPlan = Plan(1, 3_000_000m, null, days: 30);
        var current = Sub(1, oldPlan, Today.AddDays(-20), remaining: null); // còn 10/30 ngày

        SubscriptionQueue.UpgradeCredit(current, oldPlan, Today).Should().Be(1_000_000m);
    }

    // ── Gói đang dùng ────────────────────────────────────────────────────────

    [Fact]
    public void PickInUse_SkipsUsedUpAndQueuedPackages()
    {
        var plan    = Plan(1, 100m, 10);
        var usedUp  = Sub(1, plan, Today.AddDays(-5), remaining: 0);
        var queued  = Sub(2, plan, Today.AddDays(25), remaining: 10);

        SubscriptionQueue.PickInUse([usedUp, queued], Today).Should().BeNull();

        var early = Sub(3, plan, Today, remaining: 10);
        SubscriptionQueue.PickInUse([usedUp, queued, early], Today).Should().BeSameAs(early);
    }

    // ── Xếp lại hàng đợi ─────────────────────────────────────────────────────

    [Fact]
    public void Rechain_AfterUpgrade_MovesRenewalRightAfterNewPackage()
    {
        var basic    = Plan(1, 100m, 10, days: 30);
        var vip      = Plan(2, 500m, 20, days: 60);
        var cancelled = Sub(1, basic, Today.AddDays(-10), remaining: 5, status: SubscriptionStatus.Cancelled);
        var upgraded = Sub(2, vip, Today, remaining: 20, type: SubscriptionPurchaseType.Upgrade);
        var renewal  = Sub(3, basic, cancelled.EndDate.AddDays(1), remaining: 10); // xếp sau gói cũ ⇒ đang chồng ngày

        var changed = SubscriptionQueue.Rechain([cancelled, upgraded, renewal], Today);

        changed.Should().ContainSingle();
        renewal.StartDate.Should().Be(upgraded.EndDate.AddDays(1));
        renewal.EndDate.Should().Be(renewal.StartDate.AddDays(29));
    }

    [Fact]
    public void Rechain_AfterCancel_PullsRenewalForwardButKeepsStaffChosenDate()
    {
        var plan      = Plan(1, 100m, 10, days: 30);
        var cancelled = Sub(1, plan, Today.AddDays(-5), remaining: 5, status: SubscriptionStatus.Cancelled);
        var renewal   = Sub(2, plan, cancelled.EndDate.AddDays(1), remaining: 10);
        var staffSet  = Sub(3, plan, renewal.EndDate.AddDays(40), remaining: 10, type: SubscriptionPurchaseType.New);

        var staffStart = staffSet.StartDate;

        SubscriptionQueue.Rechain([cancelled, renewal, staffSet], Today);

        renewal.StartDate.Should().Be(Today);            // không để hở ngày
        staffSet.StartDate.Should().Be(staffStart);      // giữ ngày nhân viên chọn vì không bị chồng
    }

    // ── Kích hoạt sớm khi hết buổi ───────────────────────────────────────────

    [Fact]
    public async Task CreateBooking_CurrentOutOfClasses_ActivatesPaidNextPackageToday()
    {
        var uow         = Substitute.For<IUnitOfWork>();
        var bookingRepo = Substitute.For<IClassBookingRepository>();
        var sessionRepo = Substitute.For<IClassSessionRepository>();
        var subRepo     = Substitute.For<ISubscriptionRepository>();
        var userRepo    = Substitute.For<IUserRepository>();
        uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<IUnitOfWorkTransaction>());

        var plan   = Plan(1, 100m, 10);
        var usedUp = Sub(50, plan, Today.AddDays(-5), remaining: 0);
        var next   = Sub(51, plan, usedUp.EndDate.AddDays(1), remaining: 10);
        var start  = DateTimeOffset.UtcNow.AddDays(1);
        var session = new ClassSession
        {
            Id = 100, ClassId = 1, CoachId = 4, RoomId = 10, StartTime = start, EndTime = start.AddHours(1),
            MaxCapacity = 20, EnrolledCount = 0, Status = SessionStatus.Scheduled,
            Class = new Class { Id = 1, Code = "YOGA", Name = "Yoga" },
        };

        userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(new User
        {
            Id = 7, FullName = "A", Phone = "0900", Status = UserStatus.Active, Role = new Role { Id = 3, Code = RoleCodes.Member, Name = "M" },
        });
        sessionRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(session);
        subRepo.GetUsableForBookingAsync(7, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns((Subscription?)null, next);
        subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([usedUp, next]);
        subRepo.GetByIdForUpdateAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(next);
        ClassBooking? added = null;
        bookingRepo.AddAsync(Arg.Do<ClassBooking>(b => { added = b; b.Session = session; }), Arg.Any<CancellationToken>());
        bookingRepo.GetByIdWithDetailsAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns(_ => added);

        var sut    = new BookingService(uow, bookingRepo, sessionRepo, subRepo, userRepo, Substitute.For<IAuditLogRepository>());
        var result = await sut.CreateBookingAsync(new CreateBookingRequest { SessionId = 100 }, 7, RoleCodes.Member);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        next.StartDate.Should().Be(Today);
        next.EndDate.Should().Be(Today.AddDays(29));
        next.RemainingClasses.Should().Be(9);
        added!.SubscriptionId.Should().Be(next.Id);
    }

    [Fact]
    public async Task PreviewBookingSubscription_CurrentOutOfClasses_ShowsNextPackageActivatingEarly()
    {
        var sessionRepo = Substitute.For<IClassSessionRepository>();
        var subRepo     = Substitute.For<ISubscriptionRepository>();
        var plan        = Plan(1, 100m, 10);
        var usedUp      = Sub(50, plan, Today.AddDays(-5), remaining: 0);
        var next        = Sub(51, plan, usedUp.EndDate.AddDays(1), remaining: 10);
        var start       = DateTimeOffset.UtcNow.AddDays(1);
        sessionRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new ClassSession { Id = 100, StartTime = start, EndTime = start.AddHours(1) });
        subRepo.GetUsableForBookingAsync(7, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns((Subscription?)null);
        subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([usedUp, next]);

        var sut = new BookingService(Substitute.For<IUnitOfWork>(), Substitute.For<IClassBookingRepository>(), sessionRepo,
            subRepo, Substitute.For<IUserRepository>(), Substitute.For<IAuditLogRepository>());
        var result = await sut.PreviewSubscriptionAsync(7, 100);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.SubscriptionId.Should().Be(51);
        result.Data.ActivatesEarly.Should().BeTrue();
        result.Data.StartDate.Should().Be(Today);
        next.StartDate.Should().Be(usedUp.EndDate.AddDays(1)); // chỉ xem trước, không đổi dữ liệu
    }

    [Fact]
    public async Task Unfreeze_PushesQueuedRenewalByFrozenDays()
    {
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var plan    = Plan(1, 100m, 10);
        var frozen  = Sub(1, plan, Today.AddDays(-10), remaining: 5, status: SubscriptionStatus.Frozen);
        frozen.FrozenAt = Today.AddDays(-4);
        var renewal = Sub(2, plan, frozen.EndDate.AddDays(1), remaining: 10);
        subRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(frozen);
        subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([frozen, renewal]);

        var sut = new MembershipService(Substitute.For<IMembershipPlanRepository>(), subRepo,
            Substitute.For<IPaymentRepository>(), Substitute.For<IUserRepository>(), Substitute.For<IAuditLogRepository>());
        var oldEnd = frozen.EndDate;
        var result = await sut.UnfreezeSubscriptionAsync(1, 2);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        frozen.EndDate.Should().Be(oldEnd.AddDays(4));
        renewal.StartDate.Should().Be(frozen.EndDate.AddDays(1));
    }

    [Fact]
    public async Task PreviewUpgrade_LongerPlan_ShowsRenewalShiftedAfterNewPackage()
    {
        var planRepo = Substitute.For<IMembershipPlanRepository>();
        var subRepo  = Substitute.For<ISubscriptionRepository>();
        var basic    = Plan(1, 10_000m, 15, days: 30);
        var vip      = Plan(2, 60_000m, 40, days: 60);
        var current  = Sub(1, basic, Today, remaining: 6, type: SubscriptionPurchaseType.New);
        var renewal  = Sub(2, basic, current.EndDate.AddDays(1), remaining: 15);
        planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(vip);
        subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([current, renewal]);
        subRepo.GetLatestActiveAsync(7, Arg.Any<DateOnly>(), Arg.Any<long?>(), Arg.Any<CancellationToken>()).Returns(renewal);
        subRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(renewal);

        var sut = new PaymentService(Substitute.For<IUnitOfWork>(), Substitute.For<IPaymentRepository>(),
            Substitute.For<IPaymentEventRepository>(), Substitute.For<IInvoiceRepository>(), subRepo, planRepo,
            Substitute.For<IUserRepository>(), Substitute.For<IAuditLogRepository>(),
            Substitute.For<SportsCenterManagement.Application.Services.Interfaces.IPaymentGateway>(),
            Substitute.For<INotificationRepository>(), new PaymentOptions(),
            Substitute.For<IClassBookingRepository>(), Substitute.For<IClassSessionRepository>());
        var result = await sut.PreviewCheckoutAsync(7, vip.Id);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        var upgrade = result.Data!.Upgrade;
        upgrade.Allowed.Should().BeTrue();
        upgrade.CreditAmount.Should().Be(4_000m);                 // 10.000 ÷ 15 × 6
        upgrade.EndDate.Should().Be(Today.AddDays(59));
        var shift = upgrade.QueuedPackages.Should().ContainSingle().Subject;
        shift.SubscriptionId.Should().Be(2);
        shift.NewStartDate.Should().Be(Today.AddDays(60));        // ngay sau gói 60 ngày
        shift.NewEndDate.Should().Be(Today.AddDays(89));          // giữ đủ 30 ngày
        shift.Shifted.Should().BeTrue();
        renewal.StartDate.Should().Be(current.EndDate.AddDays(1)); // chỉ mô phỏng, không đổi dữ liệu thật
    }

    // ── Tổng quan gói ────────────────────────────────────────────────────────

    [Fact]
    public async Task PackageSummary_CountsPaidPackagesAndTotalClasses()
    {
        var subRepo = Substitute.For<ISubscriptionRepository>();
        var plan    = Plan(1, 100m, 10);
        var current = Sub(1, plan, Today.AddDays(-5), remaining: 4);
        var queued1 = Sub(2, plan, current.EndDate.AddDays(1), remaining: 10);
        var queued2 = Sub(3, plan, queued1.EndDate.AddDays(1), remaining: 13);
        queued2.CarriedOverClasses = 3;
        var pending = Sub(4, plan, Today, remaining: 10, status: SubscriptionStatus.PendingPayment);
        subRepo.GetByMemberIdAsync(7, Arg.Any<CancellationToken>()).Returns([current, queued1, queued2, pending]);

        var sut = new MembershipService(Substitute.For<IMembershipPlanRepository>(), subRepo,
            Substitute.For<IPaymentRepository>(), Substitute.For<IUserRepository>(), Substitute.For<IAuditLogRepository>());
        var result = await sut.GetPackageSummaryAsync(7);

        result.IsSuccess.Should().BeTrue();
        var data = result.Data!;
        data.TotalPackages.Should().Be(3);
        data.TotalRemainingClasses.Should().Be(27);
        data.ValidUntil.Should().Be(queued2.EndDate);
        data.Packages.Select(p => p.State).Should().Equal("IN_USE", "QUEUED", "QUEUED");
        data.Packages[2].Subscription.CarriedOverClasses.Should().Be(3);
        data.NextActivatesOnBooking.Should().BeFalse();
    }
}
