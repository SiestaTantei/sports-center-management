using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.CoachAttendances;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class CoachAttendanceServiceTests
{
    private const long SessionId = 100;
    private const long CoachId   = 4;
    private const long StaffId   = 2;

    private readonly ICoachAttendanceRepository _attendanceRepo = Substitute.For<ICoachAttendanceRepository>();
    private readonly IClassSessionRepository    _sessionRepo    = Substitute.For<IClassSessionRepository>();
    private readonly IAuditLogRepository        _auditRepo      = Substitute.For<IAuditLogRepository>();
    private readonly CoachAttendanceService     _sut;

    public CoachAttendanceServiceTests()
    {
        _sut = new CoachAttendanceService(_attendanceRepo, _sessionRepo, _auditRepo);
    }

    private static ClassSession CreateSession(DateTimeOffset start, string status = SessionStatus.Scheduled) => new()
    {
        Id        = SessionId,
        ClassId   = 1,
        CoachId   = CoachId,
        RoomId    = 10,
        StartTime = start,
        EndTime   = start.AddHours(1),
        Status    = status,
        Class     = new Class { Id = 1, Name = "Yoga Sáng" },
        Room      = new Room { Id = 10, Name = "Phòng 1" },
        Coach     = new User { Id = CoachId, FullName = "HLV Lan", Phone = "0900000002" },
    };

    [Fact]
    public async Task MarkPresent_WithinOnTimeWindow_SetsStatusPresent()
    {
        var session = CreateSession(DateTimeOffset.UtcNow.AddMinutes(10));
        _sessionRepo.GetByIdWithDetailsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.MarkPresentAsync(SessionId, "Đến đúng giờ", StaffId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.Status.Should().Be(CoachAttendanceStatus.Present);
        result.Data.LateMinutes.Should().BeNull();
        result.Data.Note.Should().Be("Đến đúng giờ");
        await _attendanceRepo.Received(1).AddAsync(
            Arg.Is<CoachAttendance>(a => a.SessionId == SessionId && a.CoachId == CoachId && a.Status == CoachAttendanceStatus.Present && a.RecordedBy == StaffId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MarkPresent_MoreThan5MinutesAfterStart_SetsStatusLateAndLateMinutes()
    {
        var session = CreateSession(DateTimeOffset.UtcNow.AddMinutes(-12));
        _sessionRepo.GetByIdWithDetailsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.MarkPresentAsync(SessionId, null, StaffId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.Status.Should().Be(CoachAttendanceStatus.Late);
        result.Data.LateMinutes.Should().BeGreaterOrEqualTo(11);
    }

    [Fact]
    public async Task MarkPresent_MoreThan30MinutesBeforeStart_ReturnsAttendanceNotOpen()
    {
        var session = CreateSession(DateTimeOffset.UtcNow.AddMinutes(45));
        _sessionRepo.GetByIdWithDetailsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.MarkPresentAsync(SessionId, null, StaffId);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.AttendanceNotOpen);
    }

    [Fact]
    public async Task MarkAbsent_BeforeSessionStart_ReturnsAttendanceNotOpen()
    {
        var session = CreateSession(DateTimeOffset.UtcNow.AddMinutes(10));
        _sessionRepo.GetByIdWithDetailsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.MarkAbsentAsync(SessionId, "Chưa tới", StaffId);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.AttendanceNotOpen);
    }

    [Fact]
    public async Task MarkAbsent_AfterSessionStart_SetsStatusAbsentAndClearsCheckedInAt()
    {
        var session  = CreateSession(DateTimeOffset.UtcNow.AddMinutes(-15));
        var existing = new CoachAttendance
        {
            Id          = 5,
            SessionId   = SessionId,
            CoachId     = CoachId,
            Status      = CoachAttendanceStatus.Present,
            CheckedInAt = DateTimeOffset.UtcNow.AddMinutes(-20),
            RecordedBy  = StaffId,
        };
        _sessionRepo.GetByIdWithDetailsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);
        _attendanceRepo.GetBySessionIdAsync(SessionId, Arg.Any<CancellationToken>()).Returns(existing);

        var result = await _sut.MarkAbsentAsync(SessionId, "Báo nghỉ đột xuất", StaffId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.Status.Should().Be(CoachAttendanceStatus.Absent);
        result.Data.CheckedInAt.Should().BeNull();
        result.Data.Note.Should().Be("Báo nghỉ đột xuất");
    }

    [Fact]
    public async Task GetByDate_SummarizesCountsCorrectly()
    {
        var today = VietnamClock.Today;
        var s1 = CreateSession(DateTimeOffset.UtcNow);
        var s2 = new ClassSession { Id = 101, CoachId = CoachId, StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1), Status = SessionStatus.Scheduled };
        var s3 = new ClassSession { Id = 102, CoachId = CoachId, StartTime = DateTimeOffset.UtcNow, EndTime = DateTimeOffset.UtcNow.AddHours(1), Status = SessionStatus.Scheduled };

        _attendanceRepo.GetSessionsInRangeAsync(Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), null, Arg.Any<CancellationToken>())
            .Returns([s1, s2, s3]);
        _attendanceRepo.GetBySessionIdsAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new CoachAttendance { Id = 1, SessionId = 100, CoachId = CoachId, Status = CoachAttendanceStatus.Present, CheckedInAt = s1.StartTime },
                new CoachAttendance { Id = 2, SessionId = 101, CoachId = CoachId, Status = CoachAttendanceStatus.Absent },
            ]);

        var result = await _sut.GetByDateAsync(new CoachAttendanceQuery { Date = today });

        result.IsSuccess.Should().BeTrue();
        result.Data!.Total.Should().Be(3);
        result.Data.Present.Should().Be(1);
        result.Data.Absent.Should().Be(1);
        result.Data.Pending.Should().Be(1);
    }
}
