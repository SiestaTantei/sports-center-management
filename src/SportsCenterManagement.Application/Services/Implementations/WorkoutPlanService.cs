using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>Quản lý kế hoạch tập luyện của Huấn luyện viên.</summary>
public sealed class WorkoutPlanService(IWorkoutPlanRepository planRepo) : IWorkoutPlanService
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

    public async Task<ServiceResult<WorkoutPlanResponse>> CreateAsync(
        CreateWorkoutPlanRequest request, long coachId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.ValidationError, "Tiêu đề kế hoạch không được để trống.");
        if (request.MemberId is null && request.ClassId is null)
            return ServiceResult<WorkoutPlanResponse>.Failure(
                ErrorCodes.ValidationError, "Cần chọn học viên hoặc lớp cho kế hoạch.");

        var status = string.IsNullOrWhiteSpace(request.Status)
            ? WorkoutPlanStatus.Draft
            : request.Status.Trim().ToUpperInvariant();
        if (status is not WorkoutPlanStatus.Draft and not WorkoutPlanStatus.Active and
            not WorkoutPlanStatus.Completed and not WorkoutPlanStatus.Archived)
            return ServiceResult<WorkoutPlanResponse>.Failure(ErrorCodes.ValidationError, "Trạng thái kế hoạch không hợp lệ.");

        var now = DateTimeOffset.UtcNow;
        var plan = new WorkoutPlan
        {
            CoachId = coachId,
            MemberId = request.MemberId,
            ClassId = request.ClassId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Exercises = SerializeExercises(request.Exercises),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Status = status,
            CreatedAt = now,
            UpdatedAt = now,
        };
        await planRepo.AddAsync(plan, ct);
        await planRepo.SaveChangesAsync(ct);
        return ServiceResult<WorkoutPlanResponse>.Success(ToResponse(plan));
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
        if (request.StartDate.HasValue) plan.StartDate = request.StartDate.Value;
        if (request.EndDate.HasValue) plan.EndDate = request.EndDate.Value;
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
}
