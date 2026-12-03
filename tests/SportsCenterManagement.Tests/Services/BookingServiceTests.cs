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
    private readonly IClassBookingRepository _bookings = Substitute.For<IClassBookingRepository>();
    private readonly IClassSessionRepository _sessions = Substitute.For<IClassSessionRepository>();
    private readonly ISubscriptionRepository _subscriptions = Substitute.For<ISubscriptionRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IAuditLogRepository _auditLogs = Substitute.For<IAuditLogRepository>();
    private readonly IBookingTransaction _transaction = Substitute.For<IBookingTransaction>();
    private readonly BookingService _service;

    public BookingServiceTests()
    {
        _bookings.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_transaction);
        _service = new BookingService(_bookings, _sessions, _subscriptions, _users, _auditLogs);
    }

    [Fact]
    public async Task CancelBookingAsync_MemberWithinFourHours_ReturnsDeadlineError()
    {
        var now = DateTimeOffset.UtcNow;
        var booking = new ClassBooking { Id = 10, SessionId = 20, SubscriptionId = 30, MemberId = 40, Status = BookingStatus.Booked };
        _bookings.LockByIdAsync(10, Arg.Any<CancellationToken>()).Returns(booking);
        _sessions.LockByIdAsync(20, Arg.Any<CancellationToken>()).Returns(new ClassSession { Id = 20, StartTime = now.AddHours(3), EnrolledCount = 1 });
        _subscriptions.LockByIdAsync(30, Arg.Any<CancellationToken>()).Returns(new Subscription { Id = 30, RemainingClasses = 2 });

        var result = await _service.CancelBookingAsync(10, new CancelBookingRequest(), 40, RoleCodes.Member);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.BookingCancellationDeadlinePassed);
        await _bookings.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelBookingAsync_EligibleMember_RestoresCapacityAndClassCredit()
    {
        var booking = new ClassBooking { Id = 10, SessionId = 20, SubscriptionId = 30, MemberId = 40, Status = BookingStatus.Booked };
        var session = new ClassSession { Id = 20, StartTime = DateTimeOffset.UtcNow.AddHours(6), EnrolledCount = 3 };
        var subscription = new Subscription { Id = 30, RemainingClasses = 2 };
        _bookings.LockByIdAsync(10, Arg.Any<CancellationToken>()).Returns(booking);
        _sessions.LockByIdAsync(20, Arg.Any<CancellationToken>()).Returns(session);
        _subscriptions.LockByIdAsync(30, Arg.Any<CancellationToken>()).Returns(subscription);

        var result = await _service.CancelBookingAsync(10, new CancelBookingRequest { CancelReason = "Thay đổi lịch" }, 40, RoleCodes.Member);

        result.IsSuccess.Should().BeTrue();
        booking.Status.Should().Be(BookingStatus.Cancelled);
        booking.CancelReason.Should().Be("Thay đổi lịch");
        session.EnrolledCount.Should().Be(2);
        subscription.RemainingClasses.Should().Be(3);
        await _bookings.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateBookingAsync_OverlappingClass_ReturnsScheduleConflict()
    {
        var start = DateTimeOffset.UtcNow.AddDays(1);
        var session = new ClassSession
        {
            Id = 20, StartTime = start, EndTime = start.AddHours(1), Status = SessionStatus.Scheduled,
            EnrolledCount = 0, MaxCapacity = 12,
        };
        var member = new User { Id = 40, Status = UserStatus.Active, Role = new Role { Code = RoleCodes.Member } };
        _users.GetByIdWithProfileAsync(40, Arg.Any<CancellationToken>()).Returns(member);
        _sessions.LockByIdAsync(20, Arg.Any<CancellationToken>()).Returns(session);
        _subscriptions.LockEligibleForBookingAsync(40, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>())
            .Returns(new Subscription { Id = 30, RemainingClasses = 2 });
        _bookings.HasActiveBookingAsync(20, 40, Arg.Any<CancellationToken>()).Returns(false);
        _bookings.HasOverlappingBookingAsync(40, session.StartTime, session.EndTime, Arg.Any<CancellationToken>()).Returns(true);

        var result = await _service.CreateBookingAsync(new CreateBookingRequest { SessionId = 20 }, 40, null);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.BookingScheduleConflict);
        await _bookings.DidNotReceive().AddAsync(Arg.Any<ClassBooking>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckInAsync_CoachForAnotherCoachSession_IsForbidden()
    {
        var booking = new ClassBooking { Id = 10, SessionId = 20, Status = BookingStatus.Booked };
        _bookings.LockByIdAsync(10, Arg.Any<CancellationToken>()).Returns(booking);
        _sessions.LockByIdAsync(20, Arg.Any<CancellationToken>()).Returns(new ClassSession { Id = 20, CoachId = 99 });

        var result = await _service.CheckInAsync(10, 88, RoleCodes.Coach);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _bookings.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckInAsync_AssignedCoach_MarksBookingAttended()
    {
        var booking = new ClassBooking { Id = 10, SessionId = 20, Status = BookingStatus.Booked };
        _bookings.LockByIdAsync(10, Arg.Any<CancellationToken>()).Returns(booking);
        _sessions.LockByIdAsync(20, Arg.Any<CancellationToken>()).Returns(new ClassSession { Id = 20, CoachId = 88 });

        var result = await _service.CheckInAsync(10, 88, RoleCodes.Coach);

        result.IsSuccess.Should().BeTrue();
        booking.Status.Should().Be(BookingStatus.Attended);
        booking.CheckedInAt.Should().NotBeNull();
        await _bookings.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
