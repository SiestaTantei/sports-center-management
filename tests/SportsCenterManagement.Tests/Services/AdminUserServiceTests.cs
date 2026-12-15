using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.AdminUsers;
using SportsCenterManagement.Application.DTOs.Auth.Requests;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

public sealed class AdminUserServiceTests
{
    private readonly IUnitOfWork         _uow      = Substitute.For<IUnitOfWork>();
    private readonly IUserRepository     _userRepo = Substitute.For<IUserRepository>();
    private readonly IPasswordHasher     _hasher   = Substitute.For<IPasswordHasher>();
    private readonly IAuditLogRepository _audit    = Substitute.For<IAuditLogRepository>();
    private readonly IUnitOfWorkTransaction _tx    = Substitute.For<IUnitOfWorkTransaction>();

    public AdminUserServiceTests()
    {
        _uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(_tx);
        _hasher.Hash(Arg.Any<string>()).Returns(ci => $"HASHED::{ci.Arg<string>()}");
        _hasher.Verify(Arg.Any<string>(), Arg.Any<string>())
               .Returns(ci => ci.ArgAt<string>(1) == $"HASHED::{ci.ArgAt<string>(0)}");
    }

    private AdminUserService CreateSut() => new(_uow, _userRepo, _hasher, _audit);

    // ─────────────────────────────────────────────────────────────────────────
    // 1. Luồng kế thừa quyền đệ quy:
    //    Admin A -> tạo Admin B -> Admin B đăng nhập -> Admin B tạo Admin C & Coach D
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task RecursiveAdminFlow_AdminA_Creates_AdminB_Who_Logins_And_Creates_AdminC_And_CoachD()
    {
        // Kho lưu trữ giả lập DB trong bộ nhớ để kiểm tra xuyên suốt chuỗi kế thừa + AuthService.LoginAsync
        var roles = new Dictionary<string, Role>
        {
            [RoleCodes.Admin]         = new() { Id = 5, Code = RoleCodes.Admin,         Name = "Quản trị viên hệ thống" },
            [RoleCodes.CenterManager] = new() { Id = 1, Code = RoleCodes.CenterManager, Name = "Quản lý trung tâm" },
            [RoleCodes.Coach]         = new() { Id = 3, Code = RoleCodes.Coach,         Name = "Huấn luyện viên" },
        };

        var store = new Dictionary<long, User>();
        long nextId = 1;

        // Seed Super Admin A (gốc: CreatedBy = null)
        var adminA = new User
        {
            Id           = nextId++,
            RoleId       = 5,
            Role         = roles[RoleCodes.Admin],
            FullName     = "Super Admin A",
            Email        = "admin.a@nexussport.vn",
            Phone        = "0900000001",
            PasswordHash = "HASHED::AdminA@123",
            Status       = UserStatus.Active,
            CreatedBy    = null,
        };
        store[adminA.Id] = adminA;

        _userRepo.GetRoleByCodeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => roles.GetValueOrDefault(ci.Arg<string>()));
        _userRepo.ExistsByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.Values.Any(u => string.Equals(u.Email, ci.Arg<string>(), StringComparison.OrdinalIgnoreCase)));
        _userRepo.ExistsByPhoneAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.Values.Any(u => u.Phone == ci.Arg<string>()));

        await _userRepo.AddAsync(Arg.Do<User>(u =>
        {
            u.Id   = nextId++;
            u.Role = roles.Values.First(r => r.Id == u.RoleId);
            if (u.CreatedBy.HasValue && store.TryGetValue(u.CreatedBy.Value, out var creator))
                u.CreatedByUser = creator;
            store[u.Id] = u;
        }), Arg.Any<CancellationToken>());

        _userRepo.GetInternalByIdWithLineageAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.GetValueOrDefault(ci.Arg<long>()));
        _userRepo.GetByEmailAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.Values.FirstOrDefault(u => string.Equals(u.Email, ci.Arg<string>(), StringComparison.OrdinalIgnoreCase)));
        _userRepo.GetByIdWithProfileAsync(Arg.Any<long>(), Arg.Any<CancellationToken>())
            .Returns(ci => store.GetValueOrDefault(ci.Arg<long>()));

        var jwt = Substitute.For<IJwtService>();
        jwt.GenerateAccessToken(Arg.Any<User>()).Returns(ci => ($"JWT_FOR_{ci.Arg<User>().Role.Code}_{ci.Arg<User>().Id}", DateTime.UtcNow.AddHours(1)));
        jwt.GenerateRefreshToken(Arg.Any<long>(), Arg.Any<string?>()).Returns("REFRESH_TOKEN");

        var authService = new AuthService(_userRepo, jwt, _hasher, Substitute.For<IGoogleAuthService>());
        var sut         = CreateSut();

        // BƯỚC 1: Admin A tạo Admin B
        var createB = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Admin B",
            Email    = "admin.b@nexussport.vn",
            Phone    = "0900000002",
            Password = "AdminB@123",
            Role     = "ADMIN",
        }, actorId: adminA.Id, actorRoleCode: adminA.Role.Code);

        createB.IsSuccess.Should().BeTrue();
        createB.Data!.RoleCode.Should().Be(RoleCodes.Admin);
        createB.Data.CreatedBy.Should().Be(adminA.Id);
        createB.Data.CreatedByName.Should().Be("Super Admin A");

        // BƯỚC 2: Đăng nhập bằng tài khoản Admin B vừa tạo
        var loginB = await authService.LoginAsync(new LoginRequest
        {
            Email    = "admin.b@nexussport.vn",
            Password = "AdminB@123",
        });

        loginB.IsSuccess.Should().BeTrue();
        loginB.Data!.User.RoleCode.Should().Be(RoleCodes.Admin);
        loginB.Data.AccessToken.Should().Contain("ADMIN");

        // BƯỚC 3: Dùng quyền từ phiên đăng nhập của Admin B để tạo tiếp Admin C
        var createC = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Admin C",
            Email    = "admin.c@nexussport.vn",
            Phone    = "0900000003",
            Password = "AdminC@123",
            Role     = "ADMIN",
        }, actorId: loginB.Data.User.UserId, actorRoleCode: loginB.Data.User.RoleCode);

        createC.IsSuccess.Should().BeTrue();
        createC.Data!.RoleCode.Should().Be(RoleCodes.Admin);
        createC.Data.CreatedBy.Should().Be(createB.Data.UserId);
        createC.Data.CreatedByName.Should().Be("Admin B");

        // BƯỚC 4: Admin B tạo Coach D kèm hồ sơ chuyên môn 1-1 trong cùng 1 transaction
        var createCoachD = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Coach D",
            Email    = "coach.d@nexussport.vn",
            Phone    = "0900000004",
            Password = "CoachD@123",
            Role     = "COACH",
            CoachProfile = new CreateInternalCoachProfileDto
            {
                Specialties     = ["Yoga", "Pilates", "yoga"],
                ExperienceYears = 6,
                Certifications  = "RYT-500",
                Bio             = "Chuyên gia phục hồi cột sống",
            },
        }, actorId: loginB.Data.User.UserId, actorRoleCode: loginB.Data.User.RoleCode);

        createCoachD.IsSuccess.Should().BeTrue();
        createCoachD.Data!.RoleCode.Should().Be(RoleCodes.Coach);
        createCoachD.Data.CreatedBy.Should().Be(createB.Data.UserId);
        createCoachD.Data.CoachProfile.Should().NotBeNull();
        createCoachD.Data.CoachProfile!.ExperienceYears.Should().Be(6);
        createCoachD.Data.CoachProfile.Specialties.Should().Be("[\"Yoga\",\"Pilates\"]");
        await _tx.Received(3).CommitAsync(Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 2. Chặn các Role không quản trị (Receptionist, Coach, Member) -> 403 Forbidden
    // ─────────────────────────────────────────────────────────────────────────
    [Theory]
    [InlineData(RoleCodes.Receptionist)]
    [InlineData(RoleCodes.Coach)]
    [InlineData(RoleCodes.Member)]
    public async Task CreateInternalUserAsync_WhenCallerIsNotAdmin_ReturnsForbidden(string nonAdminRole)
    {
        var sut = CreateSut();
        var result = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Kẻ giả mạo",
            Email    = "hacker@nexussport.vn",
            Phone    = "0909999999",
            Password = "Password@123",
            Role     = "ADMIN",
        }, actorId: 10, actorRoleCode: nonAdminRole);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _userRepo.DidNotReceive().AddAsync(Arg.Any<User>(), Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 3. Không cho phép tạo tài khoản MEMBER qua API nội bộ
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CreateInternalUserAsync_WhenTargetRoleIsMember_ReturnsValidationError()
    {
        var sut = CreateSut();
        var result = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Hội viên",
            Email    = "member@nexussport.vn",
            Phone    = "0901112223",
            Password = "Password@123",
            Role     = "MEMBER",
        }, actorId: 1, actorRoleCode: RoleCodes.Admin);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 4. Kiểm tra chống trùng Email & SĐT
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task CreateInternalUserAsync_WhenEmailAlreadyExists_ReturnsEmailTaken()
    {
        _userRepo.ExistsByEmailAsync("dup@nexussport.vn", Arg.Any<CancellationToken>()).Returns(true);
        var sut = CreateSut();

        var result = await sut.CreateInternalUserAsync(new CreateInternalUserRequest
        {
            FullName = "Trùng Email",
            Email    = "DUP@nexussport.vn",
            Phone    = "0908887776",
            Password = "Password@123",
            Role     = "MANAGER",
        }, actorId: 1, actorRoleCode: RoleCodes.Admin);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.EmailTaken);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 5. Chặn tuyệt đối Admin tự khoá / tự vô hiệu hoá chính mình
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task UpdateInternalUserStatusAsync_WhenLockingSelf_ReturnsForbidden()
    {
        var sut = CreateSut();
        var result = await sut.UpdateInternalUserStatusAsync(
            targetUserId: 5,
            new UpdateInternalUserStatusRequest { Status = UserStatus.Locked, Reason = "Tự khoá nhầm" },
            actorId: 5,
            actorRoleCode: RoleCodes.Admin);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ─────────────────────────────────────────────────────────────────────────
    // 6. Quản lý trung tâm đảm nhận chức năng quản trị tài khoản nội bộ
    // ─────────────────────────────────────────────────────────────────────────
    [Fact]
    public async Task GetInternalUsersPagedAsync_WhenCallerIsCenterManager_Succeeds()
    {
        _userRepo.GetInternalUsersPagedAsync(
                Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<string?>(), Arg.Any<long?>(),
                Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns((Array.Empty<User>(), 0));

        var sut = CreateSut();
        var result = await sut.GetInternalUsersPagedAsync(new InternalUserFilterQuery(), RoleCodes.CenterManager);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateInternalUserStatusAsync_WhenManagerLocksSelf_ReturnsForbidden()
    {
        var sut = CreateSut();
        var result = await sut.UpdateInternalUserStatusAsync(
            targetUserId: 1,
            new UpdateInternalUserStatusRequest { Status = UserStatus.Locked },
            actorId: 1,
            actorRoleCode: RoleCodes.CenterManager);

        result.IsSuccess.Should().BeFalse();
        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }
}
