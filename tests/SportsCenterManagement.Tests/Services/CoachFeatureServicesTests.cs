using FluentAssertions;
using NSubstitute;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Implementations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Tests.Services;

/// <summary>Test 3 năng lực mới của Coach: kế hoạch tập luyện, kết quả buổi tập, thông báo.</summary>
public sealed class CoachFeatureServicesTests
{
    private const long CoachId   = 5;
    private const long MemberId  = 7;
    private const long SessionId = 100;

    // ── Kế hoạch tập luyện ──────────────────────────────────────────────────
    private readonly IWorkoutPlanRepository _planRepo = Substitute.For<IWorkoutPlanRepository>();
    private readonly IClassSessionRepository _planSessionRepo = Substitute.For<IClassSessionRepository>();
    private const int ClassId = 7;

    private static List<WorkoutPlanExerciseDto> Ex() => [new WorkoutPlanExerciseDto { ExerciseName = "Squat", Sets = 3, Reps = 12 }];

    private WorkoutPlanService NewPlanService() => new(_planRepo, _planSessionRepo);

    /// <summary>
    /// HLV dạy lớp <paramref name="classId"/>: mọi học viên trong <paramref name="classMemberIds"/> đều có buổi sắp tới,
    /// trừ người nằm trong <paramref name="pastOnlyMemberIds"/> (chỉ đặt các buổi đã qua).
    /// </summary>
    private void CoachTeaches(int classId, long[] classMemberIds, long[]? pastOnlyMemberIds = null, int upcomingSessions = 4)
    {
        var pastOnly = pastOnlyMemberIds ?? [];
        var next = DateTimeOffset.UtcNow.AddDays(2);
        var last = DateTimeOffset.UtcNow.AddDays(-5);
        var all = classMemberIds.Concat(pastOnly).ToArray();
        _planSessionRepo.GetCoachClassesAsync(CoachId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([(classId, "Boxing cơ bản", all.Length, classMemberIds.Length, upcomingSessions, "Boxing", "BEGINNER")]);
        _planSessionRepo.GetCoachClassMemberActivityAsync(CoachId, classId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(classMemberIds.Select(id => (id, (DateTimeOffset?)next, (DateTimeOffset?)null))
                .Concat(pastOnly.Select(id => (id, (DateTimeOffset?)null, (DateTimeOffset?)last)))
                .ToList());
        _planSessionRepo.GetCoachMemberIdsAsync(CoachId, Arg.Any<CancellationToken>())
            .Returns(all);
    }

    private void CoachTeaches(int classId, params long[] classMemberIds) => CoachTeaches(classId, classMemberIds, null);

    [Fact]
    public async Task CreateWorkoutPlan_Valid_ReturnsDraftWithExercises()
    {
        CoachTeaches(ClassId, MemberId);
        var request = new CreateWorkoutPlanRequest
        {
            MemberId = MemberId,
            Title = "Giảm cân 4 tuần",
            Exercises = [new WorkoutPlanExerciseDto { ExerciseName = "Squat", Sets = 3, Reps = 12 }],
        };

        var result = await NewPlanService().CreateAsync(request, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        var plan = result.Data!.Should().ContainSingle().Subject;
        plan.Status.Should().Be(WorkoutPlanStatus.Draft);
        plan.MemberId.Should().Be(MemberId);
        plan.Exercises.Should().ContainSingle(e => e.ExerciseName == "Squat" && e.Sets == 3);
        await _planRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_NoTarget_ReturnsValidationError()
    {
        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest { Title = "Kế hoạch" }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
    }

    [Fact]
    public async Task CreateWorkoutPlan_WholeClass_CreatesOneClassPlan()
    {
        CoachTeaches(ClassId, MemberId, MemberId + 1);

        var result = await NewPlanService().CreateAsync(
            new CreateWorkoutPlanRequest { ClassId = ClassId, Title = "Boxing tuần 1", Exercises = Ex() }, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        var plan = result.Data!.Should().ContainSingle().Subject;
        plan.ClassId.Should().Be(ClassId);
        plan.MemberId.Should().BeNull();
        await _planRepo.Received(1).AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_SeveralMembersOfClass_CreatesOnePlanEach()
    {
        CoachTeaches(ClassId, MemberId, MemberId + 1, MemberId + 2);

        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest
        {
            ClassId = ClassId,
            MemberIds = [MemberId, MemberId + 2, MemberId],
            Title = "Bổ trợ sức bền",
            Exercises = Ex(),
        }, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.Select(p => p.MemberId).Should().BeEquivalentTo(new long?[] { MemberId, MemberId + 2 });
        result.Data!.Should().OnlyContain(p => p.ClassId == ClassId);
        await _planRepo.Received(2).AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
        await _planRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_ClassNotTaughtByCoach_ReturnsForbidden()
    {
        CoachTeaches(ClassId, MemberId);

        var result = await NewPlanService().CreateAsync(
            new CreateWorkoutPlanRequest { ClassId = ClassId + 1, Title = "X", Exercises = Ex() }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _planRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_MemberNotInClass_ReturnsForbidden()
    {
        CoachTeaches(ClassId, MemberId);

        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest
        {
            ClassId = ClassId,
            MemberIds = [MemberId, MemberId + 99],
            Title = "X",
            Exercises = Ex(),
        }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        await _planRepo.DidNotReceive().AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_MemberWithOnlyPastSessions_ReturnsValidationError()
    {
        CoachTeaches(ClassId, [MemberId], pastOnlyMemberIds: [MemberId + 1]);

        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest
        {
            ClassId = ClassId,
            MemberIds = [MemberId, MemberId + 1],
            Title = "X",
            Exercises = Ex(),
        }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _planRepo.DidNotReceive().AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Buổi học lúc 18:00 giờ VN của ngày <paramref name="d"/>.</summary>
    private static DateTimeOffset VnEvening(DateOnly d) => new(d.Year, d.Month, d.Day, 18, 0, 0, TimeSpan.FromHours(7));

    private void MembersBooked(params (long MemberId, DateOnly Date)[] bookings) =>
        _planSessionRepo.GetCoachClassMemberUpcomingStartsAsync(CoachId, ClassId, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(bookings.GroupBy(b => b.MemberId).ToDictionary(
                g => g.Key, g => (IReadOnlyList<DateTimeOffset>)g.Select(b => VnEvening(b.Date)).ToList()));

    [Fact]
    public async Task CreateWorkoutPlan_MemberWithoutBookingInRange_ReturnsValidationError()
    {
        var from = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var to = from.AddDays(14);
        CoachTeaches(ClassId, MemberId, MemberId + 1);
        MembersBooked((MemberId, from.AddDays(3)), (MemberId + 1, to.AddDays(7)));   // người thứ 2 chỉ đặt sau khoảng

        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest
        {
            ClassId = ClassId,
            MemberIds = [MemberId, MemberId + 1],
            Title = "X",
            StartDate = from,
            EndDate = to,
            Exercises = Ex(),
        }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _planRepo.DidNotReceive().AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_MembersBookedInRange_Succeeds()
    {
        var from = DateOnly.FromDateTime(DateTime.Today.AddDays(10));
        var to = from.AddDays(14);
        CoachTeaches(ClassId, MemberId, MemberId + 1);
        MembersBooked((MemberId, from), (MemberId + 1, to), (MemberId + 1, to.AddDays(7)));   // biên khoảng ngày vẫn tính

        var result = await NewPlanService().CreateAsync(new CreateWorkoutPlanRequest
        {
            ClassId = ClassId,
            MemberIds = [MemberId, MemberId + 1],
            Title = "X",
            StartDate = from,
            EndDate = to,
            Exercises = Ex(),
        }, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        await _planRepo.Received(2).AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateWorkoutPlan_ClassWithoutUpcomingSessions_ReturnsValidationError()
    {
        CoachTeaches(ClassId, [], pastOnlyMemberIds: [MemberId], upcomingSessions: 0);

        var result = await NewPlanService().CreateAsync(
            new CreateWorkoutPlanRequest { ClassId = ClassId, Title = "X", Exercises = Ex() }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        await _planRepo.DidNotReceive().AddAsync(Arg.Any<WorkoutPlan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetVisibleToMember_HidesArchivedAndDraft()
    {
        _planRepo.GetByMemberAsync(MemberId, Arg.Any<CancellationToken>()).Returns([
            new WorkoutPlan { Id = 1, CoachId = CoachId, MemberId = MemberId, Title = "A", Status = WorkoutPlanStatus.Active },
            new WorkoutPlan { Id = 2, CoachId = CoachId, MemberId = MemberId, Title = "B", Status = WorkoutPlanStatus.Archived },
            new WorkoutPlan { Id = 3, CoachId = CoachId, MemberId = MemberId, Title = "C", Status = WorkoutPlanStatus.Draft },
            new WorkoutPlan { Id = 4, CoachId = CoachId, MemberId = MemberId, Title = "D", Status = WorkoutPlanStatus.Completed },
        ]);

        var result = await NewPlanService().GetVisibleToMemberAsync(MemberId);

        result.Data!.Select(p => p.PlanId).Should().BeEquivalentTo(new long[] { 1, 4 });
    }

    [Fact]
    public async Task DeleteWorkoutPlan_Archived_Removes()
    {
        var plan = new WorkoutPlan { Id = 1, CoachId = CoachId, Title = "X", Status = WorkoutPlanStatus.Archived };
        _planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>()).Returns(plan);

        var result = await NewPlanService().DeleteAsync(1, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        _planRepo.Received(1).Remove(plan);
        await _planRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(WorkoutPlanStatus.Active)]
    [InlineData(WorkoutPlanStatus.Draft)]
    public async Task DeleteWorkoutPlan_NotArchived_ReturnsValidationError(string status)
    {
        _planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new WorkoutPlan { Id = 1, CoachId = CoachId, Title = "X", Status = status });

        var result = await NewPlanService().DeleteAsync(1, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.ValidationError);
        _planRepo.DidNotReceive().Remove(Arg.Any<WorkoutPlan>());
    }

    [Fact]
    public async Task DeleteWorkoutPlan_OfAnotherCoach_ReturnsForbidden()
    {
        _planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new WorkoutPlan { Id = 1, CoachId = CoachId + 1, Title = "X", Status = WorkoutPlanStatus.Archived });

        var result = await NewPlanService().DeleteAsync(1, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
        _planRepo.DidNotReceive().Remove(Arg.Any<WorkoutPlan>());
    }

    [Fact]
    public async Task GetWorkoutPlan_OfAnotherCoach_ReturnsForbidden()
    {
        _planRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new WorkoutPlan { Id = 1, CoachId = CoachId + 1, Title = "X" });

        var result = await NewPlanService().GetByIdAsync(1, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    // ── Kết quả & đánh giá buổi tập ─────────────────────────────────────────
    private readonly ISessionResultRepository _resultRepo  = Substitute.For<ISessionResultRepository>();
    private readonly IClassSessionRepository _sessionRepo = Substitute.For<IClassSessionRepository>();

    [Fact]
    public async Task RecordSessionResult_CoachOfSession_ReturnsResult()
    {
        var userRepo = Substitute.For<IUserRepository>();
        var sut = new SessionResultService(_resultRepo, _sessionRepo, userRepo);

        _sessionRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new ClassSession { Id = SessionId, CoachId = CoachId, StartTime = DateTimeOffset.UtcNow });
        _resultRepo.GetAsync(SessionId, MemberId, Arg.Any<CancellationToken>()).Returns((SessionResult?)null);
        userRepo.GetByIdAsync(MemberId, Arg.Any<CancellationToken>())
            .Returns(new User { Id = MemberId, FullName = "Nguyễn Thị Lan" });

        var result = await sut.RecordAsync(SessionId,
            new CreateSessionResultRequest { MemberId = MemberId, PerformanceScore = 4, CoachFeedback = "Tốt" }, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.MemberName.Should().Be("Nguyễn Thị Lan");
        result.Data.PerformanceScore.Should().Be(4);
        result.Data.CoachFeedback.Should().Be("Tốt");
        await _resultRepo.Received(1).AddAsync(Arg.Any<SessionResult>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecordSessionResult_CoachOfAnotherSession_ReturnsForbidden()
    {
        var userRepo = Substitute.For<IUserRepository>();
        var sut = new SessionResultService(_resultRepo, _sessionRepo, userRepo);
        _sessionRepo.GetByIdAsync(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(new ClassSession { Id = SessionId, CoachId = CoachId + 1 });

        var result = await sut.RecordAsync(SessionId,
            new CreateSessionResultRequest { MemberId = MemberId }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }

    // ── Thông báo ───────────────────────────────────────────────────────────
    private readonly INotificationRepository _notifRepo = Substitute.For<INotificationRepository>();
    private readonly IUserRepository _userRepo = Substitute.For<IUserRepository>();

    [Fact]
    public async Task SendNotification_Valid_ReturnsUnreadNotification()
    {
        var sut = new NotificationService(_notifRepo, _userRepo, _sessionRepo);
        _userRepo.GetByIdAsync(MemberId, Arg.Any<CancellationToken>())
            .Returns(new User { Id = MemberId, FullName = "Học viên" });

        var result = await sut.SendAsync(
            new CreateNotificationRequest { RecipientUserId = MemberId, Title = "Nhắc lịch", Message = "Mai 7h tập" }, CoachId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.IsRead.Should().BeFalse();
        result.Data.Title.Should().Be("Nhắc lịch");
        await _notifRepo.Received(1).AddAsync(Arg.Any<Notification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendNotification_RecipientNotFound_ReturnsUserNotFound()
    {
        var sut = new NotificationService(_notifRepo, _userRepo, _sessionRepo);
        _userRepo.GetByIdAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await sut.SendAsync(
            new CreateNotificationRequest { RecipientUserId = 999, Title = "X", Message = "Y" }, CoachId);

        result.ErrorCode.Should().Be(ErrorCodes.UserNotFound);
    }

    [Fact]
    public async Task MarkRead_OwnNotification_MarksRead()
    {
        var sut = new NotificationService(_notifRepo, _userRepo, _sessionRepo);
        var notif = new Notification { Id = 10, UserId = MemberId, Title = "T", Message = "M", IsRead = false };
        _notifRepo.GetByIdAsync(10L, Arg.Any<CancellationToken>()).Returns(notif);

        var result = await sut.MarkReadAsync(10, MemberId);

        result.IsSuccess.Should().BeTrue(result.ErrorMessage);
        result.Data!.IsRead.Should().BeTrue();
        result.Data.ReadAt.Should().NotBeNull();
    }

    [Fact]
    public async Task MarkRead_OthersNotification_ReturnsForbidden()
    {
        var sut = new NotificationService(_notifRepo, _userRepo, _sessionRepo);
        _notifRepo.GetByIdAsync(10L, Arg.Any<CancellationToken>())
            .Returns(new Notification { Id = 10, UserId = MemberId, Title = "T", Message = "M" });

        var result = await sut.MarkReadAsync(10, MemberId + 1);

        result.ErrorCode.Should().Be(ErrorCodes.Forbidden);
    }
}
