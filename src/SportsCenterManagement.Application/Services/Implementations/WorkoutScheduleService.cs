using System.Text.Json;
using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Application.DTOs.Coach;
using SportsCenterManagement.Application.Services.Interfaces;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Domain.Repositories;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Trải bài tập thành lịch tập có NGÀY + GIỜ cụ thể, dùng chung cho HLV xem lịch từng học viên
/// và học viên xem lịch của mình.
/// <para>
/// - Bài có <c>Date</c>: rơi đúng vào ngày đó (dùng cho tập bù / nghỉ lễ / đổi lịch).
/// - Bài chỉ có <c>DayOfWeek</c>: lặp hằng tuần trong khoảng ngày của kế hoạch (dữ liệu cũ).
/// </para>
/// </summary>
public sealed class WorkoutScheduleService(
    IWorkoutPlanRepository planRepo,
    IClassSessionRepository sessionRepo) : IWorkoutScheduleService
{
    private const int MaxRangeDays = 120;

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task<ServiceResult<IReadOnlyList<WorkoutScheduleDayResponse>>> GetForMemberAsync(
        long memberId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var start = from;
        var end = to < start ? start : to;
        if (end.DayNumber - start.DayNumber > MaxRangeDays) end = start.AddDays(MaxRangeDays);

        var classIds = await sessionRepo.GetClassIdsForMemberAsync(memberId, ct);
        var plans = await planRepo.GetActiveForMemberAsync(memberId, classIds, ct);

        var byDate = new SortedDictionary<DateOnly, List<WorkoutScheduleItemResponse>>();

        void AddItem(WorkoutPlan plan, DateOnly date, TimeOnly? time, string? note, List<WorkoutPlanExerciseDto> exercises)
        {
            if (!byDate.TryGetValue(date, out var items))
            {
                items = [];
                byDate[date] = items;
            }

            items.Add(new WorkoutScheduleItemResponse
            {
                PlanId = plan.Id,
                Title = plan.Title,
                CoachId = plan.CoachId,
                ClassId = plan.ClassId,
                StartTime = time,
                Note = note,
                Exercises = exercises,
            });
        }

        foreach (var plan in plans)
        {
            var exercises = ParseExercises(plan.Exercises);
            if (exercises.Count == 0) continue;

            var planStart = plan.StartDate ?? start;
            var planEnd = plan.EndDate ?? end;
            var rangeStart = planStart > start ? planStart : start;
            var rangeEnd = planEnd < end ? planEnd : end;

            // 1) Buổi tập có ngày cụ thể (tập bù / dời lịch): chỉ lọc theo khoảng truy vấn,
            //    không phụ thuộc StartDate/EndDate để không bị mất buổi tập bù ngoài khung.
            var datedSessions = exercises
                .Where(e => e.Date is not null)
                .GroupBy(e => (Date: e.Date!.Value, e.StartTime, e.DayNote));

            foreach (var group in datedSessions)
            {
                var date = group.Key.Date;
                if (date < start || date > end) continue;
                AddItem(plan, date, group.Key.StartTime, group.Key.DayNote, group.ToList());
            }

            // 2) Buổi tập lặp theo thứ (dữ liệu cũ hoặc mẫu tuần): trải trong khoảng của kế hoạch.
            if (rangeEnd < rangeStart) continue;

            var weeklySessions = exercises
                .Where(e => e.Date is null)
                .Select(e => (Exercise: e, Day: NormalizeDay(e.DayOfWeek)))
                .Where(x => x.Day is not null)
                .GroupBy(x => (Day: x.Day!, x.Exercise.StartTime, x.Exercise.DayNote));

            foreach (var group in weeklySessions)
            {
                for (var date = rangeStart; date <= rangeEnd; date = date.AddDays(1))
                {
                    if (CodeOf(date) != group.Key.Day) continue;
                    AddItem(plan, date, group.Key.StartTime, group.Key.DayNote, group.Select(x => x.Exercise).ToList());
                }
            }
        }

        var result = byDate
            .Select(kv => new WorkoutScheduleDayResponse
            {
                Date = kv.Key,
                DayOfWeek = CodeOf(kv.Key),
                Plans = kv.Value
                    .OrderBy(x => x.StartTime ?? TimeOnly.MinValue)
                    .ThenBy(x => x.Title)
                    .ToList(),
            })
            .ToList();

        return ServiceResult<IReadOnlyList<WorkoutScheduleDayResponse>>.Success(result);
    }

    private static List<WorkoutPlanExerciseDto> ParseExercises(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<WorkoutPlanExerciseDto>>(json, JsonOpts) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string CodeOf(DateOnly date) => date.DayOfWeek switch
    {
        DayOfWeek.Monday => "MON",
        DayOfWeek.Tuesday => "TUE",
        DayOfWeek.Wednesday => "WED",
        DayOfWeek.Thursday => "THU",
        DayOfWeek.Friday => "FRI",
        DayOfWeek.Saturday => "SAT",
        _ => "SUN",
    };

    /// <summary>Chuẩn hoá "MON"/"Thứ 2"/"T2"… về mã cố định MON..SUN.</summary>
    private static string? NormalizeDay(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var key = new string(raw.Trim().ToUpperInvariant()
            .Where(c => c != ' ' && c != '.' && c != '-' && c != '_')
            .ToArray());

        return key switch
        {
            "MON" or "MONDAY" or "T2" or "THU2" or "THỨ2" or "2" => "MON",
            "TUE" or "TUESDAY" or "T3" or "THU3" or "THỨ3" or "3" => "TUE",
            "WED" or "WEDNESDAY" or "T4" or "THU4" or "THỨ4" or "4" => "WED",
            "THU" or "THURSDAY" or "T5" or "THU5" or "THỨ5" or "5" => "THU",
            "FRI" or "FRIDAY" or "T6" or "THU6" or "THỨ6" or "6" => "FRI",
            "SAT" or "SATURDAY" or "T7" or "THU7" or "THỨ7" or "7" => "SAT",
            "SUN" or "SUNDAY" or "CN" or "CHUNHAT" or "CHỦNHẬT" or "8" => "SUN",
            _ => null,
        };
    }
}
