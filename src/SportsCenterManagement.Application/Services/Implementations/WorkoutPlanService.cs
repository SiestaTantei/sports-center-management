using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>Quản lý kế hoạch tập luyện của Huấn luyện viên.</summary>
public sealed class WorkoutPlanService(
    IWorkoutPlanRepository planRepo,
    IClassSessionRepository sessionRepo) : IWorkoutPlanService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private static List<WorkoutPlanExerciseDto> ParseExercises(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<WorkoutPlanExerciseDto>>(json, JsonOpts) ?? [];
        }
        catch { return []; }
    }

    /// <summary>Kiểm tra khoảng ngày và danh sách bài tập; trả về thông báo lỗi hoặc null nếu hợp lệ.</summary>
    private static string? ValidatePlanContent(DateOnly? start, DateOnly? end, IReadOnlyList<WorkoutPlanExerciseDto>? exercises)
    {
        if (start is { } s && end is { } e && e < s)
            return "Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.";
        if (exercises is null || exercises.Count == 0)
            return "Kế hoạch cần có ít nhất một bài tập.";
        if (exercises.Any(x => string.IsNullOrWhiteSpace(x.ExerciseName)))
            return "Tên bài tập không được để trống.";
        if (exercises.Any(x => x.Sets < 0 || x.Reps < 0 || x.DurationMinutes < 0))
            return "Số hiệp, số lần và số phút không được âm.";
        return null;
    }

    private static string SerializeExercises(List<WorkoutPlanExerciseDto>? items) =>
        JsonSerializer.Serialize(items ?? [], JsonOpts);

    private static WorkoutPlanResponse ToResponse(WorkoutPlan p) => new()
    {
        PlanId = p.Id,
        CoachId = p.CoachId,
        MemberId = p.MemberId,
        ClassId = p.ClassId,
        Title = p.Title,
        Description = p.Description,
        Exercises = ParseExercises(p.Exercises),
        StartDate = p.StartDate,
        EndDate = p.EndDate,
        Status = p.Status,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt,
    };

    public async Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> CreateAsync(
        CreateWorkoutPlanRequest request, long coachId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(ErrorCodes.ValidationError, "Tiêu đề kế hoạch không được để trống.");

        var memberIds = (request.MemberIds ?? [])
            .Concat(request.MemberId is { } single ? [single] : [])
            .Distinct()
            .ToList();
        if (memberIds.Count == 0 && request.ClassId is null)
            return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                ErrorCodes.ValidationError, "Cần chọn học viên hoặc lớp cho kế hoạch.");

        var status = string.IsNullOrWhiteSpace(request.Status)
            ? WorkoutPlanStatus.Draft
            : request.Status.Trim().ToUpperInvariant();
        if (status is not WorkoutPlanStatus.Draft and not WorkoutPlanStatus.Active and
            not WorkoutPlanStatus.Completed and not WorkoutPlanStatus.Archived)
            return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(ErrorCodes.ValidationError, "Trạng thái kế hoạch không hợp lệ.");

        if (ValidatePlanContent(request.StartDate, request.EndDate, request.Exercises) is { } contentError)
            return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(ErrorCodes.ValidationError, contentError);

        // HLV chỉ được giao kế hoạch cho lớp mình dạy và học viên trong lớp/buổi mình dạy.
        // Kế hoạch theo lớp gắn vào các buổi sắp tới, nên lớp phải còn buổi sắp tới và học viên
        // phải có đặt ít nhất một buổi sắp tới (người chỉ học các buổi đã qua không được giao).
        var nowUtc = DateTimeOffset.UtcNow;
        if (request.ClassId is { } classId)
        {
            var myClass = (await sessionRepo.GetCoachClassesAsync(coachId, nowUtc, ct))
                .FirstOrDefault(c => c.ClassId == classId);
            if (myClass.ClassId != classId)
                return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                    ErrorCodes.Forbidden, "Bạn không phụ trách lớp này.");
            if (myClass.UpcomingSessionCount == 0)
                return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                    ErrorCodes.ValidationError,
                    "Lớp chưa có buổi học nào sắp tới. Hãy nhờ quản lý xếp lịch trước khi tạo kế hoạch.");

            if (memberIds.Count > 0)
            {
                var activity = await sessionRepo.GetCoachClassMemberActivityAsync(coachId, classId, nowUtc, ct);
                var inClass = activity.Select(a => a.MemberId).ToHashSet();
                var upcoming = activity.Where(a => a.NextSessionAt is not null).Select(a => a.MemberId).ToHashSet();
                if (memberIds.Any(id => !inClass.Contains(id)))
                    return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                        ErrorCodes.Forbidden, "Có học viên không thuộc lớp đã chọn.");
                if (memberIds.Any(id => !upcoming.Contains(id)))
                    return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                        ErrorCodes.ValidationError,
                        "Có học viên không còn buổi sắp tới nào trong lớp này (chỉ đặt các buổi đã qua).");

                // Học viên phải đặt ít nhất một buổi nằm trong khoảng ngày áp dụng (theo ngày giờ VN),
                // nếu không kế hoạch sẽ gắn vào những buổi họ không đi. Việc đặt chỗ đã bắt buộc gói tập còn hiệu lực
                // và còn lượt vào đúng ngày học, nên điều kiện này cũng bảo đảm gói tập phủ khoảng ngày đó.
                if (request.StartDate is { } from && request.EndDate is { } to)
                {
                    var starts = await sessionRepo.GetCoachClassMemberUpcomingStartsAsync(coachId, classId, nowUtc, ct);
                    bool BookedInRange(long id) => starts.TryGetValue(id, out var xs) && xs.Any(t =>
                    {
                        var d = DateOnly.FromDateTime(t.ToOffset(VietnamClock.Offset).DateTime);
                        return d >= from && d <= to;
                    });
                    var outside = memberIds.Where(id => !BookedInRange(id)).ToList();
                    if (outside.Count > 0)
                        return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                            ErrorCodes.ValidationError,
                            $"{outside.Count} học viên chưa đặt buổi nào của lớp trong khoảng {from:dd/MM/yyyy} – {to:dd/MM/yyyy}. Hãy thu hẹp khoảng ngày hoặc bỏ chọn học viên đó.");
                }
            }
        }
        else if (memberIds.Count > 0)
        {
            var allowed = await sessionRepo.GetCoachMemberIdsAsync(coachId, ct);
            if (memberIds.Any(id => !allowed.Contains(id)))
                return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                    ErrorCodes.Forbidden, "Có học viên không thuộc lớp bạn phụ trách.");
        }

        // Không tạo kế hoạch trùng: cùng lớp + cùng học viên (hoặc cả lớp) đã có kế hoạch ACTIVE chồng khoảng ngày.
        if (status == WorkoutPlanStatus.Active && request.ClassId is { } dupClassId)
        {
            var overlapping = await planRepo.GetActiveOverlappingAsync(
                dupClassId, memberIds, request.StartDate, request.EndDate, ct);
            if (overlapping.Count > 0)
            {
                var first = overlapping[0];
                return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Failure(
                    ErrorCodes.Conflict,
                    memberIds.Count == 0
                        ? $"Lớp đã có kế hoạch chung đang áp dụng trong khoảng ngày này (\"{first.Title}\"). Hãy sửa kế hoạch đó hoặc lưu trữ nó trước."
                        : $"{overlapping.Select(p => p.MemberId).Distinct().Count()} học viên đã có kế hoạch đang áp dụng ở lớp này trong khoảng ngày trùng (VD \"{first.Title}\"). Hãy sửa kế hoạch cũ hoặc lưu trữ nó trước.");
            }
        }

        var now = nowUtc;
        var exercisesJson = SerializeExercises(request.Exercises);
        WorkoutPlan NewPlan(long? memberId) => new()
        {
            CoachId = coachId,
            MemberId = memberId,
            ClassId = request.ClassId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Exercises = exercisesJson,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
        };

        var plans = memberIds.Count == 0
            ? [NewPlan(null)]
            : memberIds.Select(id => NewPlan(id)).ToList();
        foreach (var plan in plans) await planRepo.AddAsync(plan, ct);
        await planRepo.SaveChangesAsync(ct);
        return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Success(plans.Select(ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetMineAsync(
        long coachId, CancellationToken ct = default)
    {
        var plans = await planRepo.GetByCoachAsync(coachId, ct);
        return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Success(plans.Select(ToResponse).ToList());
    }

    public async Task<ServiceResult<WorkoutPlanResponse>> GetByIdAsync(long planId, long coachId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return ServiceResult<WorkoutPlanResponse>.Failure("WORKOUT_PLAN_NOT_FOUND", "Không tìm thấy kế hoạch tập.");
        if (plan.CoachId != coachId)
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.Forbidden, "Bạn không có quyền xem kế hoạch này.");
        return ServiceResult<WorkoutPlanResponse>.Success(ToResponse(plan));
    }

    public async Task<ServiceResult<WorkoutPlanResponse>> UpdateAsync(
        long planId, UpdateWorkoutPlanRequest request, long coachId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return ServiceResult<WorkoutPlanResponse>.Failure("WORKOUT_PLAN_NOT_FOUND", "Không tìm thấy kế hoạch tập.");
        if (plan.CoachId != coachId)
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.Forbidden, "Bạn không có quyền cập nhật kế hoạch này.");

        var wasActive = plan.Status == WorkoutPlanStatus.Active;
        if (!string.IsNullOrWhiteSpace(request.Title)) plan.Title = request.Title.Trim();
        if (request.Description is not null) plan.Description = request.Description.Trim();
        if (!string.IsNullOrWhiteSpace(request.Status))
        {
            var status = request.Status.Trim().ToUpperInvariant();
            if (status is not WorkoutPlanStatus.Draft and not WorkoutPlanStatus.Active and
                not WorkoutPlanStatus.Completed and not WorkoutPlanStatus.Archived)
            {
                return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.ValidationError, "Trạng thái kế hoạch không hợp lệ.");
            }
            plan.Status = status;
        }
        var newStart = request.StartDate ?? plan.StartDate;
        var newEnd = request.EndDate ?? plan.EndDate;
        // Chỉ kiểm tra phần được gửi lên, để vẫn lưu trữ/đổi trạng thái được kế hoạch cũ có dữ liệu chưa chuẩn.
        if ((request.StartDate.HasValue || request.EndDate.HasValue) && newStart is { } ns && newEnd is { } ne && ne < ns)
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.ValidationError, "Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.");
        if (request.Exercises is not null && ValidatePlanContent(null, null, request.Exercises) is { } contentError)
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.ValidationError, contentError);

        // Kích hoạt lại / dời ngày kế hoạch đang áp dụng: không được chồng lên kế hoạch ACTIVE khác của cùng đối tượng.
        var datesChanged = request.StartDate.HasValue || request.EndDate.HasValue;
        if (plan.Status == WorkoutPlanStatus.Active && plan.ClassId is { } classId && (!wasActive || datesChanged))
        {
            var others = (await planRepo.GetActiveOverlappingAsync(
                    classId, plan.MemberId is { } mid ? [mid] : [], newStart, newEnd, ct))
                .Where(p => p.Id != plan.Id)
                .ToList();
            if (others.Count > 0)
                return ServiceResult<WorkoutPlanResponse>.Failure(
                    ErrorCodes.Conflict,
                    $"Đã có kế hoạch đang áp dụng cho {(plan.MemberId is null ? "cả lớp" : "học viên này")} trong khoảng ngày trùng (\"{others[0].Title}\"). Hãy lưu trữ kế hoạch đó trước.");
        }

        plan.StartDate = newStart;
        plan.EndDate = newEnd;
        if (request.Exercises is not null) plan.Exercises = SerializeExercises(request.Exercises);

        plan.UpdatedAt = DateTimeOffset.UtcNow;
        planRepo.Update(plan);
        await planRepo.SaveChangesAsync(ct);
        return ServiceResult<WorkoutPlanResponse>.Success(ToResponse(plan));
    }

    public async Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetByMemberAsync(
        long memberId, CancellationToken ct = default)
    {
        var plans = await planRepo.GetByMemberAsync(memberId, ct);
        return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Success(plans.Select(ToResponse).ToList());
    }

    public async Task<ServiceResult<IReadOnlyList<WorkoutPlanResponse>>> GetVisibleToMemberAsync(
        long memberId, CancellationToken ct = default)
    {
        // Gồm cả giáo án chung của các lớp học viên đang tham gia (MemberId = null).
        var classIds = await sessionRepo.GetClassIdsForMemberAsync(memberId, ct);
        var plans = await planRepo.GetForMemberIncludingClassesAsync(memberId, classIds, ct);
        return ServiceResult<IReadOnlyList<WorkoutPlanResponse>>.Success(plans
            .Where(p => p.Status is not WorkoutPlanStatus.Archived and not WorkoutPlanStatus.Draft)
            .Select(ToResponse)
            .ToList());
    }

    public async Task<ServiceResult> DeleteAsync(long planId, long coachId, CancellationToken ct = default)
    {
        var plan = await planRepo.GetByIdAsync(planId, ct);
        if (plan is null)
            return ServiceResult.Failure("WORKOUT_PLAN_NOT_FOUND", "Không tìm thấy kế hoạch tập.");
        if (plan.CoachId != coachId)
            return ServiceResult.Failure(ErrorCodes.Forbidden, "Bạn không có quyền xoá kế hoạch này.");
        if (plan.Status != WorkoutPlanStatus.Archived)
            return ServiceResult.Failure(ErrorCodes.ValidationError, "Chỉ xoá được kế hoạch đã lưu trữ. Hãy lưu trữ trước.");

        planRepo.Remove(plan);
        await planRepo.SaveChangesAsync(ct);
        return ServiceResult.Success();
    }
}
