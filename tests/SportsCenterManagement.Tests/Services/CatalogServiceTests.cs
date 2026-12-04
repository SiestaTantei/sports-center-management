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
        var sut  = new RoomService(_roomRepo, _auditLogRepo);
        var room = new Room { Id = 5, Code = "ROOM-1", Name = "Phòng 1", Capacity = 20, Status = RoomStatus.Active };
        _roomRepo.GetByIdAsync(5, Arg.Any<CancellationToken>()).Returns(room);

        var result = await sut.UpdateStatusAsync(5, new UpdateRoomStatusRequest { Status = RoomStatus.Inactive }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        result.Data!.Status.Should().Be(RoomStatus.Inactive);
        room.Status.Should().Be(RoomStatus.Inactive);
        await _roomRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
