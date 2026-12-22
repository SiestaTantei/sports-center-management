using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Rooms.Requests;
using SportsCenterManagement.Application.DTOs.Sports.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class CatalogServiceTests
{
    private readonly ISportRepository    _sportRepo    = Substitute.For<ISportRepository>();
    private readonly IRoomRepository     _roomRepo     = Substitute.For<IRoomRepository>();
    private readonly IAuditLogRepository _auditLogRepo = Substitute.For<IAuditLogRepository>();
    private readonly IClassSessionRepository _sessionRepo = Substitute.For<IClassSessionRepository>();
    private readonly IClassRepository    _classRepo    = Substitute.For<IClassRepository>();

    public CatalogServiceTests()
    {
        _sessionRepo.GetUpcomingScheduledByRoomAsync(Arg.Any<int>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<ClassSession>());
        _classRepo.GetByDefaultRoomAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new List<Class>());
    }

    private RoomService CreateRoomService() => new(_roomRepo, _auditLogRepo, _sessionRepo, _classRepo);

    private static ClassSession UpcomingSession(long id, int enrolled, int max) => new()
    {
        Id = id, RoomId = 5, ClassId = 1, EnrolledCount = enrolled, MaxCapacity = max, Status = SessionStatus.Scheduled,
        StartTime = DateTimeOffset.UtcNow.AddDays(2), EndTime = DateTimeOffset.UtcNow.AddDays(2).AddHours(1),
        Class = new Class { Id = 1, Name = "Yoga" },
    };

    [Fact]
    public async Task SportService_CreateAsync_WhenDuplicateCode_ReturnsConflict()
    {
        var sut = new SportService(_sportRepo, _auditLogRepo);
        _sportRepo.GetByCodeAsync("YOGA", Arg.Any<CancellationToken>())
            .Returns(new Sport { Id = 1, Code = "YOGA", Name = "Yoga" });

        var result = await sut.CreateAsync(new CreateSportRequest { Code = "yoga", Name = "Yoga Mới" }, actorId: 1);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task RoomService_UpdateStatusAsync_ChangesStatusAndLogsAudit()
    {
        var sut  = CreateRoomService();
        var room = new Room { Id = 5, Code = "ROOM-1", Name = "Phòng 1", Capacity = 20, Status = RoomStatus.Active };
        _roomRepo.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(room);

        var result = await sut.UpdateStatusAsync(5, new UpdateRoomStatusRequest { Status = RoomStatus.Inactive }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.Status.Should().Be(RoomStatus.Inactive);
        room.Status.Should().Be(RoomStatus.Inactive);
        await _roomRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RoomService_UpdateStatusAsync_WhenRoomHasUpcomingSessions_ReturnsConflict()
    {
        var room = new Room { Id = 5, Code = "ROOM-1", Name = "Phòng 1", Capacity = 20, Status = RoomStatus.Active };
        _roomRepo.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(room);
        _sessionRepo.GetUpcomingScheduledByRoomAsync(5, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<ClassSession> { UpcomingSession(1, 3, 20) });

        var result = await CreateRoomService().UpdateStatusAsync(5, new UpdateRoomStatusRequest { Status = RoomStatus.Maintenance }, actorId: 1);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.RoomHasUpcomingSessions);
        room.Status.Should().Be(RoomStatus.Active);
        await _roomRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RoomService_UpdateAsync_WhenShrinkingBelowEnrolled_ReturnsCapacityExceeded()
    {
        var room = new Room { Id = 5, Code = "ROOM-1", Name = "Phòng 1", Capacity = 20, Status = RoomStatus.Active };
        _roomRepo.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(room);
        _sessionRepo.GetUpcomingScheduledByRoomAsync(5, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<ClassSession> { UpcomingSession(1, 12, 20) });

        var result = await CreateRoomService().UpdateAsync(5, new UpdateRoomRequest { Capacity = 10 }, actorId: 1);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.CapacityExceeded);
        room.Capacity.Should().Be(20);
    }

    [Fact]
    public async Task RoomService_UpdateAsync_WhenShrinking_ClampsUpcomingSessionsAndDefaultClassCapacity()
    {
        var room    = new Room { Id = 5, Code = "ROOM-1", Name = "Phòng 1", Capacity = 20, Status = RoomStatus.Active };
        var session = UpcomingSession(1, 4, 20);
        var cls     = new Class { Id = 1, Name = "Yoga", DefaultRoomId = 5, DefaultCapacity = 18 };
        _roomRepo.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(room);
        _sessionRepo.GetUpcomingScheduledByRoomAsync(5, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(new List<ClassSession> { session });
        _classRepo.GetByDefaultRoomAsync(5, Arg.Any<CancellationToken>()).Returns(new List<Class> { cls });

        var result = await CreateRoomService().UpdateAsync(5, new UpdateRoomRequest { Capacity = 10 }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        room.Capacity.Should().Be(10);
        session.MaxCapacity.Should().Be(10);
        cls.DefaultCapacity.Should().Be(10);
    }
}
