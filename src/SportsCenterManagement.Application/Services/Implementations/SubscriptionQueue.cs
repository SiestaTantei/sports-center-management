using SportsCenterManagement.Application.Common;
using SportsCenterManagement.Domain.Entities;

namespace SportsCenterManagement.Application.Services.Implementations;

/// <summary>
/// Hàng đợi gói của một hội viên: mỗi lần mua là 1 subscription, các gói đã thanh toán dùng lần lượt,
/// mỗi lúc chỉ 1 gói "đang dùng". Logic thuần (không truy vấn DB) để dùng chung cho
/// thanh toán, nâng cấp, đặt lớp, huỷ gói và màn hình tổng quan gói.
/// </summary>
public static class SubscriptionQueue
{
    /// <summary>Còn buổi để đặt lớp (gói không giới hạn buổi luôn còn).</summary>
    public static bool HasClassesLeft(Subscription s) => s.RemainingClasses is null or > 0;

    /// <summary>Gói còn nhận lại lượt khi huỷ lượt đặt (đang dùng / xếp hàng / bảo lưu). Gói đã huỷ, hết hạn thì không.</summary>
    public static bool CanReceiveRefundedClass(Subscription s) =>
        s.Status is SubscriptionStatus.Active or SubscriptionStatus.Frozen;

    /// <summary>Hôm nay nằm trong khoảng ngày của gói.</summary>
    public static bool CoversToday(Subscription s, DateOnly today) => s.StartDate <= today && s.EndDate >= today;

    /// <summary>Gói "đang dùng": ACTIVE, hôm nay trong hạn, còn buổi. Nhiều gói ⇒ gói hết hạn sớm nhất (giống thứ tự trừ buổi khi đặt lớp).</summary>
    public static Subscription? PickInUse(IEnumerable<Subscription> subs, DateOnly today) =>
        subs.Where(s => s.Status == SubscriptionStatus.Active && CoversToday(s, today) && HasClassesLeft(s))
            .OrderBy(s => s.EndDate).ThenBy(s => s.Id)
            .FirstOrDefault();

    /// <summary>Gói đã thanh toán đang chờ tới lượt (bắt đầu sau hôm nay), theo thứ tự dùng.</summary>
    public static List<Subscription> Queued(IEnumerable<Subscription> subs, DateOnly today) =>
        subs.Where(s => s.Status == SubscriptionStatus.Active && s.StartDate > today)
            .OrderBy(s => s.StartDate).ThenBy(s => s.Id)
            .ToList();

    /// <summary>
    /// Gói kế tiếp được KÍCH HOẠT SỚM khi đặt lớp vào <paramref name="sessionDate"/>:
    /// gói trong hạn đã hết buổi + có gói đã thanh toán đang chờ (còn buổi) + ngày học trước ngày gói chờ bắt đầu.
    /// Null nếu không cần / không thể kích hoạt sớm.
    /// </summary>
    public static Subscription? FindEarlyActivation(IEnumerable<Subscription> subs, DateOnly today, DateOnly sessionDate)
    {
        var list   = subs.ToList();
        var usedUp = list.Any(s => s.Status == SubscriptionStatus.Active && CoversToday(s, today) && !HasClassesLeft(s));
        var next   = Queued(list, today).FirstOrDefault(HasClassesLeft);
        return usedUp && next is not null && sessionDate >= today && sessionDate < next.StartDate ? next : null;
    }

    /// <summary>
    /// Xếp lại ngày các gói đang chờ để nối liền sau gói đang chạy, không chồng ngày và không để trống ngày.
    /// - Gói RENEW (hệ thống tự xếp) ⇒ luôn bắt đầu ngay sau gói trước (có thể kéo lên sớm hoặc lùi lại).
    /// - Gói khác (nhân viên chọn ngày bắt đầu) ⇒ chỉ lùi lại khi bị chồng ngày, không kéo lên sớm.
    /// Giữ nguyên độ dài mỗi gói. Trả về các gói đã đổi ngày (đối tượng đang được EF theo dõi ⇒ chỉ cần SaveChanges).
    /// </summary>
    public static List<(Subscription Sub, DateOnly OldStart)> Rechain(IEnumerable<Subscription> subs, DateOnly today)
    {
        var list = subs.ToList();
        var anchor = list
            .Where(s => (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Frozen) && s.StartDate <= today)
            .Select(s => s.EndDate)
            .DefaultIfEmpty(today.AddDays(-1))
            .Max();
        if (anchor < today.AddDays(-1)) anchor = today.AddDays(-1);

        var changed = new List<(Subscription, DateOnly)>();
        foreach (var q in Queued(list, today))
        {
            var length  = q.EndDate.DayNumber - q.StartDate.DayNumber;
            var desired = q.PurchaseType == SubscriptionPurchaseType.Renew
                ? anchor.AddDays(1)
                : (q.StartDate > anchor ? q.StartDate : anchor.AddDays(1));

            if (desired != q.StartDate)
            {
                changed.Add((q, q.StartDate));
                q.StartDate = desired;
                q.EndDate   = desired.AddDays(length);
                q.UpdatedAt = DateTimeOffset.UtcNow;
            }
            anchor = q.EndDate;
        }
        return changed;
    }

    /// <summary>Giá trị còn lại của gói đang dùng, quy ra tiền để trừ khi nâng cấp.</summary>
    /// <summary>
    /// Giá trị gói tính tiền / chuyển buổi: ưu tiên thông tin đã lưu LÚC MUA; dữ liệu cũ chưa có thì dùng gói hiện tại.
    /// </summary>
    public static (decimal Price, int? MaxClasses, int DurationDays) Terms(Subscription s, MembershipPlan plan) =>
        s.PlanPrice is { } price
            ? (price, s.PlanMaxClasses, s.PlanDurationDays ?? plan.DurationDays)
            : (plan.Price, plan.MaxClasses, plan.DurationDays);

    /// <summary>Ghi thông tin gói tại lúc mua vào subscription (gọi khi gói được kích hoạt).</summary>
    public static void SnapshotTerms(Subscription s, MembershipPlan plan, decimal price)
    {
        s.PlanPrice        = price;
        s.PlanMaxClasses   = plan.MaxClasses;
        s.PlanDurationDays = plan.DurationDays;
    }

    /// <param name="bookedAhead">
    /// Số buổi đã đặt (chưa học) trên gói cũ. Các buổi này được chuyển sang gói mới khi nâng cấp
    /// (trừ vào số buổi của gói mới) nên vẫn tính là "còn lại" của gói cũ.
    /// </param>
    public static decimal UpgradeCredit(Subscription current, MembershipPlan currentPlan, DateOnly today, int bookedAhead = 0)
    {
        var (price, maxClasses, durationDays) = Terms(current, currentPlan);
        decimal credit = 0m;
        var unused = (current.RemainingClasses ?? 0) + Math.Max(0, bookedAhead);
        if (maxClasses is > 0 && unused > 0)
        {
            // Gói giới hạn buổi: giá ÷ tổng buổi × buổi còn lại. Buổi chuyển từ gói trước không được quy ra tiền.
            var remaining = Math.Min(unused, maxClasses.Value);
            credit = price / maxClasses.Value * remaining;
        }
        else if (maxClasses is null && durationDays > 0)
        {
            // Gói không giới hạn buổi: quy đổi theo số ngày còn lại.
            var remainingDays = Math.Clamp(current.EndDate.DayNumber - today.DayNumber + 1, 0, durationDays);
            credit = price * remainingDays / durationDays;
        }
        return Math.Round(Math.Clamp(credit, 0m, price), 0, MidpointRounding.AwayFromZero);
    }
}
