using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Users.Requests;
using SportsCenterManagement.Application.Mappers;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class UserServiceTests
{
    private readonly IUserRepository     _userRepo     = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher     _hasher       = Substitute.For<IPasswordHasher>();
    private readonly IAuditLogRepository _auditLogRepo = Substitute.For<IAuditLogRepository>();
    private readonly IClassSessionRepository _sessionRepo = Substitute.For<IClassSessionRepository>();
    private readonly IClassRepository    _classRepo    = Substitute.For<IClassRepository>();
    private UserService Sut => new(_userRepo, _hasher, _auditLogRepo, _sessionRepo, _classRepo);

    private static User NewUser(long id, short roleId, string roleCode, string status = UserStatus.Active) => new()
    {
        Id = id, RoleId = roleId, Role = new Role { Id = roleId, Code = roleCode },
        FullName = "Người dùng " + id, Phone = "090000000" + id, PasswordHash = "x", Status = status,
    };

    // ── CreateAsync: phân quyền theo role người tạo ───────────────────────────

    [Theory]
    [InlineData(RoleCodes.Coach)]
    [InlineData(RoleCodes.Receptionist)]
    [InlineData(RoleCodes.CenterManager)]
    public async Task CreateAsync_ReceptionistCreatingStaff_ReturnsForbidden(string targetRole)
    {
        var request = new CreateUserRequest { RoleCode = targetRole, Phone = "0901", Password = "123456", FullName = "Nhân sự" };

        var result = await Sut.CreateAsync(request, createdBy: 2, actorRoleCode: RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _userRepo.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateAsync_ManagerCreatingCoach_CreatesCoachProfile()
    {
        User? added = null;
        await _userRepo.AddAsync(Arg.Do<User>(u => { added = u; u.Id = 9; }), Arg.Any<CancellationToken>());
        _userRepo.GetByIdWithProfileAsync(9, Arg.Any<CancellationToken>()).Returns(_ => added);

        var request = new CreateUserRequest { RoleCode = RoleCodes.Coach, Phone = "0901", Password = "123456", FullName = "HLV A" };
        var result  = await Sut.CreateAsync(request, createdBy: 1, actorRoleCode: RoleCodes.CenterManager);

        result.IsSuccess.Should().BeTrue();
        added!.RoleId.Should().Be(3);
        added.CoachProfile.Should().NotBeNull();
    }

    // ── UpdateAsync: lễ tân không sửa tài khoản nhân sự ──────────────────────

    [Fact]
    public async Task UpdateAsync_ReceptionistEditingCoach_ReturnsForbidden()
    {
        _userRepo.GetByIdWithProfileAsync(5, Arg.Any<CancellationToken>()).Returns(NewUser(5, 3, RoleCodes.Coach));

        var result = await Sut.UpdateAsync(5, new UpdateUserRequest { FullName = "Đổi tên" }, RoleCodes.Receptionist);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    // ── UpdateStatusAsync ────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateStatusAsync_ReactivatesInactiveUser_AndLogsAudit()
    {
        var user = NewUser(7, 4, RoleCodes.Member, UserStatus.Inactive);
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(user);

        var result = await Sut.UpdateStatusAsync(7, new UpdateUserStatusRequest { Status = UserStatus.Active }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        user.Status.Should().Be(UserStatus.Active);
        await _userRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _auditLogRepo.Received(1).LogAsync(1, "UPDATE_USER_STATUS", "User", "7",
            Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateStatusAsync_SameStatus_ReturnsConflict()
    {
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(NewUser(7, 4, RoleCodes.Member));

        var result = await Sut.UpdateStatusAsync(7, new UpdateUserStatusRequest { Status = UserStatus.Active }, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.Conflict);
    }

    [Fact]
    public async Task UpdateStatusAsync_OnSelf_ReturnsForbidden()
    {
        var result = await Sut.UpdateStatusAsync(1, new UpdateUserStatusRequest { Status = UserStatus.Inactive }, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _userRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── UpdateCoachProfileAsync ──────────────────────────────────────────────

    [Fact]
    public async Task UpdateCoachProfileAsync_NotACoach_ReturnsRoleMismatch()
    {
        _userRepo.GetByIdWithProfileAsync(7, Arg.Any<CancellationToken>()).Returns(NewUser(7, 4, RoleCodes.Member));

        var result = await Sut.UpdateCoachProfileAsync(7, new UpdateCoachProfileRequest { ExperienceYears = 3 }, actorId: 1);

        result.ErrorCode.Should().Be(ErrorCodes.UserRoleMismatch);
    }

    [Fact]
    public async Task UpdateCoachProfileAsync_SerializesSpecialties_AndCreatesMissingProfile()
    {
        var coach = NewUser(5, 3, RoleCodes.Coach);   // chưa có CoachProfile
        _userRepo.GetByIdWithProfileAsync(5, Arg.Any<CancellationToken>()).Returns(coach);

        var result = await Sut.UpdateCoachProfileAsync(5, new UpdateCoachProfileRequest
        {
            Bio = "  HLV yoga  ", Specialties = ["Yoga", " yoga ", "", "Pilates"], ExperienceYears = 4,
        }, actorId: 1);

        result.IsSuccess.Should().BeTrue();
        coach.CoachProfile!.Specialties.Should().Be("[\"Yoga\",\"Pilates\"]");
        coach.CoachProfile.Bio.Should().Be("HLV yoga");
        coach.CoachProfile.ExperienceYears.Should().Be(4);
    }

    // ── Mapper: danh sách ẩn thông tin nhạy cảm ──────────────────────────────

    [Fact]
    public void ToListItemResponse_HidesMedicalNotesAndEmergencyContact()
    {
        var user = NewUser(7, 4, RoleCodes.Member);
        user.MemberProfile = new MemberProfile
        {
            MemberCode = "MEM1", FitnessGoal = "WEIGHT_LOSS", ExperienceLevel = "BEGINNER",
            MedicalNotes = "Hen suyễn", EmergencyContact = "0909",
        };

        var list   = UserMapper.ToListItemResponse(user);
        var detail = UserMapper.ToResponse(user);

        list.MemberProfile!.MemberCode.Should().Be("MEM1");
        list.MemberProfile.MedicalNotes.Should().BeNull();
        list.MemberProfile.EmergencyContact.Should().BeNull();
        detail.MemberProfile!.MedicalNotes.Should().Be("Hen suyễn");
    }
}
