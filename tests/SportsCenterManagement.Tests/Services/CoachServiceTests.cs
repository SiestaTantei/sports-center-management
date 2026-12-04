using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Bookings.Responses;
using SportsCenterManagement.Application.DTOs.Users.Responses;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

/// <summary>Test năng lực Huấn luyện viên: roster buổi học + hồ sơ/mục tiêu tập luyện học viên.</summary>
public sealed class CoachServiceTests
{
    private const long CoachId   = 5;
    private const long MemberId  = 7;
    private const long OtherId   = 8;
    private const long SessionId = 100;
    private const long OtherSessionId = 200;

    private readonly IClassSessionRepository _sessionRepo = Substitute.For<IClassSessionRepository>();
    private readonly IUserRepository         _userRepo    = Substitute.For<IUserRepository>();
    private readonly CoachService            _sut;

    public CoachServiceTests()
    {
        _sut = new CoachService(_sessionRepo, _userRepo);
    }

    private static ClassSession SessionWithBooking(long sessionId, long coachId, params ClassBooking[] bookings) => new()
    {
        Id           = sessionId,
        CoachId      = coachId,
        Class        = new Class { Id = 1, Code = "YOGA", Name = "Yoga Sáng" },
        StartTime    = DateTimeOffset.UtcNow.AddDays(1),
        EndTime      = DateTimeOffset.UtcNow.AddDays(1).AddHours(1),
        MaxCapacity  = 20,
        EnrolledCount = bookings.Length,
        Bookings     = bookings.ToList(),
    };

    private static User Member(long id, string fullName) => new()
    {
        Id        = id,
        FullName  = fullName,
        Role      = new Role { Id = 4, Code = RoleCodes.Member, Name = RoleCodes.Member },
        MemberProfile = new MemberProfile
        {
            MemberCode   = $"MEM{id}",
            FitnessGoal  = "WEIGHT_LOSS",
            ExperienceLevel = "BEGINNER",
        },
    };

    [Fact]
    public async Task GetSessionRoster_CoachOfSession_ReturnsMembers()
    {
        var session = SessionWithBooking(SessionId, CoachId,
            new ClassBooking { Id = 1, SessionId = SessionId, MemberId = MemberId, Status = BookingStatus.Booked },
            new ClassBooking { Id = 2, SessionId = SessionId, MemberId = OtherId, Status = BookingStatus.Booked },
            new ClassBooking { Id = 3, SessionId = SessionId, MemberId = MemberId, Status = BookingStatus.Cancelled });

        _sessionRepo.GetByIdWithBookingsAsync(SessionId, Arg.Any<CancellationToken>()).Returns(session);
        _userRepo.GetByIdAsync(MemberId, Arg.Any<CancellationToken>()).Returns(Member(MemberId, "Nguyễn Thị Lan"));
        _userRepo.GetByIdAsync(OtherId, Arg.Any<CancellationToken>()).Returns(Member(OtherId, "Trần Văn Nam"));

        var result = await _sut.GetSessionRosterAsync(SessionId, CoachId, RoleCodes.Coach);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.SessionId.Should().Be(SessionId);
        result.Data.ClassName.Should().Be("Yoga Sáng");
        result.Data.Members.Should().HaveCount(2); // loại bỏ booking đã huỷ
        result.Data.Members.Should().Contain(m => m.MemberId == MemberId && m.MemberName == "Nguyễn Thị Lan" && m.Status == BookingStatus.Booked);
        result.Data.Members.Should().Contain(m => m.MemberId == OtherId && m.MemberName == "Trần Văn Nam");
    }

    [Fact]
    public async Task GetSessionRoster_CoachOfAnotherSession_ReturnsForbidden()
    {
        var session = SessionWithBooking(OtherSessionId, CoachId + 99,
            new ClassBooking { Id = 1, SessionId = OtherSessionId, MemberId = MemberId, Status = BookingStatus.Booked });

        _sessionRepo.GetByIdWithBookingsAsync(OtherSessionId, Arg.Any<CancellationToken>()).Returns(session);

        var result = await _sut.GetSessionRosterAsync(OtherSessionId, CoachId, RoleCodes.Coach);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    [Fact]
    public async Task GetMemberProfileForCoach_MemberInCoachClass_ReturnsProfile()
    {
        _sessionRepo.HasMemberInCoachSessionsAsync(CoachId, MemberId, Arg.Any<CancellationToken>()).Returns(true);
        _userRepo.GetByIdWithProfileAsync(MemberId, Arg.Any<CancellationToken>()).Returns(Member(MemberId, "Nguyễn Thị Lan"));

        var result = await _sut.GetMemberProfileForCoachAsync(MemberId, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.UserId.Should().Be(MemberId);
        result.Data.FullName.Should().Be("Nguyễn Thị Lan");
        result.Data.MemberProfile!.FitnessGoal.Should().Be("WEIGHT_LOSS");
        result.Data.MemberProfile.ExperienceLevel.Should().Be("BEGINNER");
    }

    [Fact]
    public async Task GetMemberProfileForCoach_MemberNotInCoachClass_ReturnsForbidden()
    {
        _sessionRepo.HasMemberInCoachSessionsAsync(CoachId, OtherId, Arg.Any<CancellationToken>()).Returns(false);

        var result = await _sut.GetMemberProfileForCoachAsync(OtherId, CoachId);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }
}
