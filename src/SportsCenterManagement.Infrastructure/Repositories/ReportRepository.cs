using Microsoft.EntityFrameworkCore;
using SportsCenterManagement.Domain.ReadModels;
using SportsCenterManagement.Domain.Repositories;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Infrastructure.Repositories;

/// <summary>
/// Báo cáo chỉ-đọc. Dùng <c>SqlQuery</c> với chuỗi nội suy ⇒ EF tự chuyển giá trị thành tham số SQL
/// (an toàn SQL injection). Alias cột phải trùng tên property của read model.
/// </summary>
public sealed class ReportRepository(SportsCenterDbContext db) : IReportRepository
{
    private const string Tz = "Asia/Ho_Chi_Minh";

    public async Task<DashboardSummaryRow> GetDashboardSummaryAsync(DateOnly today, CancellationToken ct = default)
    {
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var in7Days    = today.AddDays(7);

        return await db.Database.SqlQuery<DashboardSummaryRow>($"""
            SELECT
                COALESCE((SELECT SUM(amount) FROM payments
                          WHERE status = 'PAID' AND DATE(paid_at AT TIME ZONE {Tz}) = {today}), 0)        AS "RevenueToday",
                COALESCE((SELECT SUM(amount) FROM payments
                          WHERE status = 'PAID' AND DATE(paid_at AT TIME ZONE {Tz}) >= {monthStart}), 0)  AS "RevenueThisMonth",
                (SELECT COUNT(*) FROM payments
                 WHERE status = 'PAID' AND DATE(paid_at AT TIME ZONE {Tz}) >= {monthStart})               AS "PaidTransactionsThisMonth",
                (SELECT COUNT(*) FROM payments WHERE status = 'PENDING')                                  AS "PendingPayments",
                (SELECT COUNT(*) FROM subscriptions
                 WHERE status = 'ACTIVE' AND start_date <= {today} AND end_date >= {today})               AS "ActiveSubscriptions",
                (SELECT COUNT(*) FROM subscriptions s
                 WHERE s.status = 'ACTIVE' AND s.end_date BETWEEN {today} AND {in7Days}
                   AND NOT EXISTS (SELECT 1 FROM subscriptions n
                                   WHERE n.member_id = s.member_id AND n.status = 'ACTIVE'
                                     AND n.start_date > s.end_date))                                      AS "ExpiringIn7Days",
                (SELECT COUNT(*) FROM users u JOIN roles r ON r.id = u.role_id WHERE r.code = 'MEMBER')   AS "TotalMembers",
                (SELECT COUNT(*) FROM users u JOIN roles r ON r.id = u.role_id
                 WHERE r.code = 'MEMBER' AND DATE(u.created_at AT TIME ZONE {Tz}) >= {monthStart})        AS "NewMembersThisMonth"
            """).SingleAsync(ct);
    }

    public async Task<IReadOnlyList<DailyRevenueRow>> GetDailyRevenueAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.Database.SqlQuery<DailyRevenueRow>($"""
            SELECT report_date       AS "ReportDate",
                   payment_method    AS "PaymentMethod",
                   transaction_count AS "TransactionCount",
                   gross_revenue     AS "GrossRevenue"
            FROM vw_daily_revenue
            WHERE report_date BETWEEN {from} AND {to}
            ORDER BY report_date, payment_method
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<ClassOccupancyRow>> GetClassOccupancyAsync(
        DateOnly from, DateOnly to, CancellationToken ct = default) =>
        await db.Database.SqlQuery<ClassOccupancyRow>($"""
            SELECT cs.id                    AS "SessionId",
                   c.code                   AS "ClassCode",
                   c.name                   AS "ClassName",
                   s.name                   AS "SportName",
                   u.full_name              AS "CoachName",
                   r.name                   AS "RoomName",
                   cs.start_time            AS "StartTime",
                   cs.end_time              AS "EndTime",
                   cs.status                AS "SessionStatus",
                   COALESCE(b.enrolled_count, 0)::int AS "EnrolledCount",
                   cs.max_capacity          AS "MaxCapacity",
                   -- Lấp đầy = lượt đặt còn hiệu lực / sức chứa
                   CASE WHEN cs.max_capacity > 0
                        THEN ROUND((COALESCE(b.enrolled_count, 0)::numeric / cs.max_capacity) * 100, 2)
                        ELSE 0
                   END                      AS "FillRatePercent",
                   COALESCE(b.attended_count, 0)::int AS "AttendedCount",
                   -- Tham dự thực tế = đã điểm danh / đã đăng ký (không phải / sức chứa)
                   CASE WHEN COALESCE(b.enrolled_count, 0) > 0
                        THEN ROUND((b.attended_count::numeric / b.enrolled_count) * 100, 2)
                        ELSE 0
                   END                      AS "AttendanceRatePercent"
            FROM class_sessions cs
            JOIN classes c ON c.id = cs.class_id
            JOIN sports s ON s.id = c.sport_id
            JOIN users u ON u.id = cs.coach_id
            JOIN rooms r ON r.id = cs.room_id
            -- Đếm cả hai số từ cùng nguồn class_bookings để không lệch nhau
            LEFT JOIN (
                SELECT session_id,
                       COUNT(*) FILTER (WHERE status <> 'CANCELLED') AS enrolled_count,
                       COUNT(*) FILTER (WHERE status = 'ATTENDED')   AS attended_count
                FROM class_bookings
                GROUP BY session_id
            ) b ON b.session_id = cs.id
            WHERE DATE(cs.start_time AT TIME ZONE {Tz}) BETWEEN {from} AND {to}
              AND cs.status <> 'CANCELLED'
            ORDER BY cs.start_time
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<MembershipOverviewRow>> GetMembershipOverviewAsync(CancellationToken ct = default) =>
        await db.Database.SqlQuery<MembershipOverviewRow>($"""
            SELECT plan_code             AS "PlanCode",
                   plan_name             AS "PlanName",
                   active_subscriptions  AS "ActiveSubscriptions",
                   expired_subscriptions AS "ExpiredSubscriptions",
                   pending_subscriptions AS "PendingSubscriptions"
            FROM vw_membership_overview
            ORDER BY plan_code
            """).ToListAsync(ct);

    public async Task<IReadOnlyList<MemberGrowthRow>> GetMemberGrowthAsync(
        DateOnly fromMonth, DateOnly toMonth, CancellationToken ct = default) =>
        await db.Database.SqlQuery<MemberGrowthRow>($"""
            WITH months AS (
                SELECT generate_series({fromMonth}::date, {toMonth}::date, interval '1 month')::date AS m
            ),
            members AS (
                SELECT DATE_TRUNC('month', u.created_at AT TIME ZONE {Tz})::date AS m
                FROM users u JOIN roles r ON r.id = u.role_id
                WHERE r.code = 'MEMBER'
            )
            SELECT months.m                                              AS "Month",
                   (SELECT COUNT(*) FROM members WHERE members.m = months.m)  AS "NewMembers",
                   (SELECT COUNT(*) FROM members WHERE members.m <= months.m) AS "TotalMembers"
            FROM months
            ORDER BY months.m
            """).ToListAsync(ct);
}
